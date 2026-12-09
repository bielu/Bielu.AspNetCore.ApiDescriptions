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

The same document is returned by the `rpc.discover` method on the WebSocket.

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
