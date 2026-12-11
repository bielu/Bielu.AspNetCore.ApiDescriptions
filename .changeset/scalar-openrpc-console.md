---
"@bielu/scalar-openrpc": minor
"bielu-aspnetcore-asyncapi": minor
---

Call OpenRPC methods from Scalar: each method of an OpenRPC document gets a "Try it" console. The server's URL scheme picks the transport: `ws://`/`wss://` servers share one WebSocket per URL across methods and calls (responses matched to requests by `id`, server notifications shown in the log), `http://`/`https://` servers get one `POST` per call. Server variables start at their defaults and stay editable, as does the URL. The params editor starts from the method's first example pairing, else from its param schemas, shaped by `paramStructure` (an object by name, an array by position, switchable for `either`), and is checked as JSON before anything is sent. Calls can go out as notifications. Results and errors (code, message, data) are shown apart, with timings, next to a request/response log; "Check connection" calls `rpc.discover`. Browsers only let the page call an HTTP server on another origin when that server allows it through CORS.
