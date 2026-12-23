#!/usr/bin/env node
// Writes llms.txt (https://llmstxt.org) and llms-full.txt into the built docs site, and copies each guide's
// Markdown next to its HTML page, so agents can read the docs without rendering HTML.
//
// Usage: node scripts/build-llms-txt.mjs [docsDir] [siteDir] [baseUrl]
// Defaults: docs, docs/_site, https://apidescriptions.bielu.pl
//
// The guides are found from the same toc.yml files docfx builds the navigation from. The toc files are plain
// `- name:` / `href:` / `items:` lists, so they are read with a small line parser rather than a YAML dependency
// the docs workflow would have to install.

import { copyFileSync, existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, normalize, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

const docsDir = process.argv[2] ?? 'docs';
const siteDir = process.argv[3] ?? join(docsDir, '_site');
const baseUrl = (process.argv[4] ?? 'https://apidescriptions.bielu.pl').replace(/\/$/, '');

/** Reads a toc.yml into a tree of { name, href, items }. */
export function parseToc(text) {
  const root = [];
  const stack = [{ indent: -1, items: root }];
  let current = null;
  for (const raw of text.replace(/\r\n/g, '\n').split('\n')) {
    if (!raw.trim() || raw.trim().startsWith('#')) continue;
    const indent = raw.length - raw.trimStart().length;
    const line = raw.trim();
    const item = line.match(/^- name:\s*(.*)$/);
    if (item) {
      while (stack.length > 1 && stack[stack.length - 1].indent >= indent) stack.pop();
      current = { name: unquote(item[1]), href: undefined, items: undefined, indent };
      stack[stack.length - 1].items.push(current);
      continue;
    }
    const field = line.match(/^(href|homepage):\s*(.*)$/);
    if (field && current) {
      if (field[1] === 'href') current.href = unquote(field[2]);
      else current.homepage = unquote(field[2]);
      continue;
    }
    if (/^items:\s*$/.test(line) && current) {
      current.items = [];
      stack.push({ indent: current.indent, items: current.items });
    }
  }
  return root;
}

function unquote(value) {
  const v = value.trim();
  return /^(['"]).*\1$/.test(v) ? v.slice(1, -1) : v;
}

/** The first paragraph of a Markdown file, as one line, for the llms.txt link description. */
export function summarize(markdown, max = 200) {
  const lines = markdown.replace(/\r\n/g, '\n').split('\n');
  let inFence = false;
  const paragraph = [];
  for (const line of lines) {
    if (line.trimStart().startsWith('```')) {
      inFence = !inFence;
      if (paragraph.length) break;
      continue;
    }
    if (inFence) continue;
    const t = line.trim();
    if (!t) {
      if (paragraph.length) break;
      continue;
    }
    if (/^(#|>|!\[|\||<)/.test(t)) {
      if (paragraph.length) break;
      continue;
    }
    paragraph.push(t);
  }
  const text = paragraph
    .join(' ')
    .replace(/!\[[^\]]*\]\([^)]*\)/g, '')
    .replace(/\[([^\]]+)\]\([^)]*\)/g, '$1')
    .replace(/\s+/g, ' ')
    .trim();
  return text.length > max ? `${text.slice(0, max - 1).trimEnd()}…` : text;
}

/** Collects the guide pages under a toc file, in navigation order, without following links out of its folder. */
function collectGuides(tocPath, seen) {
  const folder = dirname(tocPath);
  const pages = [];
  for (const entry of parseToc(readFileSync(tocPath, 'utf8'))) {
    // An entry ending in an arrow is a cross-link to another section's page, listed there instead.
    if (!entry.href || entry.name.trim().endsWith('→') || entry.href.startsWith('..') || /^[a-z]+:/i.test(entry.href)) continue;
    const target = normalize(join(folder, entry.href));
    if (entry.href.endsWith('/')) {
      const nested = join(target, 'toc.yml');
      if (existsSync(nested)) pages.push(...collectGuides(nested, seen));
      continue;
    }
    if (!target.endsWith('.md') || seen.has(target) || !existsSync(target)) continue;
    seen.add(target);
    pages.push({ title: entry.name, path: target });
  }
  return pages;
}

function urlFor(path) {
  return `${baseUrl}/${relative(docsDir, path).split(sep).join('/')}`;
}

function main() {
  const seen = new Set();
  const sections = [];
  for (const top of parseToc(readFileSync(join(docsDir, 'toc.yml'), 'utf8'))) {
    const guides = [];
    for (const entry of top.items ?? [top]) {
      if (!entry.href || entry.href.startsWith('api/')) continue;
      const target = normalize(join(docsDir, entry.href));
      if (entry.href.endsWith('/')) {
        const toc = join(target, 'toc.yml');
        if (existsSync(toc)) guides.push(...collectGuides(toc, seen));
      } else if (target.endsWith('.md') && existsSync(target) && !seen.has(target)) {
        seen.add(target);
        guides.push({ title: entry.name, path: target });
      }
    }
    if (guides.length) sections.push({ name: top.name, guides });
  }

  const index = [
    '# Bielu API Descriptions',
    '',
    '> .NET libraries that generate, serve, validate, and render API descriptions for ASP.NET Core: AsyncAPI documents from code (SignalR, gRPC, SSE, WebSocket, WebRTC, Kafka, MQTT, AMQP), Arazzo workflows checked against the app\'s own APIs, OpenRPC documents for JSON-RPC servers, OpenAPI Overlays, an RFC 9727 API catalog, an xRegistry, an MCP server, LikeC4 models, and Scalar plugins.',
    '',
    'Each link below is the Markdown source of a guide. The C# API reference is HTML only, under /api/. Coding agents can install the `api-descriptions` plugin from https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions for task-focused skills (see the Agent Skills guide).',
    '',
  ];
  const full = ['# Bielu API Descriptions: full documentation', ''];
  for (const section of sections) {
    index.push(`## ${section.name}`, '');
    for (const guide of section.guides) {
      const markdown = readFileSync(guide.path, 'utf8');
      const summary = summarize(markdown);
      index.push(`- [${guide.title}](${urlFor(guide.path)})${summary ? `: ${summary}` : ''}`);
      full.push(`<!-- Source: ${urlFor(guide.path)} -->`, '', markdown.replace(/\r\n/g, '\n').trim(), '');

      const copy = join(siteDir, relative(docsDir, guide.path));
      mkdirSync(dirname(copy), { recursive: true });
      copyFileSync(guide.path, copy);
    }
    index.push('');
  }

  mkdirSync(siteDir, { recursive: true });
  writeFileSync(join(siteDir, 'llms.txt'), `${index.join('\n').trimEnd()}\n`);
  writeFileSync(join(siteDir, 'llms-full.txt'), `${full.join('\n').trimEnd()}\n`);
  const count = sections.reduce((n, s) => n + s.guides.length, 0);
  console.log(`llms.txt: ${count} guides in ${sections.length} sections, written to ${siteDir}`);
}

// Runs only when invoked as a script, not when the tests import it.
if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  main();
}
