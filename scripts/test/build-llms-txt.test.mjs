import assert from 'node:assert/strict';
import { test } from 'node:test';
import { parseToc, summarize } from '../build-llms-txt.mjs';

test('parseToc reads names, hrefs and nested items', () => {
  const toc = parseToc(`- name: Get started
  href: articles/getting-started.md
- name: Arazzo
  items:
    - name: Guides
      href: articles/arazzo/
      homepage: articles/arazzo/overview.md
    - name: "API Reference"
      href: api/arazzo/
`);
  assert.equal(toc.length, 2);
  assert.deepEqual([toc[0].name, toc[0].href], ['Get started', 'articles/getting-started.md']);
  assert.deepEqual(toc[1].items.map((i) => [i.name, i.href]), [
    ['Guides', 'articles/arazzo/'],
    ['API Reference', 'api/arazzo/'],
  ]);
});

test('parseToc accepts CRLF line endings', () => {
  const toc = parseToc('- name: A\r\n  href: a.md\r\n- name: B\r\n  href: b.md\r\n');
  assert.deepEqual(toc.map((i) => i.href), ['a.md', 'b.md']);
});

test('summarize takes the first prose paragraph, without links, code or headings', () => {
  const md = '# Title\n\n> A note.\n\n```csharp\nvar x = 1;\n```\n\nThe [package](https://example.com) adds\na thing.\n\nSecond paragraph.';
  assert.equal(summarize(md), 'The package adds a thing.');
});

test('summarize shortens long paragraphs', () => {
  const text = summarize(`${'word '.repeat(100)}\n`, 40);
  assert.ok(text.length <= 40);
  assert.ok(text.endsWith('…'));
});

test('summarize returns empty text for a page with no prose', () => {
  assert.equal(summarize('# Only a heading\n\n| a | b |\n'), '');
});
