using System.Runtime.CompilerServices;
using Bielu.AspNetCore.Overlay;

// These spec-neutral types moved to Bielu.AspNetCore.Overlay, so integrations without the AsyncAPI core (OpenRPC)
// can use them. Their namespace is unchanged, and the forwards keep code compiled against this assembly working.
[assembly: TypeForwardedTo(typeof(OverlayApplicationException))]
[assembly: TypeForwardedTo(typeof(OverlayDocumentFormat))]
[assembly: TypeForwardedTo(typeof(OverlayPipeline))]
[assembly: TypeForwardedTo(typeof(OverlaySource))]
