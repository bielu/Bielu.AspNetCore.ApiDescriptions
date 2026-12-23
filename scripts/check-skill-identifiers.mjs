#!/usr/bin/env node
// Fails when an agent skill names a .NET identifier or analyzer rule that the repository no longer has.
//
// Skills (plugins/*/skills/**/*.md) teach agents exact API names. When a public type or member is renamed or
// removed, a skill that still names it sends agents to code that does not compile. This check reads every code span
// and code block in the skills, takes the PascalCase identifiers and the analyzer rule ids out of them, and looks each
// one up in:
//
// - the PublicAPI.Shipped.txt / PublicAPI.Unshipped.txt files (attributes are matched with or without "Attribute");
// - the analyzer release tables (AnalyzerReleases.*.md) and the C# sources, for rule and diagnostic ids such as
//   BASYNC010;
// - scripts/skill-identifiers.allow.txt, for names that come from other libraries (Scalar, ASP.NET Core, ...) or from
//   generated code, one per line.
//
// A name that exists somewhere is not always enough, since two packages can export the same member (AsyncAPI and
// Arazzo both have AddOverlay). Where a skill says where a name comes from, the check is qualified:
// - a call on a lambda parameter, as in AddArazzo(options => options.AddOverlay(...)), must be declared on the
//   parameter's type, taken from the System.Action<T> parameter of the method in the PublicAPI files;
// - a table row that names a Bielu.* package in a code span must only use API names from the packages it names.
//
// Usage: node scripts/check-skill-identifiers.mjs [repoRoot]

import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { join, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

/** Every file under a directory whose name passes the filter, skipping build output and dependencies. */
export function findFiles(dir, accept) {
  const out = [];
  if (!existsSync(dir)) return out;
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    if (['bin', 'obj', 'node_modules', '.git', 'results'].includes(entry.name)) continue;
    const path = join(dir, entry.name);
    if (entry.isDirectory()) out.push(...findFiles(path, accept));
    else if (accept(entry.name)) out.push(path);
  }
  return out;
}

/** The text inside inline code spans and fenced code blocks, which is where skills name API. */
export function codeText(markdown) {
  const parts = [];
  const text = markdown.replace(/\r\n/g, '\n');
  const fence = /^```[^\n]*\n([\s\S]*?)^```/gm;
  let rest = text.replace(fence, (_, body) => {
    parts.push(body);
    return '';
  });
  for (const m of rest.matchAll(/`([^`\n]+)`/g)) parts.push(m[1]);
  return parts.join('\n');
}

const RULE_ID = /\b(?:BASYNC|BARAZZO|BIELUMCP)\d{3}\b/g;

const FAMILY = /AsyncApi|Arazzo|OpenRpc|Overlay|ApiCatalog|XRegistry|Registry|LikeC4|ApiDescription|BuildTime|Broker|Mcp/;
const FLUENT = /^(Add|Map|With|Use|Configure)[A-Z]/;

/**
 * Names that look like this repository's API, so a rename shows up while sample types (`ChatHub`, `OrderCreated`)
 * and plain words are left alone:
 * - any PascalCase name containing a family token, such as AsyncApi, Arazzo, OpenRpc or Overlay;
 * - a call or generic use of an Add/Map/With/Use/Configure method, which is how the packages are wired up;
 * - an attribute usage, [Name] or [Name(...)].
 */
export function identifiers(code) {
  const found = new Set();
  // Package ids and namespaces (Bielu.AspNetCore.ApiDescriptions.Mcp) are not API members, so they are left out.
  const text = code.replace(/\bBielu(?:\.[A-Za-z0-9]+)+/g, ' ');
  for (const m of text.matchAll(/(?<![\w$@"'/-])([A-Z][A-Za-z0-9_]*[a-z][A-Za-z0-9_]*)(?=([(<])?)/g)) {
    const word = m[1];
    if (!FAMILY.test(word) && !(m[2] && FLUENT.test(word))) continue;
    // An environment variable (Arazzo__ValidateOnStartup) is an application's configuration key, not API.
    if (!word.includes('__')) found.add(word);
  }
  for (const m of text.matchAll(/\[([A-Z][A-Za-z0-9_]*[a-z][A-Za-z0-9_]*)[\](,]/g)) found.add(m[1]);
  return found;
}

/** Every identifier the PublicAPI files declare, with attribute classes also known by their short name. */
export function knownFromPublicApi(texts) {
  const known = new Set();
  for (const text of texts) {
    for (const m of text.matchAll(/[A-Za-z_][A-Za-z0-9_]*/g)) {
      known.add(m[0]);
      if (m[0].endsWith('Attribute') && m[0].length > 'Attribute'.length) known.add(m[0].slice(0, -'Attribute'.length));
    }
  }
  return known;
}

/**
 * Drops every type-argument list, nested ones included: `Outer<List<int>>.Member` → `Outer.Member`. A single
 * `/<[^>]*>/g` pass would leave `Outer>.Member` for a nested list.
 */
export function stripTypeArguments(name) {
  let depth = 0;
  let out = '';
  for (const c of name) {
    if (c === '<') depth++;
    else if (c === '>') depth = Math.max(0, depth - 1);
    else if (depth === 0) out += c;
  }
  return out;
}

const simpleTypeName = (type) =>
  type
    .trim()
    .replace(/^(this|params|ref|out|in)\s+/, '')
    .replace(/[!?]+$/, '')
    .replace(/<.*$/, '')
    .split('.')
    .pop();

/** Splits a parameter or type-argument list at top-level commas. */
function splitTopLevel(text) {
  const parts = [];
  let depth = 0;
  let start = 0;
  for (let i = 0; i < text.length; i++) {
    const c = text[i];
    if (c === '<' || c === '(') depth++;
    else if (c === '>' || c === ')') depth--;
    else if (c === ',' && depth === 0) {
      parts.push(text.slice(start, i));
      start = i + 1;
    }
  }
  parts.push(text.slice(start));
  return parts.map((p) => p.trim()).filter(Boolean);
}

/**
 * Indexes one PublicAPI file beyond its bare names:
 * - members: the simple name of each declaring type (or, for an extension method, of its `this` parameter's type)
 *   mapped to the members declared on it, so `options.AddOverlay(` can be checked against the receiver's type;
 * - lambdas: each method name mapped to the types of the parameters its `System.Action<…>` arguments pass to a
 *   lambda, so `AddArazzo(options => …)` tells which type `options` is.
 */
export function indexPublicApi(text) {
  const members = new Map();
  const lambdas = new Map();
  const add = (map, key, value) => {
    if (!map.has(key)) map.set(key, new Set());
    map.get(key).add(value);
  };
  for (const raw of text.replace(/\r\n/g, '\n').split('\n')) {
    const line = raw.replace(/^(?:(?:static|const|override|virtual|abstract|readonly|sealed)\s+)+/, '');
    if (!line || line.startsWith('#') || line.startsWith('~')) continue;
    const head = line.match(/^([\w.`<>,]+?)(\(|\s|$)/);
    if (!head) continue;
    const path = stripTypeArguments(head[1]).split('.');
    while (['get', 'set', 'init', 'add', 'remove'].includes(path[path.length - 1])) path.pop();
    if (path.length < 2) continue;
    const member = path[path.length - 1];
    add(members, path[path.length - 2], member);
    if (head[2] !== '(') continue;
    const close = line.lastIndexOf(')');
    const params = splitTopLevel(line.slice(head[0].length, close > 0 ? close : undefined));
    if (params[0]?.startsWith('this ')) add(members, simpleTypeName(params[0].split(/\s+/)[1]), member);
    for (const param of params) {
      const action = param.match(/^System\.Action<(.+)>[!?]?\s+\w+/);
      if (!action) continue;
      splitTopLevel(action[1]).forEach((type, i) => add(lambdas, `${member}#${i}`, simpleTypeName(type)));
    }
  }
  return { members, lambdas };
}

/** Index of the matching closing parenthesis for the opening one at `open`, or the text's end. */
function matchingParen(text, open) {
  let depth = 0;
  for (let i = open; i < text.length; i++) {
    if (text[i] === '(') depth++;
    else if (text[i] === ')' && --depth === 0) return i;
  }
  return text.length;
}

/**
 * Calls on a lambda parameter whose type the API declares: in `AddArazzo(options => options.AddOverlay(…))`,
 * `options` is an `ArazzoOptions`, so `AddOverlay` must be declared on `ArazzoOptions`, not merely on some type.
 * Returns { method, receiverTypes, member } for each such call. Chained calls (`.AddOverlay(…)` on the next line)
 * are not followed, since their receiver is the previous call's return type.
 */
export function receiverCalls(code, lambdas) {
  const calls = [];
  const lambda = /\b(\w+)\s*\((?:\s*"[^"]*"\s*,)?\s*(?:\(\s*(\w+(?:\s*,\s*\w+)*)\s*\)|(\w+))\s*=>/g;
  for (const m of code.matchAll(lambda)) {
    const method = m[1];
    const params = (m[2] ?? m[3]).split(/\s*,\s*/);
    const open = m.index + m[0].indexOf('(');
    const scope = code.slice(m.index + m[0].length, matchingParen(code, open));
    params.forEach((param, i) => {
      const types = lambdas.get(`${method}#${i}`);
      if (!types) return;
      for (const call of scope.matchAll(new RegExp(`(?<![\\w.])${param}\\s*\\.\\s*([A-Z]\\w*)\\s*[(<]`, 'g'))) {
        calls.push({ method, receiverTypes: [...types], member: call[1] });
      }
    });
  }
  return calls;
}

/**
 * Names a table row ties to a package: when a row names a `Bielu.*` package in a code span, the API names in the
 * row's other code spans must come from one of the packages it names. Only table rows count, since the skills list
 * packages with their API in tables, while prose often names one package and refers to another in words.
 */
export function packageQualifiedNames(markdown) {
  const out = [];
  for (const line of markdown.replace(/\r\n/g, '\n').split('\n')) {
    if (!line.trimStart().startsWith('|')) continue;
    const spans = [...line.matchAll(/`([^`\n]+)`/g)].map((m) => m[1]);
    const packages = spans.filter((s) => /^Bielu(\.[A-Za-z0-9]+)+$/.test(s));
    if (!packages.length) continue;
    const names = new Set();
    for (const span of spans) for (const id of identifiers(span)) names.add(id);
    if (names.size) out.push({ packages, names: [...names] });
  }
  return out;
}

export function readAllowList(text) {
  return new Set(
    text
      .replace(/\r\n/g, '\n')
      .split('\n')
      .map((l) => l.replace(/#.*/, '').trim())
      .filter(Boolean),
  );
}

function main() {
  const root = resolve(process.argv[2] ?? '.');
  const skills = findFiles(join(root, 'plugins'), (n) => n.endsWith('.md')).filter((p) =>
    p.split(sep).includes('skills'),
  );
  if (!skills.length) {
    console.error('No skill files found under plugins/*/skills.');
    process.exit(1);
  }

  const src = join(root, 'src');
  const apiFiles = findFiles(src, (n) => /^PublicAPI\.(Shipped|Unshipped)\.txt$/.test(n));
  const known = knownFromPublicApi(apiFiles.map((p) => readFileSync(p, 'utf8')));

  // Per package: its names, and which members each type declares. A package is known by its project folder and,
  // when they differ, by its PackageId (Bielu.Arazzo is published as Bielu.Arazzo.NET).
  const packageNames = new Map();
  const members = new Map();
  const lambdas = new Map();
  const merge = (target, source) => {
    for (const [key, values] of source) {
      if (!target.has(key)) target.set(key, new Set());
      for (const v of values) target.get(key).add(v);
    }
  };
  const byFolder = new Map();
  for (const file of apiFiles) {
    const folder = join(file, '..');
    if (!byFolder.has(folder)) byFolder.set(folder, []);
    byFolder.get(folder).push(readFileSync(file, 'utf8'));
  }
  for (const [folder, texts] of byFolder) {
    const names = knownFromPublicApi(texts);
    const ids = [folder.split(sep).pop()];
    const csproj = findFiles(folder, (n) => n.endsWith('.csproj'))[0];
    const packageId = csproj && readFileSync(csproj, 'utf8').match(/<PackageId>([^<]+)<\/PackageId>/)?.[1];
    if (packageId) ids.push(packageId.trim());
    for (const id of ids) packageNames.set(id, names);
    for (const text of texts) {
      const index = indexPublicApi(text);
      merge(members, index.members);
      merge(lambdas, index.lambdas);
    }
  }
  // Analyzer rules are listed in AnalyzerReleases.*.md; other ids, such as an [Experimental] diagnostic id, are only in
  // the source, so both are searched.
  const rules = new Set(
    findFiles(src, (n) => /^AnalyzerReleases\.(Shipped|Unshipped)\.md$/.test(n) || n.endsWith('.cs')).flatMap((p) =>
      [...readFileSync(p, 'utf8').matchAll(RULE_ID)].map((m) => m[0]),
    ),
  );
  const allowPath = join(root, 'scripts', 'skill-identifiers.allow.txt');
  const allowed = existsSync(allowPath) ? readAllowList(readFileSync(allowPath, 'utf8')) : new Set();

  const missing = [];
  const usedAllow = new Set();
  for (const file of skills) {
    const markdown = readFileSync(file, 'utf8');
    const code = codeText(markdown);
    const where = relative(root, file).split(sep).join('/');
    for (const id of identifiers(code)) {
      if (known.has(id)) continue;
      if (allowed.has(id)) {
        usedAllow.add(id);
        continue;
      }
      missing.push(`${where}: ${id}`);
    }
    // A name that exists somewhere is not enough when the skill says where it comes from: two packages can both
    // export AddOverlay, and renaming one of them must still fail.
    for (const { method, receiverTypes, member } of receiverCalls(code, lambdas)) {
      if (allowed.has(member) || receiverTypes.some((type) => members.get(type)?.has(member))) continue;
      missing.push(`${where}: ${member}, called in ${method}(… => …), is not declared on ${receiverTypes.join(' or ')}`);
    }
    for (const { packages, names } of packageQualifiedNames(markdown)) {
      const indexed = packages.filter((p) => packageNames.has(p));
      if (!indexed.length) continue;
      for (const name of names) {
        if (allowed.has(name) || indexed.some((p) => packageNames.get(p).has(name))) continue;
        missing.push(`${where}: ${name} is not in ${indexed.join(' or ')}, which the same table row names`);
      }
    }
    for (const m of code.matchAll(RULE_ID)) {
      if (!rules.has(m[0])) missing.push(`${relative(root, file).split(sep).join('/')}: analyzer rule ${m[0]}`);
    }
  }

  const stale = [...allowed].filter((id) => !usedAllow.has(id));
  if (stale.length) {
    console.log(`Allow-list entries no skill uses any more (safe to remove): ${stale.join(', ')}`);
  }
  if (missing.length) {
    console.error(
      `Skills name ${missing.length} identifier(s) that no PublicAPI file, analyzer release, or allow-list entry has:`,
    );
    for (const line of [...new Set(missing)].sort()) console.error(`  ${line}`);
    console.error(
      'Rename them in the skill to the current API. If a name comes from another library or from generated code, add it to scripts/skill-identifiers.allow.txt.',
    );
    process.exit(1);
  }
  console.log(`Checked ${skills.length} skill files against ${known.size} public API names and ${rules.size} rules.`);
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  main();
}
