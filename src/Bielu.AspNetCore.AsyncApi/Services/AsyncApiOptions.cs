// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Bielu.AspNetCore.AsyncApi.Extensions;
using Bielu.AspNetCore.AsyncApi.Helpers;
using Bielu.AspNetCore.AsyncApi.Transformers;
using ByteBard.AsyncAPI;
using ByteBard.AsyncAPI.Models;
using ByteBard.AsyncAPI.Models.Interfaces;

namespace Bielu.AspNetCore.AsyncApi.Services;

/// <summary>
/// Options to support the construction of AsyncApi documents.
/// </summary>
public sealed class AsyncApiOptions
{
    internal readonly List<IAsyncApiDocumentTransformer> DocumentTransformers = [];
    internal readonly List<IAsyncApiOperationTransformer> OperationTransformers = [];
    internal readonly List<IAsyncApiSchemaTransformer> SchemaTransformers = [];
    internal readonly List<IAsyncApiSerializedDocumentTransformer> SerializedDocumentTransformers = [];
    internal Dictionary<string, AsyncApiServer> Servers { get; set; } = new();

    /// <summary>
    /// A default implementation for creating a schema reference ID for a given <see cref="JsonTypeInfo"/>.
    /// </summary>
    /// <param name="jsonTypeInfo">The <see cref="JsonTypeInfo"/> associated with the schema we are generating a reference ID for.</param>
    /// <returns>The reference ID to use for the schema or <see langword="null"/> if the schema should always be inlined.</returns>
    public static string? CreateDefaultSchemaReferenceId(JsonTypeInfo jsonTypeInfo) =>
        jsonTypeInfo.GetSchemaReferenceId();

    /// <summary>
    /// The version of the AsyncAPI specification to use. Defaults to <see cref="AsyncApiVersion.AsyncApi3_0"/>,
    /// which emits documents declaring <c>3.1.0</c>; <see cref="AsyncApiVersion.AsyncApi2_0"/> emits <c>2.6.0</c>.
    /// </summary>
    public AsyncApiVersion AsyncApiVersion { get; set; } = AsyncApiVersion.AsyncApi3_0;

    /// <summary>
    /// The specification version the document declares in its <c>asyncapi</c> field, when it should be an earlier
    /// minor version than the one <see cref="AsyncApiVersion"/> writes (<c>2.6.0</c> or <c>3.1.0</c>), for example
    /// <c>2.4.0</c> for a consumer that only reads that version. <see langword="null"/> (the default) declares the
    /// writer's version. It must be a full <c>major.minor.patch</c> version with the same major version as
    /// <see cref="AsyncApiVersion"/>, no newer than the writer's version; generation fails otherwise.
    /// </summary>
    /// <remarks>
    /// Only the declared version changes: the document is still written by the <see cref="AsyncApiVersion"/> writer,
    /// so a field the declared version doesn't know (such as a 2.5 server's <c>tags</c>) is written when the document
    /// has one. Leave those out of a document that declares an earlier version.
    /// </remarks>
    /// <example>
    /// <code>
    /// builder.Services.AddAsyncApi("confluent", options =>
    /// {
    ///     options.AsyncApiVersion = AsyncApiVersion.AsyncApi2_0;
    ///     options.SpecVersion = "2.4.0";
    /// });
    /// </code>
    /// </example>
    public string? SpecVersion { get; set; }

    /// <summary>
    /// The name of the AsyncApi document this <see cref="AsyncApiOptions"/> instance is associated with.
    /// </summary>
    public string DocumentName { get; internal set; } = AsyncApiGeneratorConstants.DefaultDocumentName;

    /// <summary>
    /// The name this document is exposed under to build-time generation (<c>dotnet getdocument</c>), which
    /// writes it to <c>&lt;Project&gt;_&lt;name&gt;.json</c> (or <c>&lt;Project&gt;.json</c> for <c>v1</c>).
    /// When <see langword="null"/>, <see cref="DocumentName"/> is used, unless a <c>Microsoft.AspNetCore.OpenApi</c>
    /// document has the same name, in which case <c>asyncapi-{DocumentName}</c> is used so the two documents
    /// are not written to the same file. Build-time generation fails if two documents end up with the same name.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.Services.AddOpenApi();
    /// builder.Services.AddAsyncApi(options => options.BuildTimeDocumentName = "events");
    /// // Build-time generation writes MyApi.json (OpenAPI) and MyApi_events.json (AsyncAPI).
    /// </code>
    /// </example>
    public string? BuildTimeDocumentName { get; set; }

    /// <summary>
    /// A delegate to determine how reference IDs should be created for schemas associated with types in the given AsyncApi document.
    /// </summary>
    /// <remarks>
    /// The default implementation uses the <see cref="CreateDefaultSchemaReferenceId"/> method to generate reference IDs. When
    /// the provided delegate returns <see langword="null"/>, the schema associated with the <see cref="JsonTypeInfo"/> will always be inlined.
    /// </remarks>
    public Func<JsonTypeInfo, string?> CreateSchemaReferenceId { get; set; } = CreateDefaultSchemaReferenceId;

    /// <summary>
    /// The <see cref="JsonSerializerOptions"/> used for JSON schema generation for this AsyncApi document,
    /// for example to control property naming (<see cref="JsonSerializerOptions.PropertyNamingPolicy"/>).
    /// </summary>
    /// <remarks>
    /// When set, these options take the place of the ASP.NET Core-wide
    /// <see cref="Microsoft.AspNetCore.Http.Json.JsonOptions.SerializerOptions"/> for schema generation only —
    /// the rest of the application's JSON (de)serialization behavior is unaffected. When <see langword="null"/>
    /// (the default), schema generation uses the ASP.NET Core-wide JSON options, matching runtime serialization.
    /// </remarks>
    public JsonSerializerOptions? AsyncApiJsonSchemaJsonOptions { get; set; }

    /// <summary>
    /// Registers a new document transformer on the current <see cref="AsyncApiOptions"/> instance.
    /// </summary>
    /// <typeparam name="TTransformerType">The type of the <see cref="IAsyncApiDocumentTransformer"/> to instantiate.</typeparam>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddDocumentTransformer<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]
    TTransformerType>()
        where TTransformerType : IAsyncApiDocumentTransformer
    {
        DocumentTransformers.Add(new TypeBasedAsyncApiDocumentTransformer(typeof(TTransformerType)));
        return this;
    }

    /// <summary>
    /// Registers a given instance of <see cref="IAsyncApiDocumentTransformer"/> on the current <see cref="AsyncApiOptions"/> instance.
    /// </summary>
    /// <param name="transformer">The <see cref="IAsyncApiDocumentTransformer"/> instance to use.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddDocumentTransformer(IAsyncApiDocumentTransformer transformer)
    {
        ArgumentNullException.ThrowIfNull(transformer);

        DocumentTransformers.Add(transformer);
        return this;
    }

    /// <summary>
    /// Registers a given delegate as a document transformer on the current <see cref="AsyncApiOptions"/> instance.
    /// </summary>
    /// <param name="transformer">The delegate representing the document transformer.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddDocumentTransformer(
        Func<AsyncApiDocument, AsyncApiDocumentTransformerContext, CancellationToken, Task> transformer)
    {
        ArgumentNullException.ThrowIfNull(transformer);

        DocumentTransformers.Add(new DelegateAsyncApiDocumentTransformer(transformer));
        return this;
    }

    /// <summary>
    /// Automatically populates <c>components.securitySchemes</c> from the ASP.NET Core authentication
    /// schemes registered on the application (resolved at document-generation time from
    /// <see cref="Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider"/>), and — unless
    /// disabled — references them from the document's servers so consumers treat them as required.
    /// </summary>
    /// <remarks>
    /// Built-in handlers (JWT bearer, cookies, Negotiate) are mapped out of the box. Handlers whose
    /// shape cannot be inferred (custom API-key handlers, OAuth2/OpenID Connect flows) are skipped by
    /// the default mapper; describe those by setting <see cref="AuthenticationDetectionOptions.Map"/>.
    /// Detection never overwrites a hand-authored scheme of the same name unless
    /// <see cref="AuthenticationDetectionOptions.OverwriteExisting"/> is set, so this composes with
    /// explicitly declared schemes. Call this only on documents that should surface authentication —
    /// it is opt-in per document.
    /// <para>
    /// Detection itself resolves schemes from the DI container. Opting into
    /// <see cref="AuthenticationDetectionOptions.AttachToAuthorizedOperations"/> additionally
    /// <strong>scans the loaded assemblies</strong> for <c>[AsyncApi]</c> types to find their
    /// <c>[Authorize]</c> annotations, which is not trim- or AOT-safe; see that property's remarks.
    /// </para>
    /// </remarks>
    /// <param name="configure">An optional delegate to customize the detection behavior.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions DetectAuthenticationSchemes(Action<AuthenticationDetectionOptions>? configure = null)
    {
        var detectionOptions = new AuthenticationDetectionOptions();
        configure?.Invoke(detectionOptions);
        DocumentTransformers.Add(new AuthenticationSchemeDocumentTransformer(detectionOptions));
        return this;
    }

    /// <summary>
    /// Registers a new operation transformer on the current <see cref="AsyncApiOptions"/> instance.
    /// </summary>
    /// <typeparam name="TTransformerType">The type of the <see cref="IAsyncApiOperationTransformer"/> to instantiate.</typeparam>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddOperationTransformer<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]
    TTransformerType>()
        where TTransformerType : IAsyncApiOperationTransformer
    {
        OperationTransformers.Add(new TypeBasedAsyncApiOperationTransformer(typeof(TTransformerType)));
        return this;
    }

    /// <summary>
    /// Registers a given instance of <see cref="IAsyncApiOperationTransformer"/> on the current <see cref="AsyncApiOptions"/> instance.
    /// </summary>
    /// <param name="transformer">The <see cref="IAsyncApiOperationTransformer"/> instance to use.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddOperationTransformer(IAsyncApiOperationTransformer transformer)
    {
        ArgumentNullException.ThrowIfNull(transformer);

        OperationTransformers.Add(transformer);
        return this;
    }

    /// <summary>
    /// Registers a given delegate as an operation transformer on the current <see cref="AsyncApiOptions"/> instance.
    /// </summary>
    /// <param name="transformer">The delegate representing the operation transformer.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddOperationTransformer(
        Func<AsyncApiOperation, AsyncApiOperationTransformerContext, CancellationToken, Task> transformer)
    {
        ArgumentNullException.ThrowIfNull(transformer);

        OperationTransformers.Add(new DelegateAsyncApiOperationTransformer(transformer));
        return this;
    }

    /// <summary>
    /// Registers a new schema transformer on the current <see cref="AsyncApiOptions"/> instance.
    /// </summary>
    /// <typeparam name="TTransformerType">The type of the <see cref="IAsyncApiSchemaTransformer"/> to instantiate.</typeparam>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddSchemaTransformer<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]
    TTransformerType>()
        where TTransformerType : IAsyncApiSchemaTransformer
    {
        SchemaTransformers.Add(new TypeBasedAsyncApiSchemaTransformer(typeof(TTransformerType)));
        return this;
    }

    /// <summary>
    /// Registers a given instance of <see cref="IAsyncApiOperationTransformer"/> on the current <see cref="AsyncApiOptions"/> instance.
    /// </summary>
    /// <param name="transformer">The <see cref="IAsyncApiOperationTransformer"/> instance to use.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddSchemaTransformer(IAsyncApiSchemaTransformer transformer)
    {
        ArgumentNullException.ThrowIfNull(transformer);

        SchemaTransformers.Add(transformer);
        return this;
    }

    /// <summary>
    /// Registers a given delegate as a schema transformer on the current <see cref="AsyncApiOptions"/> instance.
    /// </summary>
    /// <param name="transformer">The delegate representing the schema transformer.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddSchemaTransformer(
        Func<AsyncApiJsonSchema, AsyncApiJsonSchemaTransformerContext, CancellationToken, Task> transformer)
    {
        ArgumentNullException.ThrowIfNull(transformer);

        SchemaTransformers.Add(new DelegateAsyncApiSchemaTransformer(transformer));
        return this;
    }

    /// <summary>
    /// Registers a given instance of <see cref="IAsyncApiSerializedDocumentTransformer"/> on the current
    /// <see cref="AsyncApiOptions"/> instance.
    /// </summary>
    /// <param name="transformer">The <see cref="IAsyncApiSerializedDocumentTransformer"/> instance to use.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    /// <remarks>
    /// Serialized-document transformers run after the document has been written out, in registration
    /// order, each against the output of the last. Prefer <see cref="AddDocumentTransformer(IAsyncApiDocumentTransformer)"/>
    /// unless the transformation is genuinely one over the wire representation.
    /// </remarks>
    public AsyncApiOptions AddSerializedDocumentTransformer(IAsyncApiSerializedDocumentTransformer transformer)
    {
        ArgumentNullException.ThrowIfNull(transformer);

        SerializedDocumentTransformers.Add(transformer);
        return this;
    }

    /// <summary>
    /// Registers a given delegate as a serialized-document transformer on the current
    /// <see cref="AsyncApiOptions"/> instance.
    /// </summary>
    /// <param name="transformer">The delegate representing the serialized-document transformer.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddSerializedDocumentTransformer(
        Func<string, AsyncApiSerializedDocumentContext, CancellationToken, ValueTask<string>> transformer)
    {
        ArgumentNullException.ThrowIfNull(transformer);

        SerializedDocumentTransformers.Add(new DelegateAsyncApiSerializedDocumentTransformer(transformer));
        return this;
    }

    /// <summary>
    /// Adds a server to the AsyncApi document.
    /// </summary>
    /// <param name="name">The server name.</param>
    /// <param name="url">The server URL.</param>
    /// <param name="protocol">The server protocol (mqtt, http, ws, etc.).</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddServer(string name, string url, string protocol)
        => AddServer(name, url, protocol, pathName: null);

    /// <summary>
    /// Adds a server to the AsyncApi document, addressed at a path below its root.
    /// </summary>
    /// <param name="name">The server name.</param>
    /// <param name="url">The server URL.</param>
    /// <param name="protocol">The server protocol (mqtt, http, ws, etc.).</param>
    /// <param name="pathName">The path appended to the server URL, or <see langword="null"/> for a server addressed at its root.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    // This is the only four-parameter overload, deliberately. It used to share that arity with a
    // `configure` overload, which made `AddServer(name, url, protocol, null)` ambiguous (CS0121) —
    // null converts to both string? and Action<AsyncApiServer>, and no annotation makes either one
    // better. `configure` moved to a fifth parameter instead, which also lets a path and a
    // configuration callback be used together; the old four-argument shape could not do both.
    public AsyncApiOptions AddServer(string name, string url, string protocol, string? pathName)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(protocol);

        // Extract host from URL (remove protocol prefix if present)
        var host = url.Contains("://") ? url.Split("://")[1] : url;
        var sanitizedName = AsyncApiNamingHelper.SanitizeKey(name);

        Servers[sanitizedName] = new AsyncApiServer { Host = host, PathName = pathName, Protocol = protocol };
        return this;
    }

    /// <summary>
    /// Adds a server to the AsyncApi document, configured by a delegate.
    /// </summary>
    /// <param name="name">The server name.</param>
    /// <param name="url">The server URL.</param>
    /// <param name="protocol">The server protocol (mqtt, http, ws, etc.).</param>
    /// <param name="pathName">The path appended to the server URL, or <see langword="null"/> for a server addressed at its root.</param>
    /// <param name="configure">A delegate applied to the server before it is added, for properties this method does not take directly.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    /// <remarks>
    /// <paramref name="pathName"/> comes before <paramref name="configure"/> so that this method has an
    /// arity of its own. Sharing four parameters with the overload above made an untyped
    /// <c>AddServer(name, url, protocol, null)</c> fail to compile.
    /// </remarks>
    public AsyncApiOptions AddServer(string name, string url, string protocol, string? pathName, Action<AsyncApiServer> configure)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(protocol);
        ArgumentNullException.ThrowIfNull(configure);

        var host = url.Contains("://") ? url.Split("://")[1] : url;
        var server = new AsyncApiServer { Host = host, PathName = pathName, Protocol = protocol };
        var sanitizedName = AsyncApiNamingHelper.SanitizeKey(name);

        configure(server);
        Servers[sanitizedName] = server;
        return this;
    }

    /// <summary>
    /// The default content type for messages in the AsyncApi document.
    /// </summary>
    public string? DefaultContentType { get; set; }

    /// <summary>
    /// The info object for the AsyncApi document.
    /// </summary>
    public AsyncApiInfo? Info { get; set; }

    /// <summary>
    /// Sets the default content type for the AsyncApi document.
    /// </summary>
    public AsyncApiOptions WithDefaultContentType(string contentType)
    {
        ArgumentNullException.ThrowIfNull(contentType);
        DefaultContentType = contentType;
        return this;
    }

    /// <summary>
    /// Sets the info properties for the AsyncApi document.
    /// </summary>
    public AsyncApiOptions WithInfo(string title, string version)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(version);
        Info ??= new AsyncApiInfo();
        Info.Title = title;
        Info.Version = version;
        return this;
    }

    /// <summary>
    /// Configures the info object using a delegate.
    /// </summary>
    public AsyncApiOptions WithInfo(Action<AsyncApiInfo> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        Info ??= new AsyncApiInfo();
        configure(Info);
        return this;
    }

    /// <summary>
    /// Sets the description for the AsyncApi document.
    /// </summary>
    public AsyncApiOptions WithDescription(string description)
    {
        ArgumentNullException.ThrowIfNull(description);
        Info ??= new AsyncApiInfo();
        Info.Description = description;
        return this;
    }

    /// <summary>
    /// Sets the license for the AsyncApi document.
    /// </summary>
    public AsyncApiOptions WithLicense(string name, string? url = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Info ??= new AsyncApiInfo();
        Info.License = new AsyncApiLicense { Name = name };
        if (url != null)
        {
            Info.License.Url = new Uri(url);
        }

        return this;
    }

    // Get-only, like IncludeOnlyChannels: nothing in the repo assigned either dictionary and callers
    // add through AddOperationBinding/AddChannelBinding. Removing the setters is a deliberate break
    // taken before the 1.0.0 public API baseline froze, because a settable property cannot lose its
    // setter afterwards without breaking consumers.
    /// <summary>
    /// Operation bindings collection, keyed by operation name.
    /// </summary>
    /// <remarks>
    /// The dictionary's contents can be added to, replaced and cleared; the dictionary
    /// <em>instance</em> cannot be replaced. Assigning a whole new dictionary was possible before
    /// 1.0.0 and is not any more — build the contents up instead, or call
    /// <see cref="AddOperationBinding"/>.
    /// </remarks>
    public IDictionary<string, IList<IOperationBinding>> OperationBindings { get; } = new Dictionary<string, IList<IOperationBinding>>();

    /// <summary>
    /// Channel bindings collection, keyed by channel name.
    /// </summary>
    /// <remarks>
    /// The dictionary's contents can be added to, replaced and cleared; the dictionary
    /// <em>instance</em> cannot be replaced. Assigning a whole new dictionary was possible before
    /// 1.0.0 and is not any more — build the contents up instead, or call
    /// <see cref="AddChannelBinding"/>.
    /// </remarks>
    public IDictionary<string, IList<IChannelBinding>> ChannelBindings { get; } = new Dictionary<string, IList<IChannelBinding>>();

    /// <summary>
    /// Message bindings collection, keyed by the name a <c>[Message(BindingsRef = "...")]</c> refers to.
    /// </summary>
    /// <remarks>
    /// The dictionary's contents can be added to, replaced and cleared; the dictionary
    /// <em>instance</em> cannot be replaced. Build the contents up, or call <see cref="AddMessageBinding"/>.
    /// </remarks>
    public IDictionary<string, IList<IMessageBinding>> MessageBindings { get; } = new Dictionary<string, IList<IMessageBinding>>();

    /// <summary>
    /// Server bindings collection, keyed by server name.
    /// </summary>
    /// <remarks>
    /// The dictionary's contents can be added to, replaced and cleared; the dictionary
    /// <em>instance</em> cannot be replaced. Build the contents up, or call <see cref="AddServerBinding"/>.
    /// </remarks>
    public IDictionary<string, IList<IServerBinding>> ServerBindings { get; } = new Dictionary<string, IList<IServerBinding>>();

    /// <summary>
    /// When non-empty, only channels whose sanitized key appears in this set are included in the
    /// generated document. Useful when multiple hubs share an assembly and you need each AsyncAPI
    /// document to expose only its own hub. Comparison is case-insensitive.
    /// </summary>
    public ISet<string> IncludeOnlyChannels { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Adds a channel name to <see cref="IncludeOnlyChannels"/>, sanitizing it the same way channel
    /// keys are sanitized during document generation, so raw channel names (e.g. containing slashes
    /// or spaces) match the generated keys.
    /// </summary>
    public AsyncApiOptions AddIncludedChannel(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        IncludeOnlyChannels.Add(AsyncApiNamingHelper.SanitizeKey(name));
        return this;
    }

    /// <summary>
    /// When non-empty, only members carrying at least one of these tags are used in the document.
    /// A member's tags are those of its <c>[AsyncApiTags]</c>, of its class's <c>[AsyncApiTags]</c>, and the
    /// <c>Tags</c> of its <c>[SendOperation]</c>/<c>[ReceiveOperation]</c> attributes. Comparison is case-insensitive.
    /// </summary>
    /// <remarks>
    /// The filter applies to whole members: a member that is left out contributes none of its channel,
    /// messages and operations. The Wolverine integration applies the same rules to the <c>[AsyncApiTags]</c> of its
    /// message classes; channels that other document transformers add are not filtered.
    /// </remarks>
    public ISet<string> IncludedTags { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Members carrying any of these tags are left out of the document, even when <see cref="IncludedTags"/>
    /// matches them. Tags are matched as for <see cref="IncludedTags"/>.
    /// </summary>
    public ISet<string> ExcludedTags { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Adds a tag to <see cref="IncludedTags"/>.</summary>
    /// <returns>The same options, for chaining.</returns>
    /// <example>
    /// <code>
    /// builder.Services.AddAsyncApi("billing", options => options.AddIncludedTag("billing"));
    /// </code>
    /// </example>
    public AsyncApiOptions AddIncludedTag(string tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        IncludedTags.Add(tag);
        return this;
    }

    /// <summary>Adds a tag to <see cref="ExcludedTags"/>.</summary>
    /// <returns>The same options, for chaining.</returns>
    /// <example>
    /// <code>
    /// builder.Services.AddAsyncApi("public", options => options.AddExcludedTag("internal"));
    /// </code>
    /// </example>
    public AsyncApiOptions AddExcludedTag(string tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        ExcludedTags.Add(tag);
        return this;
    }

    /// <summary>
    /// Whether something carrying <paramref name="tags"/> is used in this document: it has one of the
    /// <see cref="IncludedTags"/> (when there are any) and none of the <see cref="ExcludedTags"/>.
    /// </summary>
    internal bool IncludesTags(IReadOnlyCollection<string> tags) =>
        (IncludedTags.Count == 0 || tags.Any(IncludedTags.Contains))
        && !tags.Any(ExcludedTags.Contains);

    /// <summary>
    /// When non-empty, the document keeps only the servers whose <c>protocol</c> is in this set, and only the
    /// channels on those servers. Comparison is case-insensitive.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The filter runs after the document transformers, so it applies to every channel, including those that
    /// integrations such as Wolverine add, not only to <c>[Channel]</c> members.
    /// </para>
    /// <para>
    /// A channel is kept when it lists one of the kept servers. A channel that lists no server is kept only when it
    /// has a binding of one of the protocols (for example a <c>kafka</c> channel binding); otherwise it is removed,
    /// although AsyncAPI reads a channel without servers as available on every server. Kept channels lose their
    /// references to removed servers, and operations on removed channels are removed. A reply on a removed channel
    /// loses its channel and messages, and is removed when it has no address left.
    /// </para>
    /// </remarks>
    public ISet<string> IncludedProtocols { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Adds a protocol, such as <c>kafka</c> or <c>sqs</c>, to <see cref="IncludedProtocols"/>.</summary>
    /// <returns>The same options, for chaining.</returns>
    /// <example>
    /// <code>
    /// builder.Services.AddAsyncApi("kafka", options => options
    ///     .AddServer("broker", "localhost:9092", "kafka")
    ///     .AddServer("queues", "sqs.eu-west-1.amazonaws.com", "sqs")
    ///     .AddIncludedProtocol("kafka"));
    /// </code>
    /// </example>
    public AsyncApiOptions AddIncludedProtocol(string protocol)
    {
        ArgumentNullException.ThrowIfNull(protocol);
        IncludedProtocols.Add(protocol);
        return this;
    }

    /// <summary>
    /// Predicates an integration (such as API versioning) uses to leave declared members out of this document.
    /// A member is used only when every predicate returns <see langword="true"/>. They run on the metadata
    /// provider's output, before any channel, message, schema or operation is created, so they apply to the
    /// reflection-based and source-generated providers alike.
    /// </summary>
    internal List<Func<Models.Metadata.AsyncApiTypeMetadata, Models.Metadata.AsyncApiMemberMetadata, bool>> MemberFilters { get; } = [];

    /// <summary>
    /// Adds a predicate that decides whether a declared member (an <c>[AsyncApi]</c> class or one of its
    /// <c>[Channel]</c> methods) is used in this document.
    /// </summary>
    /// <remarks>
    /// A member is used only when every filter returns <see langword="true"/>, including the ones integrations
    /// such as API versioning add. Filters run on the metadata provider's output, before any channel, message,
    /// schema or operation is created, so they apply to the reflection-based and source-generated providers
    /// alike. A filtered-out member contributes nothing: its channel, messages and operations are all left out.
    /// Channels that document transformers add (Wolverine's, for example) are not members and are not filtered.
    /// </remarks>
    /// <param name="filter">
    /// Receives the declaring type and the member, and returns <see langword="true"/> to keep the member.
    /// For a class-level <c>[Channel]</c>, the member is the type itself.
    /// </param>
    /// <returns>The same options, for chaining.</returns>
    /// <example>
    /// <code>
    /// builder.Services.AddAsyncApi("public", options => options
    ///     .AddMemberFilter((type, member) => type.Type.Namespace?.EndsWith(".Internal") != true));
    /// </code>
    /// </example>
    public AsyncApiOptions AddMemberFilter(
        Func<Models.Metadata.AsyncApiTypeMetadata, Models.Metadata.AsyncApiMemberMetadata, bool> filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        MemberFilters.Add(filter);
        return this;
    }

    /// <summary>
    /// Adds an operation binding.
    /// </summary>
    public AsyncApiOptions AddOperationBinding(string name, IOperationBinding binding)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(binding);

        if (!OperationBindings.ContainsKey(name))
        {
            OperationBindings[name] = new List<IOperationBinding>();
        }

        OperationBindings[name].Add(binding);
        return this;
    }

    internal Dictionary<string, AsyncApiOperationTrait> OperationTraits { get; } = new();

    internal Dictionary<string, AsyncApiMessageTrait> MessageTraits { get; } = new();

    /// <summary>
    /// Registers an operation trait in <c>components/operationTraits</c>. Operations opt in with
    /// <c>Traits</c> on the operation attributes.
    /// </summary>
    /// <param name="name">The key of the trait in <c>components/operationTraits</c>.</param>
    /// <param name="trait">The operation trait.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddOperationTrait(string name, AsyncApiOperationTrait trait)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(trait);

        OperationTraits[AsyncApiNamingHelper.SanitizeKey(name)] = trait;
        return this;
    }

    /// <summary>
    /// Registers a message trait in <c>components/messageTraits</c>. Messages opt in with
    /// <see cref="Bielu.AspNetCore.AsyncApi.Attributes.MessageAttribute.Traits"/>.
    /// </summary>
    /// <param name="name">The key of the trait in <c>components/messageTraits</c>.</param>
    /// <param name="trait">The message trait.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddMessageTrait(string name, AsyncApiMessageTrait trait)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(trait);

        MessageTraits[AsyncApiNamingHelper.SanitizeKey(name)] = trait;
        return this;
    }

    internal Dictionary<string, AsyncApiSecurityScheme> SecuritySchemes { get; } = new();

    internal Dictionary<string, List<string>> ServerSecurity { get; } = new();

    /// <summary>
    /// Registers a security scheme in <c>components/securitySchemes</c> so operations
    /// (<c>SecuritySchemes</c> on the operation attributes) and servers (<see cref="AddServerSecurity"/>) can require it.
    /// </summary>
    /// <param name="name">The key of the scheme in <c>components/securitySchemes</c>.</param>
    /// <param name="scheme">The security scheme.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddSecurityScheme(string name, AsyncApiSecurityScheme scheme)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(scheme);

        SecuritySchemes[AsyncApiNamingHelper.SanitizeKey(name)] = scheme;
        return this;
    }

    /// <summary>
    /// Requires the named security schemes on a server declared with <c>AddServer</c>.
    /// </summary>
    /// <param name="serverName">The name of the server, as passed to <c>AddServer</c>.</param>
    /// <param name="schemeNames">The keys of the schemes in <c>components/securitySchemes</c>.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddServerSecurity(string serverName, params string[] schemeNames)
    {
        ArgumentNullException.ThrowIfNull(serverName);
        ArgumentNullException.ThrowIfNull(schemeNames);

        var key = AsyncApiNamingHelper.SanitizeKey(serverName);
        if (!ServerSecurity.TryGetValue(key, out var schemes))
        {
            ServerSecurity[key] = schemes = [];
        }

        schemes.AddRange(schemeNames.Select(AsyncApiNamingHelper.SanitizeKey));
        return this;
    }

    /// <summary>
    /// Adds a channel binding. It is registered in <c>components/channelBindings</c> under
    /// <paramref name="name"/> and attached to every channel declared with a matching
    /// <c>[Channel(BindingsRef = "...")]</c>, and to the channel named <paramref name="name"/> when that
    /// channel declares no <c>BindingsRef</c> of its own.
    /// </summary>
    /// <param name="name">The channel name, or the name channels refer to through <c>BindingsRef</c>.</param>
    /// <param name="binding">The protocol-specific channel binding.</param>
    /// <returns>The same <see cref="AsyncApiOptions"/> instance, for chaining.</returns>
    public AsyncApiOptions AddChannelBinding(string name, IChannelBinding binding)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(binding);

        if (!ChannelBindings.ContainsKey(name))
        {
            ChannelBindings[name] = new List<IChannelBinding>();
        }

        ChannelBindings[name].Add(binding);
        return this;
    }

    /// <summary>
    /// Adds a message binding. It is registered in <c>components/messageBindings</c> under
    /// <paramref name="name"/> and attached to every message declared with a matching
    /// <c>[Message(BindingsRef = "...")]</c>.
    /// </summary>
    /// <param name="name">The name messages refer to through <c>BindingsRef</c>.</param>
    /// <param name="binding">The protocol-specific message binding.</param>
    /// <returns>The same <see cref="AsyncApiOptions"/> instance, for chaining.</returns>
    /// <example>
    /// <code>
    /// options.AddMessageBinding("orderPlaced", new KafkaMessageBinding { SchemaLookupStrategy = "TopicIdStrategy" });
    /// </code>
    /// </example>
    public AsyncApiOptions AddMessageBinding(string name, IMessageBinding binding)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(binding);

        if (!MessageBindings.ContainsKey(name))
        {
            MessageBindings[name] = new List<IMessageBinding>();
        }

        MessageBindings[name].Add(binding);
        return this;
    }

    /// <summary>
    /// Adds a server binding. It is registered in <c>components/serverBindings</c> under
    /// <paramref name="name"/> and attached to the server of the same name, when one was added with
    /// <c>AddServer</c>.
    /// </summary>
    /// <param name="name">The server name, as passed to <c>AddServer</c>.</param>
    /// <param name="binding">The protocol-specific server binding.</param>
    /// <returns>The same <see cref="AsyncApiOptions"/> instance, for chaining.</returns>
    /// <example>
    /// <code>
    /// options.AddServer("broker", "localhost:9092", "kafka");
    /// options.AddServerBinding("broker", new KafkaServerBinding { SchemaRegistryVendor = "confluent" });
    /// </code>
    /// </example>
    public AsyncApiOptions AddServerBinding(string name, IServerBinding binding)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(binding);

        if (!ServerBindings.ContainsKey(name))
        {
            ServerBindings[name] = new List<IServerBinding>();
        }

        ServerBindings[name].Add(binding);
        return this;
    }

    /// <summary>
    /// Gets the list of XML documentation files to use for populating descriptions.
    /// </summary>
    internal List<string> XmlDocumentationFiles { get; } = [];

    /// <summary>
    /// Includes the XML documentation from the specified file path to populate descriptions.
    /// </summary>
    /// <param name="filePath">The path to the XML documentation file.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions IncludeXmlComments(string filePath)
    {
        if (!string.IsNullOrEmpty(filePath))
        {
            XmlDocumentationFiles.Add(filePath);
        }

        return this;
    }

    /// <summary>
    /// Includes the XML documentation for the specified assembly to populate descriptions.
    /// </summary>
    /// <param name="assembly">The assembly to include XML documentation for.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions IncludeXmlComments(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        return IncludeXmlComments(GetXmlDocumentationPath(assembly));
    }

    /// <summary>The path of the XML documentation file the compiler writes next to <paramref name="assembly"/>.</summary>
    [UnconditionalSuppressMessage("SingleFile", "IL3000",
        Justification = "An empty Assembly.Location is exactly the single-file case this method " +
                        "handles: it falls back to AppContext.BaseDirectory rather than using the value.")]
    internal static string GetXmlDocumentationPath(Assembly assembly)
    {
        // Assembly.Location is an empty string for an assembly embedded in a single-file app, which
        // would otherwise reduce the path to a bare "{Name}.xml" resolved against the current working
        // directory. AppContext.BaseDirectory is the app directory in both layouts.
        var assemblyDirectory = string.IsNullOrEmpty(assembly.Location)
            ? AppContext.BaseDirectory
            : Path.GetDirectoryName(assembly.Location);

        return Path.Combine(
            assemblyDirectory is { Length: > 0 } directory ? directory : AppContext.BaseDirectory,
            $"{assembly.GetName().Name}.xml");
    }

    /// <summary>
    /// Collection of message examples registered fluently.
    /// Key is the payload type, value is a list of named examples.
    /// </summary>
    internal Dictionary<Type, List<MessageExample>> MessageExamples { get; } = [];

    /// <summary>
    /// When set to <see langword="true"/>, the first message example found for a payload type
    /// will also be surfaced as the <c>example</c> property in its JSON schema.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool SetSchemaExampleFromMessageExample { get; set; }

    /// <summary>
    /// Adds an example for a specific message payload type.
    /// </summary>
    /// <typeparam name="TPayload">The payload type.</typeparam>
    /// <param name="name">A machine-friendly name for the example.</param>
    /// <param name="payload">The example payload instance.</param>
    /// <param name="summary">An optional short summary of the example.</param>
    /// <returns>The <see cref="AsyncApiOptions"/> instance for further customization.</returns>
    public AsyncApiOptions AddMessageExample<TPayload>(string name, TPayload payload, string? summary = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(payload);

        var type = typeof(TPayload);
        if (!MessageExamples.ContainsKey(type))
        {
            MessageExamples[type] = [];
        }

        MessageExamples[type].Add(new MessageExample { Name = name, Value = payload, Summary = summary });
        return this;
    }
}

internal class MessageExample
{
    public required string Name { get; set; }
    public required object Value { get; set; }
    public string? Summary { get; set; }
}
