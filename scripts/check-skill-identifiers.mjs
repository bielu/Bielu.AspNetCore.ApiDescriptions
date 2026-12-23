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
  const known = knownFromPublicApi(
    findFiles(src, (n) => /^PublicAPI\.(Shipped|Unshipped)\.txt$/.test(n)).map((p) => readFileSync(p, 'utf8')),
  );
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
    const code = codeText(readFileSync(file, 'utf8'));
    for (const id of identifiers(code)) {
      if (known.has(id)) continue;
      if (allowed.has(id)) {
        usedAllow.add(id);
        continue;
      }
      missing.push(`${relative(root, file).split(sep).join('/')}: ${id}`);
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
