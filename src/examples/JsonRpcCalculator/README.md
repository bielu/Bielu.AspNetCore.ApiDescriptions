# JsonRpcCalculator

A [StreamJsonRpc](https://github.com/microsoft/vs-streamjsonrpc) server on a WebSocket, described by an
[OpenRPC](https://spec.open-rpc.org/) document.

```sh
dotnet run
```

| URL | What |
| --- | --- |
| `ws://localhost:5280/rpc` | The JSON-RPC endpoint, one connection per WebSocket |
| `http://localhost:5280/openrpc/v1.json` | The OpenRPC document |
| `http://localhost:5280/.well-known/api-catalog` | The API catalog, listing the OpenRPC document |
| `http://localhost:5280/scalar` | The OpenRPC document in the Scalar API Reference, with a Try it console per method |

The same document is returned by the `rpc.discover` method on the WebSocket.

## In Scalar

`dotnet run` opens `http://localhost:5280/scalar`. `Bielu.AspNetCore.OpenRpc.Scalar` shows the document there:

```csharp
app.MapScalarOpenRpcAssets();                 // GET /bielu/scalar/openrpc/plugin.js
app.MapScalarApiReference(options => options
    .AddOpenRpcDocument("v1", "Calculator")   // the document MapOpenRpc() serves at /openrpc/v1.json
    .WithOpenRpc());
```

Each method has a sidebar entry, and `summarize`'s result schema, `Statistics`, is under **Components**. The filter box at the
top of the page narrows both; Scalar's own `Ctrl K` search does not list plugin documents' entries.

To call a method from the page:

1. Open a method, for example `add`, and select **Try it**.
2. The server is the document's `ws://localhost:5280/rpc`. Select **Connect** to open the WebSocket (it is shared by
   every method's console), or **Check connection** to call `rpc.discover`.
3. The params start from the method's param schemas, shaped by its `paramStructure`: an object for `summarize`
   (`by-name`), while `add` takes either and can be switched between an object and an array. Edit them, for example to
   `{"values": [1, 2, 4]}`, then select **Send**. The result, or the error (`divide` by `0` returns error `1`), shows
   under the editor, and the call is added to the log.

See [OpenRPC in Scalar](../../../docs/articles/scalar-openrpc.md) for everything the view and the console do.

## What it shows

- `AddStreamJsonRpcTarget<Calculator>(targetOptions)` describes the methods with the same `JsonRpcTargetOptions` the
  connection uses, so the document's names (`add`, `summarize`, with camelCase params) are the ones StreamJsonRpc
  dispatches.
- `Summarize` takes its params by name, as the properties of one request object
  (`UseSingleObjectParameterDeserialization`). The document describes those properties as its params.
- `Divide` declares the error it returns with `[OpenRpcError]`, and throws it as a `LocalRpcException`.
- `[JsonRpcMethod("calc.version")]` names a method explicitly, and `[JsonRpcIgnore]` keeps `Reset` out of both the
  connection and the document.
- The connection's `SystemTextJsonFormatter` and `OpenRpcOptions.SerializerOptions` use the same
  `JsonSerializerOptions`, so results carry the camelCase property names their schemas give (`mean`, not `Mean`).
  StreamJsonRpc's default `JsonMessageFormatter` would write the CLR names.
- `AddOpenRpcDiscovery()` adds `rpc.discover` to each connection.

## Calling it

Any JSON-RPC 2.0 client over WebSocket works, for example [websocat](https://github.com/vi/websocat). `-n` keeps the
connection open after the input ends, and `-1` exits after the response, so the command waits for it:

```sh
echo '{"jsonrpc":"2.0","id":1,"method":"add","params":[2,3]}' | websocat -n -1 ws://localhost:5280/rpc
echo '{"jsonrpc":"2.0","id":2,"method":"summarize","params":{"values":[1,2,4]}}' | websocat -n -1 ws://localhost:5280/rpc
echo '{"jsonrpc":"2.0","id":3,"method":"rpc.discover"}' | websocat -n -1 ws://localhost:5280/rpc
```

StreamJsonRpc's `WebSocketMessageHandler` sends each message as one WebSocket message, with no `Content-Length` header.
