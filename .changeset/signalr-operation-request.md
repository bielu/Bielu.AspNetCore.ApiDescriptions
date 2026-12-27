---
"@bielu/scalar-signalr": minor
"bielu-aspnetcore-asyncapi": minor
---

SignalR in Scalar: every hub method has a **Test Request** button in its own header, which opens it in a dialog on the console's connection. It needs a version of Scalar with the `asyncapi.operation.actions` plugin view (scalar/scalar#11558); older versions don't show it. A request now also connects to the hub by itself, in the console too.
