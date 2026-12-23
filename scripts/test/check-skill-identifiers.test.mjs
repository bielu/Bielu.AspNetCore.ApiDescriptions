import assert from 'node:assert/strict';
import { test } from 'node:test';
import { codeText, identifiers, knownFromPublicApi, readAllowList } from '../check-skill-identifiers.mjs';

test('codeText keeps code spans and fenced blocks, not prose', () => {
  const md = 'Call `AddAsyncApi()` first.\r\n\r\n```csharp\r\nservices.AddArazzo();\r\n```\r\n\r\nProse AddOverlay mention.';
  const code = codeText(md);
  assert.match(code, /AddAsyncApi\(\)/);
  assert.match(code, /AddArazzo\(\)/);
  assert.doesNotMatch(code, /AddOverlay/);
});

test('identifiers picks family names, fluent calls and attributes', () => {
  const ids = identifiers(
    'builder.Services.AddAsyncApi(o => o.AddOverlay("x"));\n[ReceiveOperation(typeof(ChatMessage))]\nvar hub = new ChatHub();\nIArazzoSourceResolver r;',
  );
  assert.ok(ids.has('AddAsyncApi'));
  assert.ok(ids.has('AddOverlay'));
  assert.ok(ids.has('ReceiveOperation'));
  assert.ok(ids.has('IArazzoSourceResolver'));
  assert.ok(!ids.has('ChatHub'), 'sample types are not API');
  assert.ok(!ids.has('ChatMessage'), 'sample types are not API');
});

test('identifiers skips package ids and environment variables', () => {
  const ids = identifiers('dotnet add package Bielu.AspNetCore.ApiDescriptions.Mcp\nArazzo__ValidateOnStartup=false');
  assert.equal(ids.size, 0);
});

test('identifiers keeps underscores in names', () => {
  assert.ok(identifiers('AsyncApiVersion.AsyncApi3_0').has('AsyncApi3_0'));
});

test('knownFromPublicApi knows attributes by their short name', () => {
  const known = knownFromPublicApi([
    'Bielu.AspNetCore.AsyncApi.Attributes.ChannelAttribute.ChannelAttribute(string! name) -> void',
  ]);
  assert.ok(known.has('ChannelAttribute'));
  assert.ok(known.has('Channel'));
});

test('readAllowList drops comments and blank lines', () => {
  const allowed = readAllowList('# header\r\nAddOpenApi\r\n\r\nUseGrpcWeb   # Grpc.AspNetCore.Web\r\n');
  assert.deepEqual([...allowed], ['AddOpenApi', 'UseGrpcWeb']);
});
