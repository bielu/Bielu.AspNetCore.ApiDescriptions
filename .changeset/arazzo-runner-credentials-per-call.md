---
"@bielu/scalar-arazzo-runner": patch
"bielu-aspnetcore-asyncapi": patch
---

The Arazzo runner decides per call which credentials it needs. A SignalR hub is only sent the credentials its own server asks for: a hub on a public server got the token meant for another server of the same document, and a hub on a private one connected without asking to sign in. **Run** no longer asks for a cookie or API key that the workflow obtains itself, does ask when the cookie that was entered can't be sent, as without a proxy, and a step that sets one of two required schemes is sent the other.
