using Bielu.AspNetCore.OpenRpc.Schemas;
using Bielu.OpenRpc.Models;

namespace Bielu.AspNetCore.OpenRpc.Methods;

/// <summary>The context an <see cref="IOpenRpcMethodProvider"/> describes methods in.</summary>
public sealed class OpenRpcMethodProviderContext
{
    /// <summary>The name of the document being built, lowercased.</summary>
    public required string DocumentName { get; init; }

    /// <summary>The application services.</summary>
    public required IServiceProvider ApplicationServices { get; init; }

    /// <summary>Creates the schemas of CLR types, registering object types in the document's components.</summary>
    public required OpenRpcSchemaRegistry Schemas { get; init; }
}

/// <summary>
/// Supplies methods for an OpenRPC document. <see cref="OpenRpcOptions.AddMethods{TTarget}"/> adds one that reads a
/// target class; implement this to describe methods from another source, such as a JSON-RPC library's own metadata.
/// </summary>
/// <example>
/// <code>
/// options.AddMethodProvider(new MyRegistryMethodProvider(registry));
/// </code>
/// </example>
public interface IOpenRpcMethodProvider
{
    /// <summary>Returns the methods to add to the document, in order.</summary>
    /// <param name="context">The document being built.</param>
    /// <param name="cancellationToken">The cancellation token to use.</param>
    /// <returns>The methods.</returns>
    Task<IEnumerable<OpenRpcMethod>> GetMethodsAsync(OpenRpcMethodProviderContext context, CancellationToken cancellationToken);
}
