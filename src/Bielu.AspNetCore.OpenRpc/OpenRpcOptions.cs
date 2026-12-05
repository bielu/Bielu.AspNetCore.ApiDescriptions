using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Bielu.AspNetCore.OpenRpc.Methods;
using Bielu.AspNetCore.OpenRpc.Transformers;
using Bielu.OpenRpc;
using Bielu.OpenRpc.Models;

namespace Bielu.AspNetCore.OpenRpc;

/// <summary>Configures one OpenRPC document registered with <c>AddOpenRpc</c>.</summary>
/// <example>
/// <code>
/// builder.Services.AddOpenRpc(options => options
///     .WithInfo("Calculator", "1.0.0")
///     .AddServer("ws://localhost:5000/rpc")
///     .AddMethods&lt;Calculator&gt;());
/// </code>
/// </example>
public sealed class OpenRpcOptions
{
    /// <summary>The name of the document, lowercased. Set by <c>AddOpenRpc</c>.</summary>
    public string DocumentName { get; internal set; } = OpenRpcDefaults.DefaultDocumentName;

    /// <summary>The OpenRPC Specification version the document declares. Defaults to the newest this library implements.</summary>
    public OpenRpcVersion Version { get; set; } = OpenRpcVersionExtensions.Latest;

    /// <summary>The document's info. When <see langword="null"/>, the title is <c>{application name} | {document name}</c> and the version is <c>1.0.0</c>.</summary>
    public OpenRpcInfo? Info { get; set; }

    /// <summary>The servers the API is available on.</summary>
    public IList<OpenRpcServer> Servers { get; } = [];

    /// <summary>External documentation for the API.</summary>
    public OpenRpcExternalDocs? ExternalDocs { get; set; }

    /// <summary>
    /// The serializer options schemas are generated with, which should match the JSON-RPC server's. When
    /// <see langword="null"/>, <see cref="JsonSerializerOptions.Web"/> is used (camelCase property names).
    /// </summary>
    /// <remarks>For Native AOT, set options whose <see cref="JsonSerializerOptions.TypeInfoResolver"/> is a source-generated context covering the params and results.</remarks>
    public JsonSerializerOptions? SerializerOptions { get; set; }

    /// <summary>The file name (without extension) build-time generation writes the document to, instead of its document name.</summary>
    public string? BuildTimeDocumentName { get; set; }

    internal List<IOpenRpcMethodProvider> MethodProviders { get; } = [];

    internal List<IOpenRpcDocumentTransformer> DocumentTransformers { get; } = [];

    internal List<IOpenRpcSerializedDocumentTransformer> SerializedDocumentTransformers { get; } = [];

    /// <summary>Sets the document's info.</summary>
    /// <param name="title">The title of the API.</param>
    /// <param name="version">The version of the document.</param>
    /// <param name="description">A description of the API.</param>
    /// <returns>These options, for chaining.</returns>
    public OpenRpcOptions WithInfo(string title, string version, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);

        Info = new OpenRpcInfo { Title = title, Version = version, Description = description };
        return this;
    }

    /// <summary>Adds a server the API is available on.</summary>
    /// <param name="url">The server's URL, for example <c>ws://localhost:5000/rpc</c>.</param>
    /// <param name="name">A name for the server.</param>
    /// <returns>These options, for chaining.</returns>
    public OpenRpcOptions AddServer(string url, string? name = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        return AddServer(new OpenRpcServer { Url = url, Name = name });
    }

    /// <summary>Adds a server the API is available on.</summary>
    /// <param name="server">The server.</param>
    /// <returns>These options, for chaining.</returns>
    public OpenRpcOptions AddServer(OpenRpcServer server)
    {
        ArgumentNullException.ThrowIfNull(server);

        Servers.Add(server);
        return this;
    }

    /// <summary>
    /// Describes the public instance methods of <typeparamref name="TTarget"/>, the class a JSON-RPC server exposes.
    /// Parameters become params (a <see cref="CancellationToken"/> is skipped), and the return type, with any task
    /// unwrapped, becomes the result.
    /// </summary>
    /// <typeparam name="TTarget">The JSON-RPC target class.</typeparam>
    /// <param name="nameTransform">Turns a CLR method name into its JSON-RPC name, for example to camelCase it. Not applied to names set with <c>[OpenRpcMethod("name")]</c>.</param>
    /// <returns>These options, for chaining.</returns>
    public OpenRpcOptions AddMethods<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] TTarget>(
        Func<string, string>? nameTransform = null)
        => AddMethodProvider(new ReflectionOpenRpcMethodProvider(typeof(TTarget), nameTransform));

    /// <summary>Adds a method described by hand.</summary>
    /// <param name="method">The method.</param>
    /// <returns>These options, for chaining.</returns>
    public OpenRpcOptions AddMethod(OpenRpcMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);

        return AddMethodProvider(new StaticOpenRpcMethodProvider(method));
    }

    /// <summary>Adds a source of methods. Methods appear in the document in the order their providers were added.</summary>
    /// <param name="provider">The provider.</param>
    /// <returns>These options, for chaining.</returns>
    public OpenRpcOptions AddMethodProvider(IOpenRpcMethodProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        MethodProviders.Add(provider);
        return this;
    }

    /// <summary>Adds a document transformer created from the application services for each run.</summary>
    /// <typeparam name="TTransformer">The transformer type.</typeparam>
    /// <returns>These options, for chaining.</returns>
    public OpenRpcOptions AddDocumentTransformer<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TTransformer>()
        where TTransformer : IOpenRpcDocumentTransformer
    {
        DocumentTransformers.Add(new TypeBasedOpenRpcDocumentTransformer(typeof(TTransformer)));
        return this;
    }

    /// <summary>Adds a document transformer.</summary>
    /// <param name="transformer">The transformer.</param>
    /// <returns>These options, for chaining.</returns>
    public OpenRpcOptions AddDocumentTransformer(IOpenRpcDocumentTransformer transformer)
    {
        ArgumentNullException.ThrowIfNull(transformer);

        DocumentTransformers.Add(transformer);
        return this;
    }

    /// <summary>Adds a document transformer backed by a delegate.</summary>
    /// <param name="transformer">The delegate.</param>
    /// <returns>These options, for chaining.</returns>
    public OpenRpcOptions AddDocumentTransformer(Func<OpenRpcDocument, OpenRpcDocumentTransformerContext, CancellationToken, Task> transformer)
    {
        ArgumentNullException.ThrowIfNull(transformer);

        DocumentTransformers.Add(new DelegateOpenRpcDocumentTransformer(transformer));
        return this;
    }

    /// <summary>Adds a transformer of the serialized document.</summary>
    /// <param name="transformer">The transformer.</param>
    /// <returns>These options, for chaining.</returns>
    public OpenRpcOptions AddSerializedDocumentTransformer(IOpenRpcSerializedDocumentTransformer transformer)
    {
        ArgumentNullException.ThrowIfNull(transformer);

        SerializedDocumentTransformers.Add(transformer);
        return this;
    }

    /// <summary>Adds a transformer of the serialized document backed by a delegate.</summary>
    /// <param name="transformer">The delegate.</param>
    /// <returns>These options, for chaining.</returns>
    public OpenRpcOptions AddSerializedDocumentTransformer(Func<string, OpenRpcSerializedDocumentContext, CancellationToken, ValueTask<string>> transformer)
    {
        ArgumentNullException.ThrowIfNull(transformer);

        SerializedDocumentTransformers.Add(new DelegateOpenRpcSerializedDocumentTransformer(transformer));
        return this;
    }
}
