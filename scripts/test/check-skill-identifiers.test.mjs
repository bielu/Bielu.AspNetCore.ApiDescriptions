import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  codeText,
  identifiers,
  indexPublicApi,
  knownFromPublicApi,
  packageQualifiedNames,
  readAllowList,
  receiverCalls,
  stripTypeArguments,
} from '../check-skill-identifiers.mjs';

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

const ARAZZO_API = [
  'static Bielu.AspNetCore.Arazzo.Overlay.ArazzoOverlayOptionsExtensions.AddOverlay(this Bielu.AspNetCore.Arazzo.Services.ArazzoOptions! options, string! filePath) -> Bielu.AspNetCore.Arazzo.Services.ArazzoOptions!',
  'static Microsoft.Extensions.DependencyInjection.ArazzoServiceCollectionExtensions.AddArazzo(this Microsoft.Extensions.DependencyInjection.IServiceCollection! services, System.Action<Bielu.AspNetCore.Arazzo.Services.ArazzoOptions!>! configure) -> Microsoft.Extensions.DependencyInjection.IServiceCollection!',
  'Bielu.AspNetCore.Arazzo.Services.ArazzoOptions.Version.get -> string!',
].join('\n');

test('indexPublicApi records members by declaring type and by an extension method\'s this type', () => {
  const { members, lambdas } = indexPublicApi(ARAZZO_API);
  assert.ok(members.get('ArazzoOptions').has('AddOverlay'));
  assert.ok(members.get('ArazzoOptions').has('Version'));
  assert.ok(members.get('ArazzoOverlayOptionsExtensions').has('AddOverlay'));
  assert.deepEqual([...lambdas.get('AddArazzo#0')], ['ArazzoOptions']);
});

test('receiverCalls types a lambda parameter from the method that passes it', () => {
  const { lambdas } = indexPublicApi(ARAZZO_API);
  const calls = receiverCalls('builder.Services.AddArazzo(options =>\n{\n    options.AddOverlay("a.yaml");\n});\nother.AddOverlay("b");', lambdas);
  assert.deepEqual(calls, [{ method: 'AddArazzo', receiverTypes: ['ArazzoOptions'], member: 'AddOverlay' }]);
});

test('a member renamed on one receiver is caught even when another type keeps the name', () => {
  // AsyncApiOptions still has AddOverlay, but ArazzoOptions' was renamed: a bare-name lookup would pass.
  const renamed = indexPublicApi(ARAZZO_API.replace('.AddOverlay(', '.AddOverlays(') +
    '\nstatic Bielu.AspNetCore.AsyncApi.Overlay.AsyncApiOverlayOptionsExtensions.AddOverlay(this Bielu.AspNetCore.AsyncApi.Services.AsyncApiOptions! options, string! filePath) -> Bielu.AspNetCore.AsyncApi.Services.AsyncApiOptions!');
  const [call] = receiverCalls('services.AddArazzo(o => o.AddOverlay("a.yaml"));', renamed.lambdas);
  assert.ok(!call.receiverTypes.some((type) => renamed.members.get(type)?.has(call.member)));
});

test('packageQualifiedNames ties a table row\'s API names to the packages it names, and skips prose', () => {
  const rows = packageQualifiedNames(
    '| Apply overlays | `Bielu.AspNetCore.Arazzo.Overlay` (`options.AddOverlay(...)`) |\n' +
      'Prose naming `Bielu.AspNetCore.Arazzo` and `IAsyncApiSerializedDocumentTransformer`.',
  );
  assert.deepEqual(rows, [{ packages: ['Bielu.AspNetCore.Arazzo.Overlay'], names: ['AddOverlay'] }]);
});

test('stripTypeArguments removes nested type-argument lists', () => {
  assert.equal(stripTypeArguments('Outer<List<int>>.Member'), 'Outer.Member');
  assert.equal(stripTypeArguments('A<B<C<D>>, E>.F<G>'), 'A.F');
  assert.equal(stripTypeArguments('Plain.Name'), 'Plain.Name');
});

test('indexPublicApi files a member of a nested-generic type under that type', () => {
  const { members } = indexPublicApi('Bielu.Sample.Outer<System.Collections.Generic.List<int>>.Member.get -> int');
  assert.ok(members.get('Outer').has('Member'));
});
