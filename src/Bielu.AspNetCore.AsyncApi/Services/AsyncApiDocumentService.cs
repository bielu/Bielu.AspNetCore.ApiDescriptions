// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Frozen;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bielu.AspNetCore.AsyncApi.Attributes;
using Bielu.AspNetCore.AsyncApi.Extensions;
using Bielu.AspNetCore.AsyncApi.Helpers;
using Bielu.AspNetCore.AsyncApi.Models.Metadata;
using Bielu.AspNetCore.AsyncApi.Services.Schemas;
using Bielu.AspNetCore.AsyncApi.Services.XmlDocs;
using Bielu.AspNetCore.AsyncApi.Transformers;
using ByteBard.AsyncAPI;
using ByteBard.AsyncAPI.Models;
using ByteBard.AsyncAPI.Models.Interfaces;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using static Bielu.AspNetCore.AsyncApi.Helpers.AttributeMetadataMapper;
using AttrOperationType = Bielu.AspNetCore.AsyncApi.Attributes.OperationType;

namespace Bielu.AspNetCore.AsyncApi.Services;

internal sealed class AsyncApiDocumentService(
    [ServiceKey] string documentName,
    IHostEnvironment hostEnvironment,
    IOptionsMonitor<AsyncApiOptions> optionsMonitor,
    IServiceProvider serviceProvider,
    IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions> jsonOptions,
    IServer? server = null) : IAsyncApiDocumentProvider
{
    private readonly AsyncApiOptions _options = optionsMonitor.Get(documentName);
    private readonly JsonSerializerOptions _jsonSerializerOptions = jsonOptions.Value.SerializerOptions;

    private readonly AsyncApiJsonSchemaService _componentService =
        serviceProvider.GetRequiredKeyedService<AsyncApiJsonSchemaService>(documentName);

    private readonly XmlDocumentationProvider _xmlDocumentationProvider =
        serviceProvider.GetRequiredKeyedService<XmlDocumentationProvider>(documentName);

    private readonly IAsyncApiMetadataProvider _metadataProvider =
        serviceProvider.GetRequiredKeyedService<IAsyncApiMetadataProvider>(documentName);

    private readonly Lazy<IReadOnlyDictionary<Type, MessageAttribute>?> _payloadMessageAttributes =
        new(() => serviceProvider.GetRequiredKeyedService<IAsyncApiMetadataProvider>(documentName).GetPayloadMessageAttributes());

    private static readonly FrozenSet<string> _disallowedHeaderParameters =
        new[] { HeaderNames.Accept, HeaderNames.Authorization, HeaderNames.ContentType }.ToFrozenSet(StringComparer
            .OrdinalIgnoreCase);

    public async Task<AsyncApiDocument> GetAsyncApiDocumentAsync(IServiceProvider scopedServiceProvider,
        HttpRequest? httpRequest = null, CancellationToken cancellationToken = default)
    {
        var schemaTransformers = _options.SchemaTransformers.Count > 0
            ? new IAsyncApiSchemaTransformer[_options.SchemaTransformers.Count]
            : [];
        var operationTransformers = _options.OperationTransformers.Count > 0
            ? new IAsyncApiOperationTransformer[_options.OperationTransformers.Count]
            : [];

        // Transformer instances activated for this generation request only (from type-based
        // registrations). This list owns those instances and is responsible for disposing them,
        // no matter which stage of generation fails or where cancellation happens. Caller-supplied
        // instance/delegate transformers are reused across every request and are deliberately never
        // added here - the caller owns their lifetime.
        var ownedTransformers = new List<object>();

        AsyncApiDocument document;
        try
        {
            InitializeTransformers(scopedServiceProvider, schemaTransformers, operationTransformers, ownedTransformers);

            foreach (var file in _options.XmlDocumentationFiles)
            {
                _xmlDocumentationProvider.Load(file);
            }

            document = new AsyncApiDocument
            {
                Id = $"urn:{AsyncApiNamingHelper.SanitizeKey(documentName)}",
                Info = GetAsyncApiInfo(),
                Servers = GetAsyncApiServers(httpRequest),
                Components = new AsyncApiComponents { Schemas = new Dictionary<string, AsyncApiMultiFormatSchema>() },
                Channels = new Dictionary<string, AsyncApiChannel>(StringComparer.Ordinal),
                Operations = new Dictionary<string, AsyncApiOperation>(StringComparer.Ordinal)
            };
            // Validates SpecVersion here so generation fails early; serialization declares the version itself.
            // The current snapshot, not the one cached with this service, so a reload that corrects it takes effect.
            var currentOptions = optionsMonitor.Get(documentName);
            document.Asyncapi = AsyncApiSerializationHelper.DeclaredSpecVersion(currentOptions, currentOptions.AsyncApiVersion);
            ApplyBindingsFromOptions(document);
            ApplySecurityFromOptions(document);

            await PopulateFromAttributeProjectAsync(document, scopedServiceProvider, schemaTransformers,
                operationTransformers, cancellationToken);

            await ApplyTransformersAsync(document, scopedServiceProvider, schemaTransformers, cancellationToken);

            // After the transformers, so channels that integrations add are filtered too.
            AsyncApiProtocolFilter.Apply(document, _options.IncludedProtocols);

            // After the transformers, which may still add a reply's channel, and after the protocol filter, whose
            // removed channels replies may point at. Unfiltered documents are left as they are.
            if (FiltersMembers || _options.IncludedProtocols.Count > 0)
            {
                AsyncApiReplyReconciler.Apply(document);
            }

            if (document.Components?.Schemas is not null)
            {
                document.Components.Schemas = new Dictionary<string, AsyncApiMultiFormatSchema>(
                    document.Components.Schemas.OrderBy(kvp => kvp.Key),
                    StringComparer.Ordinal);
            }

            // A 2.x document without channels is still served: AsyncApiSerializationHelper writes the required
            // 'channels' object empty, which the specification allows.
        }
        catch (Exception generationException)
        {
            // Cleanup must be attempted for every successfully activated instance regardless of
            // which stage failed (activation, population, transformation, or cancellation), but the
            // original failure must remain the primary/observable exception. Any disposal failures
            // are surfaced alongside it rather than silently swallowed or allowed to mask it.
            var disposalException = await FinalizeTransformersAsync(ownedTransformers);
            if (disposalException is not null)
            {
                throw new AggregateException(generationException, disposalException);
            }

            throw;
        }

        // Successful generation still owns the activated instances and must release them; a
        // disposal failure here has no original exception to be masked, so it is surfaced directly.
        var successDisposalException = await FinalizeTransformersAsync(ownedTransformers);
        if (successDisposalException is not null)
        {
            throw successDisposalException;
        }

        return document;
    }

    public Task<AsyncApiDocument> GetAsyncApiDocumentAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return GetAsyncApiDocumentAsync(serviceProvider, httpRequest: null, cancellationToken);
    }

    /// <summary>
    /// Scans candidate assemblies for types marked with AsyncApiAttribute and uses ChannelAttribute, MessageAttribute and OperationAttribute on those types and their members to populate the document's components, channels, messages, and operations.
    /// </summary>
    /// <param name="document">The AsyncApiDocument to populate; its Components, Schemas, and Messages collections will be created or updated.</param>
    /// <param name="schemaTransformers"></param>
    /// <param name="operationTransformers">Activated operation transformers to run against every generated operation.</param>
    /// <param name="cancellationToken">Token to observe for cancellation of async operations.</param>
    /// <param name="scopedServiceProvider"></param>
    private async Task PopulateFromAttributeProjectAsync(
        AsyncApiDocument document,
        IServiceProvider scopedServiceProvider,
        IAsyncApiSchemaTransformer[] schemaTransformers,
        IAsyncApiOperationTransformer[] operationTransformers,
        CancellationToken cancellationToken)
    {
        document.Components ??= new AsyncApiComponents();
        document.Components.Schemas ??= new Dictionary<string, AsyncApiMultiFormatSchema>();
        document.Components.Messages ??= new Dictionary<string, AsyncApiMessage>();

        // Tracks the identity (payload Type, or declaring member/operation) that first claimed each
        // component key during this generation pass. Two *different* payload types (or operations) that
        // sanitize to the same key are a collision and must be reported instead of silently discarding
        // the second registration's data; the same payload Type (or member/operation) reusing its own key
        // across multiple channels is not a collision and continues to be deduplicated as before. Schema
        // keys are tracked by AsyncApiJsonSchemaService per document, so document transformers share them.
        var messageKeyOwners = new Dictionary<string, Type>(StringComparer.Ordinal);
        var operationKeyOwners = new Dictionary<string, (MemberInfo Member, OperationAttribute Operation)>(StringComparer.Ordinal);

        foreach (var typeMetadata in _metadataProvider.GetMetadata(documentName))
        {
            foreach (var memberMetadata in typeMetadata.Members)
            {
                var channelAttr = memberMetadata.Channel;
                if (channelAttr is null) continue;

                var channelKey = AsyncApiNamingHelper.SanitizeKey(channelAttr.Name);
                if (_options.IncludeOnlyChannels.Count > 0 && !_options.IncludeOnlyChannels.Contains(channelKey))
                    continue;

                var tags = TagsOf(typeMetadata, memberMetadata);
                if (!IncludedByTags(memberMetadata, tags) || !IncludedByMemberFilters(typeMetadata, memberMetadata))
                    continue;

                var channel = GetOrCreateChannel(document, channelAttr, channelKey, memberMetadata.Member);

                ApplyChannelParametersFromMetadata(channel, memberMetadata);
                ApplyChannelServersFromAttributes(document, channel, channelAttr);

                var messageRefs = await ApplyChannelMessagesFromMetadataAsync(
                    document, channel, memberMetadata, scopedServiceProvider, schemaTransformers,
                    messageKeyOwners, cancellationToken);

                await ApplyOperationsFromMetadataAsync(
                    document, channel, memberMetadata, messageRefs, scopedServiceProvider, schemaTransformers,
                    operationTransformers, messageKeyOwners, operationKeyOwners, tags, cancellationToken);
            }
        }
    }

    /// <summary>
    /// The <c>[AsyncApiTags]</c> tags of the declaring type and of the member, which are added to every
    /// operation the member declares.
    /// </summary>
    private static List<string> TagsOf(AsyncApiTypeMetadata typeMetadata, AsyncApiMemberMetadata memberMetadata) =>
        typeMetadata.Tags.Concat(memberMetadata.Tags).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>
    /// Applies <see cref="AsyncApiOptions.IncludedTags"/> and <see cref="AsyncApiOptions.ExcludedTags"/> to the
    /// member's <c>[AsyncApiTags]</c> tags together with the tags of its operations.
    /// </summary>
    private bool IncludedByTags(AsyncApiMemberMetadata memberMetadata, List<string> tags)
    {
        if (_options.IncludedTags.Count == 0 && _options.ExcludedTags.Count == 0)
        {
            return true;
        }

        var allTags = tags.Concat(memberMetadata.Operations.SelectMany(operation => operation.Tags ?? [])).ToList();
        return (_options.IncludedTags.Count == 0 || allTags.Any(_options.IncludedTags.Contains))
               && !allTags.Any(_options.ExcludedTags.Contains);
    }

    /// <summary>Whether any option may leave declared members out of the document.</summary>
    private bool FiltersMembers =>
        _options.IncludeOnlyChannels.Count > 0
        || _options.IncludedTags.Count > 0
        || _options.ExcludedTags.Count > 0
        || _options.MemberFilters.Count > 0;

    private bool IncludedByMemberFilters(AsyncApiTypeMetadata typeMetadata, AsyncApiMemberMetadata memberMetadata)
    {
        foreach (var filter in _options.MemberFilters)
        {
            if (!filter(typeMetadata, memberMetadata))
            {
                return false;
            }
        }

        return true;
    }

    private AsyncApiChannel GetOrCreateChannel(AsyncApiDocument document, ChannelAttribute channelAttr,
        string sanitizedKey, MemberInfo member)
    {
        if (document.Channels.TryGetValue(sanitizedKey, out var existing))
        {
            // Sanitizing drops characters, so two different channel names ("orders/created" and
            // "orderscreated") can share a key. Merging them would put both channels' messages and
            // operations under the first channel's address, so a different address is a collision.
            if (!string.Equals(existing.Address, channelAttr.Name, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"AsyncAPI channel '{channelAttr.Name}' declared on '{DescribeMember(member)}' has the same " +
                    $"channel key '{sanitizedKey}' as channel '{existing.Address}' once characters that are not " +
                    "allowed in a component key are removed. Rename one of the channels so their keys differ.");
            }

            existing.Description ??=
                channelAttr.Description ?? _xmlDocumentationProvider.GetDocumentation(member)?.Summary;
            existing.Address ??= channelAttr.Name;
            existing.ExternalDocs ??= CreateExternalDocs(channelAttr.ExternalDocsUrl, channelAttr.ExternalDocsDescription);
            AttachChannelBindings(document, existing, channelAttr.BindingsRef);
            return existing;
        }

        var created = new AsyncApiChannel
        {
            Address = channelAttr.Name,
            Description = channelAttr.Description ??
                          _xmlDocumentationProvider.GetDocumentation(member)?.Summary ?? string.Empty,
        };

        created.ExternalDocs = CreateExternalDocs(channelAttr.ExternalDocsUrl, channelAttr.ExternalDocsDescription);

        // Without an explicit BindingsRef, a channel picks up the bindings registered under its own name.
        AttachChannelBindings(document, created,
            string.IsNullOrWhiteSpace(channelAttr.BindingsRef) ? sanitizedKey : channelAttr.BindingsRef);
        document.Channels[sanitizedKey] = created;
        return created;
    }

    /// <summary>
    /// Attaches a channel bindings item registered in <c>components/channelBindings</c> (via
    /// <see cref="AsyncApiOptions.AddChannelBinding"/>) to the channel referenced by <paramref name="bindingsRef"/>.
    /// </summary>
    private static void AttachChannelBindings(AsyncApiDocument document, AsyncApiChannel channel, string? bindingsRef)
    {
        if (string.IsNullOrWhiteSpace(bindingsRef))
        {
            return;
        }

        if (document.Components?.ChannelBindings is { } registered &&
            registered.TryGetValue(AsyncApiNamingHelper.SanitizeKey(bindingsRef), out var bindings))
        {
            channel.Bindings = bindings;
        }
    }

    /// <summary>
    /// Attaches an operation bindings item registered in <c>components/operationBindings</c> (via
    /// <see cref="AsyncApiOptions.AddOperationBinding"/>) to the operation referenced by <paramref name="bindingsRef"/>.
    /// </summary>
    private static void AttachOperationBindings(AsyncApiDocument document, AsyncApiOperation operation,
        string? bindingsRef)
    {
        if (string.IsNullOrWhiteSpace(bindingsRef))
        {
            return;
        }

        if (document.Components?.OperationBindings is not { } registered)
        {
            return;
        }

        if (registered.TryGetValue(bindingsRef, out var bindings) ||
            registered.TryGetValue(AsyncApiNamingHelper.SanitizeKey(bindingsRef), out bindings))
        {
            operation.Bindings = bindings;
        }
    }

    private void ApplyChannelParametersFromMetadata(AsyncApiChannel channel, AsyncApiMemberMetadata memberMetadata)
    {
        var paramAttrs = memberMetadata.Parameters;
        var xmlDoc = _xmlDocumentationProvider.GetDocumentation(memberMetadata.Member);
        foreach (var p in paramAttrs)
        {
            if (!channel.Parameters.ContainsKey(p.Name))
            {
                channel.Parameters[p.Name] = new AsyncApiParameter
                {
                    Description =
                        p.Description ?? (xmlDoc?.Parameters?.TryGetValue(p.Name, out var paramDesc) == true
                            ? paramDesc
                            : null),
                    Location = p.Location
                };
            }
        }
    }

    private static void ApplyChannelServersFromAttributes(AsyncApiDocument document, AsyncApiChannel channel,
        ChannelAttribute channelAttr)
    {
        if (channelAttr.Servers.Length == 0)
            return;

        foreach (var serverKey in channelAttr.Servers.Where(s => !string.IsNullOrWhiteSpace(s)))
        {
            var sanitizedServerKey = AsyncApiNamingHelper.SanitizeKey(serverKey);

            // Only add if it exists in root servers to avoid reference errors
            if (document.Servers == null || !document.Servers.ContainsKey(sanitizedServerKey))
            {
                continue;
            }

            // Compare the whole reference: a suffix match would treat "prod" as already present once
            // "eu-prod" is referenced. Server keys are case-sensitive in the document, so ordinal.
            var reference = $"#/servers/{sanitizedServerKey}";
            if (channel.Servers.Any(s => string.Equals(s.Reference?.Reference, reference, StringComparison.Ordinal)))
                continue;

            channel.Servers.Add(new AsyncApiServerReference(reference));
        }
    }

    private async Task<List<string>> ApplyChannelMessagesFromMetadataAsync(
        AsyncApiDocument document,
        AsyncApiChannel channel,
        AsyncApiMemberMetadata memberMetadata,
        IServiceProvider scopedServiceProvider,
        IAsyncApiSchemaTransformer[] schemaTransformers,
        Dictionary<string, Type> messageKeyOwners,
        CancellationToken cancellationToken)
    {
        var messageKeys = new List<string>();
        var messageAttrs = memberMetadata.Messages;

        foreach (var declaredAttr in messageAttrs)
        {
            // A parameterless [Message] describes the class it sits on; on a member there is no payload to document.
            if (declaredAttr.PayloadType is not { } payloadType)
                continue;

            var msgAttr = ResolveMessageAttribute(payloadType, declaredAttr)!;
            var messageKey = AsyncApiNamingHelper.SanitizeKey(msgAttr.MessageId
                             ?? msgAttr.Name
                             ?? ComputeSchemaKeyValue(payloadType));

            messageKeys.Add(messageKey);

            RegisterMessageKeyOwner(messageKey, payloadType, messageKeyOwners);

            if (channel.Messages.ContainsKey(messageKey))
                continue;

            var (schemaKey, payloadSchema) = await EnsureSchemaAsync(
                document, payloadType, scopedServiceProvider, schemaTransformers, cancellationToken);

            AsyncApiMultiFormatSchema payloadRef = schemaKey is not null
                ? new AsyncApiJsonSchemaReference($"#/components/schemas/{schemaKey}")
                : new AsyncApiMultiFormatSchema { Schema = payloadSchema as AsyncApiJsonSchema };

            var message = new AsyncApiMessage
            {
                Name = msgAttr.Name ?? messageKey,
                Title = msgAttr.Title ?? messageKey,
                Summary = msgAttr.Summary ?? _xmlDocumentationProvider.GetDocumentation(payloadType)?.Summary,
                Description = msgAttr.Description ?? _xmlDocumentationProvider.GetDocumentation(payloadType)?.Remarks,
                Payload = payloadRef
            };

            ApplyMessageExamples(message, payloadSchema as AsyncApiJsonSchema, payloadType,
                memberMetadata.MessageExamples, scopedServiceProvider);

            await ApplyMessageAttributeAsync(document, message, msgAttr, scopedServiceProvider, schemaTransformers, cancellationToken);

            if (!document.Components.Messages.ContainsKey(messageKey))
            {
                document.Components.Messages[messageKey] = message;
            }

            channel.Messages[messageKey] = new AsyncApiMessageReference($"#/components/messages/{messageKey}");
        }

        return messageKeys;
    }

    /// <summary>
    /// Combines the <see cref="MessageAttribute"/> placed on a payload class with the one declared on a member:
    /// whatever the member leaves unset falls back to the class. Returns whichever exists when only one does.
    /// </summary>
    private MessageAttribute? ResolveMessageAttribute(Type payloadType, MessageAttribute? declared)
    {
        // A provider that supplies class-level metadata (the source generator) is authoritative and needs no
        // reflection; otherwise read the attribute off the payload type.
        var typeAttr = _payloadMessageAttributes.Value is { } classAttributes
            ? classAttributes.GetValueOrDefault(payloadType)
            : payloadType.GetCustomAttribute<MessageAttribute>(inherit: false);
        if (typeAttr is null)
            return declared;
        if (declared is null)
            return typeAttr;

        return new MessageAttribute(payloadType, declared.Tags.Length > 0 ? declared.Tags : typeAttr.Tags)
        {
            HeadersType = declared.HeadersType ?? typeAttr.HeadersType,
            ContentType = declared.ContentType ?? typeAttr.ContentType,
            Name = declared.Name ?? typeAttr.Name,
            Title = declared.Title ?? typeAttr.Title,
            Summary = declared.Summary ?? typeAttr.Summary,
            Description = declared.Description ?? typeAttr.Description,
            BindingsRef = declared.BindingsRef ?? typeAttr.BindingsRef,
            MessageId = declared.MessageId ?? typeAttr.MessageId,
            CorrelationIdLocation = declared.CorrelationIdLocation ?? typeAttr.CorrelationIdLocation,
            CorrelationIdDescription = declared.CorrelationIdDescription ?? typeAttr.CorrelationIdDescription,
            ExternalDocsUrl = declared.ExternalDocsUrl ?? typeAttr.ExternalDocsUrl,
            ExternalDocsDescription = declared.ExternalDocsDescription ?? typeAttr.ExternalDocsDescription,
            Traits = declared.Traits.Length > 0 ? declared.Traits : typeAttr.Traits,
        };
    }

    private async Task ApplyMessageAttributeAsync(
        AsyncApiDocument document,
        AsyncApiMessage message,
        MessageAttribute messageAttr,
        IServiceProvider scopedServiceProvider,
        IAsyncApiSchemaTransformer[] schemaTransformers,
        CancellationToken cancellationToken)
    {
        ApplyMessageAttribute(document, message, messageAttr);

        if (messageAttr.HeadersType is { } headersType)
        {
            var (headersSchemaKey, headersSchema) = await EnsureSchemaAsync(
                document, headersType, scopedServiceProvider, schemaTransformers, cancellationToken);

            message.Headers = headersSchemaKey is not null
                ? new AsyncApiJsonSchemaReference($"#/components/schemas/{headersSchemaKey}")
                : new AsyncApiMultiFormatSchema { Schema = headersSchema as AsyncApiJsonSchema };
        }
    }

    /// <summary>
    /// Builds the <c>reply</c> object of an operation from its request/reply properties, or returns
    /// <see langword="null"/> when none of them is set.
    /// </summary>
    private static AsyncApiOperationReply? CreateOperationReply(OperationAttribute opAttr)
    {
        var hasChannel = !string.IsNullOrWhiteSpace(opAttr.ReplyChannel);
        var hasAddress = !string.IsNullOrWhiteSpace(opAttr.ReplyAddressLocation);
        if (!hasChannel && !hasAddress)
        {
            return null;
        }

        var reply = new AsyncApiOperationReply();
        if (hasAddress)
        {
            reply.Address = new AsyncApiOperationReplyAddress
            {
                Location = opAttr.ReplyAddressLocation,
                Description = opAttr.ReplyAddressDescription
            };
        }

        if (hasChannel)
        {
            var channelKey = AsyncApiNamingHelper.SanitizeKey(opAttr.ReplyChannel!);
            reply.Channel = new AsyncApiChannelReference($"#/channels/{channelKey}");
            if (opAttr.ReplyMessageIds.Length > 0)
            {
                reply.Messages = opAttr.ReplyMessageIds
                    .Select(id => new AsyncApiMessageReference(
                        $"#/channels/{channelKey}/messages/{AsyncApiNamingHelper.SanitizeKey(id)}"))
                    .ToList();
            }
        }

        return reply;
    }

    private Task<(string? SchemaKey, IAsyncApiSchema Schema)> EnsureSchemaAsync(
        AsyncApiDocument document,
        Type payloadType,
        IServiceProvider scopedServiceProvider,
        IAsyncApiSchemaTransformer[] schemaTransformers,
        CancellationToken cancellationToken) =>
        _componentService.GetOrCreateComponentSchemaAsync(
            document, payloadType, scopedServiceProvider, schemaTransformers, cancellationToken);

    /// <summary>
    /// Computes the key that would be used to name a schema/message for <paramref name="payloadType"/> when no
    /// explicit id was supplied, without recording or validating ownership of that key. Used only to derive
    /// default message ids; the schema component key itself is always resolved (and collision-checked) through
    /// <see cref="AsyncApiJsonSchemaService.GetOrCreateComponentSchemaAsync"/>.
    /// </summary>
    private string ComputeSchemaKeyValue(Type payloadType) =>
        _componentService.GetSchemaComponentKey(payloadType)
        ?? AsyncApiNamingHelper.SanitizeKey(ToCamelCase(payloadType.Name));

    /// <summary>
    /// Records <paramref name="payloadType"/> as the owner of <paramref name="messageKey"/>, unless it was
    /// already claimed by that same type. Throws when a <em>different</em> payload type already claimed the
    /// same message id, instead of silently keeping only the first message's data.
    /// </summary>
    private static void RegisterMessageKeyOwner(string messageKey, Type payloadType, Dictionary<string, Type> messageKeyOwners)
    {
        if (messageKeyOwners.TryGetValue(messageKey, out var owningType))
        {
            if (owningType != payloadType)
            {
                throw new InvalidOperationException(
                    $"AsyncAPI message id '{messageKey}' is already used for payload type '{owningType.FullName}' " +
                    $"and cannot also represent payload type '{payloadType.FullName}'. Assign distinct MessageId " +
                    "values (for example via [Message(MessageId = \"...\")]) to disambiguate these messages.");
            }
        }
        else
        {
            messageKeyOwners[messageKey] = payloadType;
        }
    }

    /// <summary>
    /// Records the (member, operation) pair that owns <paramref name="opId"/>. Returns <see langword="false"/>
    /// when the exact same operation was already registered (so the caller can skip re-processing it, as
    /// before), and throws when a <em>different</em> operation already claimed the same operation id instead of
    /// silently discarding it.
    /// </summary>
    private static bool RegisterOperationKeyOwner(
        string opId,
        MemberInfo member,
        OperationAttribute opAttr,
        Dictionary<string, (MemberInfo Member, OperationAttribute Operation)> operationKeyOwners)
    {
        if (operationKeyOwners.TryGetValue(opId, out var owner))
        {
            if (!ReferenceEquals(owner.Member, member) || !ReferenceEquals(owner.Operation, opAttr))
            {
                throw new InvalidOperationException(
                    $"AsyncAPI operation id '{opId}' is already used by '{DescribeMember(owner.Member)}' and cannot " +
                    $"also be used by '{DescribeMember(member)}'. Assign distinct OperationId values to disambiguate " +
                    "these operations.");
            }

            return false;
        }

        operationKeyOwners[opId] = (member, opAttr);
        return true;
    }

    private static string DescribeMember(MemberInfo member)
        => member.DeclaringType is { } declaringType ? $"{declaringType.FullName}.{member.Name}" : member.Name;

    /// <summary>
    /// Serializes an example value by its runtime type through the configured
    /// <see cref="JsonSerializerOptions.TypeInfoResolver"/>, so a source-generated <c>JsonSerializerContext</c> is honoured under trimming and Native AOT.
    /// </summary>
    private JsonNode? SerializeExample(object value)
        => JsonSerializer.SerializeToNode(value, _jsonSerializerOptions.GetTypeInfo(value.GetType()));

    private void ApplyMessageExamples(AsyncApiMessage message, AsyncApiJsonSchema? payloadSchema, Type payloadType,
        IReadOnlyList<MessageExampleAttribute> exampleAttrs, IServiceProvider scopedServiceProvider)
    {
        var examples = new List<AsyncApiMessageExample>();

        // 1. From attributes on the member
        foreach (var attr in exampleAttrs)
        {
            var example = new AsyncApiMessageExample { Name = attr.Name, Summary = attr.Summary };

            if (!string.IsNullOrEmpty(attr.Json))
            {
                example.Payload = new AsyncApiAny(JsonNode.Parse(attr.Json));
            }
            else if (attr.ProviderType != null)
            {
                var provider = ActivatorUtilities.CreateInstance(scopedServiceProvider, attr.ProviderType);

                if (provider is IAsyncApiMessageExampleProvider payloadProvider)
                {
                    var payloadValue = payloadProvider.GetExample();
                    if (payloadValue != null)
                    {
                        example.Payload = new AsyncApiAny(SerializeExample(payloadValue));
                    }
                }

                if (provider is IAsyncApiMessageHeaderExampleProvider headerProvider)
                {
                    var headerValue = headerProvider.GetHeaderExample();
                    // Headers is a map of header name to example value, not a single AsyncApiAny like
                    // Payload, so the provider's return value must serialize to a JSON object.
                    if (headerValue != null &&
                        SerializeExample(headerValue) is JsonObject headerNode)
                    {
                        example.Headers = headerNode.ToDictionary(kvp => kvp.Key, kvp => new AsyncApiAny(kvp.Value));
                    }
                }
            }

            examples.Add(example);
        }

        // 2. From fluent options
        if (_options.MessageExamples.TryGetValue(payloadType, out var fluentExamples))
        {
            foreach (var fluentExample in fluentExamples)
            {
                var example = new AsyncApiMessageExample
                {
                    Name = fluentExample.Name,
                    Summary = fluentExample.Summary,
                    Payload = new AsyncApiAny(SerializeExample(fluentExample.Value))
                };

                examples.Add(example);
            }
        }

        if (examples.Count > 0)
        {
            message.Examples = examples;

            if (_options.SetSchemaExampleFromMessageExample && payloadSchema != null)
            {
                payloadSchema.Examples ??= new List<AsyncApiAny>();
                if (payloadSchema.Examples.Count == 0 && examples[0].Payload != null)
                {
                    payloadSchema.Examples.Add(examples[0].Payload);
                }
            }
        }
    }

    /// <summary>
    /// Adds AsyncAPI operations to the document for each OperationAttribute found on the given member.
    /// </summary>
    /// <remarks>
    /// Creates operation IDs when missing, ensures payload schemas and message entries exist when a MessagePayloadType is provided (avoiding duplicates), applies tags, sets the operation action and channel reference, and attaches message references to the operation.
    /// </remarks>
    /// <param name="document">The AsyncAPI document to modify.</param>
    /// <param name="channel">The channel to which the operations belong.</param>
    /// <param name="memberMetadata">The member metadata (type or method) that declares OperationAttribute instances.</param>
    /// <param name="messageKeys">Existing message keys already associated with the channel; used as the initial set of messages for each operation.</param>
    /// <param name="scopedServiceProvider">Scoped service provider used to resolve services during schema creation.</param>
    /// <param name="schemaTransformers">Schema transformers applied when creating or retrieving payload schemas.</param>
    /// <param name="operationTransformers">Activated operation transformers run against each operation before it is added to the document.</param>
    /// <param name="messageKeyOwners">Tracks which payload type claimed each message component key during this generation pass.</param>
    /// <param name="operationKeyOwners">Tracks which member/operation claimed each operation id during this generation pass.</param>
    /// <param name="memberTags">The <c>[AsyncApiTags]</c> tags of the member and its type, added to every operation.</param>
    /// <param name="cancellationToken">Cancellation token to observe while performing async operations.</param>
    private async Task ApplyOperationsFromMetadataAsync(
        AsyncApiDocument document,
        AsyncApiChannel channel,
        AsyncApiMemberMetadata memberMetadata,
        List<string> messageKeys,
        IServiceProvider scopedServiceProvider,
        IAsyncApiSchemaTransformer[] schemaTransformers,
        IAsyncApiOperationTransformer[] operationTransformers,
        Dictionary<string, Type> messageKeyOwners,
        Dictionary<string, (MemberInfo Member, OperationAttribute Operation)> operationKeyOwners,
        List<string> memberTags,
        CancellationToken cancellationToken)
    {
        var opAttrs = memberMetadata.Operations;
        foreach (var opAttr in opAttrs)
        {
            var opId = opAttr.OperationId;
            if (string.IsNullOrWhiteSpace(opId))
            {
                opId = AsyncApiNamingHelper.SanitizeKey(
                    $"{memberMetadata.Member.DeclaringType?.Name ?? "Type"}_{memberMetadata.Member.Name}_{opAttr.OperationType}");
            }
            else
            {
                opId = AsyncApiNamingHelper.SanitizeKey(opId);
            }

            if (!RegisterOperationKeyOwner(opId, memberMetadata.Member, opAttr, operationKeyOwners))
                continue;

            // Process MessagePayloadType if present
            var operationMessageKeys = new List<string>(messageKeys);
            if (operationMessageKeys.Count == 0 && opAttr.MessagePayloadType is not null)
            {
                var payloadType = opAttr.MessagePayloadType;

                var (schemaKey, payloadSchema) = await EnsureSchemaAsync(
                    document, payloadType, scopedServiceProvider, schemaTransformers, cancellationToken);

                var messageKey = ComputeSchemaKeyValue(payloadType);
                RegisterMessageKeyOwner(messageKey, payloadType, messageKeyOwners);

                if (!document.Components.Messages.ContainsKey(messageKey))
                {
                    AsyncApiMultiFormatSchema payloadRef = schemaKey is not null
                        ? new AsyncApiJsonSchemaReference($"#/components/schemas/{schemaKey}")
                        : new AsyncApiMultiFormatSchema { Schema = payloadSchema as AsyncApiJsonSchema };

                    var message = new AsyncApiMessage
                    {
                        Name = messageKey,
                        Title = messageKey,
                        Summary = _xmlDocumentationProvider.GetDocumentation(payloadType)?.Summary,
                        Description = _xmlDocumentationProvider.GetDocumentation(payloadType)?.Remarks,
                        Payload = payloadRef
                    };
                    ApplyMessageExamples(message, payloadSchema as AsyncApiJsonSchema, payloadType,
                        memberMetadata.MessageExamples, scopedServiceProvider);

                    if (ResolveMessageAttribute(payloadType, memberMetadata.Messages.FirstOrDefault()) is { } messageAttribute)
                    {
                        await ApplyMessageAttributeAsync(document, message, messageAttribute, scopedServiceProvider, schemaTransformers, cancellationToken);
                    }

                    document.Components.Messages[messageKey] = message;
                }

                if (!channel.Messages.ContainsKey(messageKey))
                {
                    channel.Messages[messageKey] = new AsyncApiMessageReference($"#/components/messages/{messageKey}");
                }

                operationMessageKeys.Add(messageKey);
            }

            var op = new AsyncApiOperation
            {
                Title = opAttr.Title ?? opId,
                Summary =
                    opAttr.Summary ?? _xmlDocumentationProvider.GetDocumentation(memberMetadata.Member)?.Summary,
                Description = opAttr.Description ??
                              _xmlDocumentationProvider.GetDocumentation(memberMetadata.Member)?.Remarks,
            };

            op.Action = opAttr.OperationType == AttrOperationType.Send
                ? AsyncApiAction.Send
                : AsyncApiAction.Receive;

            op.Channel =
                new AsyncApiChannelReference($"#/channels/{AsyncApiNamingHelper.SanitizeKey(channel.Address!)}");

            AttachOperationBindings(document, op, opAttr.BindingsRef);
            op.ExternalDocs = CreateExternalDocs(opAttr.ExternalDocsUrl, opAttr.ExternalDocsDescription);

            op.Reply = CreateOperationReply(opAttr);

            foreach (var traitKey in opAttr.Traits)
            {
                op.Traits ??= new List<AsyncApiOperationTrait>();
                op.Traits.Add(new AsyncApiOperationTraitReference(
                    $"#/components/operationTraits/{AsyncApiNamingHelper.SanitizeKey(traitKey)}"));
            }

            if (opAttr.SecuritySchemes is { Length: > 0 })
            {
                op.Security ??= new List<AsyncApiSecurityScheme>();
                AuthenticationSchemeDocumentTransformer.AddReferences(
                    op.Security,
                    opAttr.SecuritySchemes.Select(AsyncApiNamingHelper.SanitizeKey).ToList());
            }

            var operationTags = (opAttr.Tags ?? []).Concat(memberTags).Distinct(StringComparer.Ordinal).ToArray();
            if (operationTags.Length > 0)
            {
                op.Tags ??= new List<AsyncApiTag>();
                AddTags(document, op.Tags, operationTags);
            }

            if (operationMessageKeys.Count > 0)
            {
                op.Messages ??= new List<AsyncApiMessageReference>();
                var channelKey = AsyncApiNamingHelper.SanitizeKey(channel.Address!);
                foreach (var msgKey in operationMessageKeys)
                {
                    // Reference from operation to channel's message to satisfy subset rule
                    var messageRef = new AsyncApiMessageReference($"#/channels/{channelKey}/messages/{msgKey}");
                    op.Messages.Add(messageRef);
                }
            }

            if (operationTransformers.Length > 0)
            {
                var operationTransformerContext = new AsyncApiOperationTransformerContext
                {
                    DocumentName = documentName,
                    ApplicationServices = scopedServiceProvider,
                    Document = document,
                    SchemaTransformers = schemaTransformers
                };

                foreach (var operationTransformer in operationTransformers)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await operationTransformer.TransformAsync(op, operationTransformerContext, cancellationToken);
                }
            }

            document.Operations[opId] = op;
        }
    }

    private static string ToCamelCase(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;
        return char.ToLowerInvariant(value[0]) + value.Substring(1);
    }

    /// <summary>
    /// Populates <paramref name="schemaTransformers"/> and <paramref name="operationTransformers"/> with the
    /// transformer instances to use for this generation request. Type-based registrations are activated into a
    /// fresh, per-request instance; every other registration (a caller-supplied instance or delegate) is reused
    /// as-is, since the caller owns its lifetime.
    /// </summary>
    /// <param name="scopedServiceProvider">The scoped service provider used to activate type-based transformers.</param>
    /// <param name="schemaTransformers">Receives the schema transformer instance to use for this request, at the corresponding registration index.</param>
    /// <param name="operationTransformers">Receives the operation transformer instance to use for this request, at the corresponding registration index.</param>
    /// <param name="ownedTransformers">
    /// Receives each freshly activated, per-request instance immediately after it is created - even if a later
    /// activation in this same call throws - so the caller can dispose exactly the instances this method owns,
    /// regardless of where activation stops.
    /// </param>
    internal void InitializeTransformers(
        IServiceProvider scopedServiceProvider,
        IAsyncApiSchemaTransformer[] schemaTransformers,
        IAsyncApiOperationTransformer[] operationTransformers,
        List<object> ownedTransformers)
    {
        for (var i = 0; i < _options.SchemaTransformers.Count; i++)
        {
            var schemaTransformer = _options.SchemaTransformers[i];
            if (schemaTransformer is TypeBasedAsyncApiSchemaTransformer typeBasedTransformer)
            {
                var activated = typeBasedTransformer.InitializeTransformer(scopedServiceProvider);
                schemaTransformers[i] = activated;
                ownedTransformers.Add(activated);
            }
            else
            {
                schemaTransformers[i] = schemaTransformer;
            }
        }

        for (var i = 0; i < _options.OperationTransformers.Count; i++)
        {
            var operationTransformer = _options.OperationTransformers[i];
            if (operationTransformer is TypeBasedAsyncApiOperationTransformer typeBasedTransformer)
            {
                var activated = typeBasedTransformer.InitializeTransformer(scopedServiceProvider);
                operationTransformers[i] = activated;
                ownedTransformers.Add(activated);
            }
            else
            {
                operationTransformers[i] = operationTransformer;
            }
        }
    }

    /// <summary>
    /// Disposes every transformer instance this generation request owns, attempting each one even if an earlier
    /// disposal throws. Returns the resulting failure (a single <see cref="Exception"/>, or an
    /// <see cref="AggregateException"/> when more than one instance failed to dispose) instead of throwing it, so
    /// the caller can decide how to combine it with a generation failure that may already be in flight.
    /// </summary>
    private static async Task<Exception?> FinalizeTransformersAsync(List<object> ownedTransformers)
    {
        List<Exception>? disposalExceptions = null;

        foreach (var transformer in ownedTransformers)
        {
            try
            {
                await transformer.FinalizeTransformerAsync();
            }
            catch (Exception disposalException)
            {
                (disposalExceptions ??= []).Add(disposalException);
            }
        }

        return disposalExceptions switch
        {
            null => null,
            { Count: 1 } => disposalExceptions[0],
            _ => new AggregateException(disposalExceptions)
        };
    }

    /// <summary>
    /// The document's <c>info</c>: a copy of <see cref="AsyncApiOptions.Info"/>, so a document transformer that edits
    /// it changes this document only, not the options every later request starts from.
    /// </summary>
    internal AsyncApiInfo GetAsyncApiInfo()
    {
        var info = new AsyncApiInfo
        {
            Title = $"{hostEnvironment.ApplicationName} | {documentName}",
            Version = AsyncApiGeneratorConstants.DefaultInfoVersion
        };

        if (_options.Info is not { } configured)
        {
            return info;
        }

        info.Title = configured.Title ?? info.Title;
        info.Version = configured.Version ?? info.Version;
        info.Description = configured.Description;
        info.TermsOfService = configured.TermsOfService;
        info.ExternalDocs = configured.ExternalDocs;
        info.Contact = configured.Contact is { } contact
            ? new AsyncApiContact { Name = contact.Name, Url = contact.Url, Email = contact.Email, Extensions = CopyOrNull(contact.Extensions) }
            : null;
        info.License = configured.License is { } license
            ? new AsyncApiLicense { Name = license.Name, Url = license.Url, Extensions = CopyOrNull(license.Extensions) }
            : null;
        if (configured.Tags is { } tags)
        {
            info.Tags = [.. tags];
        }

        if (configured.Extensions is { } extensions)
        {
            info.Extensions = new Dictionary<string, IAsyncApiExtension>(extensions);
        }

        return info;
    }

    private static Dictionary<string, IAsyncApiExtension>? CopyOrNull(IDictionary<string, IAsyncApiExtension>? source) =>
        source is null ? null : new Dictionary<string, IAsyncApiExtension>(source);

    private void ApplySecurityFromOptions(AsyncApiDocument document)
    {
        if (_options.OperationTraits.Count > 0)
        {
            document.Components.OperationTraits ??= new Dictionary<string, AsyncApiOperationTrait>();
            foreach (var (key, trait) in _options.OperationTraits)
            {
                document.Components.OperationTraits[key] = trait;
            }
        }

        if (_options.MessageTraits.Count > 0)
        {
            document.Components.MessageTraits ??= new Dictionary<string, AsyncApiMessageTrait>();
            foreach (var (key, trait) in _options.MessageTraits)
            {
                document.Components.MessageTraits[key] = trait;
            }
        }

        if (_options.SecuritySchemes.Count > 0)
        {
            document.Components.SecuritySchemes ??= new Dictionary<string, AsyncApiSecurityScheme>();
            foreach (var (key, scheme) in _options.SecuritySchemes)
            {
                document.Components.SecuritySchemes[key] = scheme;
            }
        }

        foreach (var (serverKey, schemeKeys) in _options.ServerSecurity)
        {
            if (document.Servers is not null && document.Servers.TryGetValue(serverKey, out var server))
            {
                server.Security ??= new List<AsyncApiSecurityScheme>();
                AuthenticationSchemeDocumentTransformer.AddReferences(server.Security, schemeKeys);
            }
        }
    }

    private void ApplyBindingsFromOptions(AsyncApiDocument document)
    {
        document.Components ??= new AsyncApiComponents();

        // Store bindings in components
        if (_options.OperationBindings.Count > 0)
        {
            document.Components.OperationBindings ??= new Dictionary<string, AsyncApiBindings<IOperationBinding>>();
            foreach (var kvp in _options.OperationBindings)
            {
                if (kvp.Value.Count > 0)
                {
                    var bindings = new AsyncApiBindings<IOperationBinding>();
                    foreach (var binding in kvp.Value)
                    {
                        bindings.Add(binding);
                    }

                    document.Components.OperationBindings[kvp.Key] = bindings;
                }
            }
        }

        if (_options.ChannelBindings.Count > 0)
        {
            document.Components.ChannelBindings ??= new Dictionary<string, AsyncApiBindings<IChannelBinding>>();
            foreach (var kvp in _options.ChannelBindings)
            {
                if (kvp.Value.Count > 0)
                {
                    var bindings = new AsyncApiBindings<IChannelBinding>();
                    foreach (var binding in kvp.Value)
                    {
                        bindings.Add(binding);
                    }

                    // Channels do not exist yet at this point; GetOrCreateChannel attaches these by
                    // BindingsRef, or by channel name when no BindingsRef is given.
                    document.Components.ChannelBindings[AsyncApiNamingHelper.SanitizeKey(kvp.Key)] = bindings;
                }
            }
        }

        foreach (var kvp in _options.MessageBindings.Where(kvp => kvp.Value.Count > 0))
        {
            document.Components.MessageBindings ??= new Dictionary<string, AsyncApiBindings<IMessageBinding>>();
            document.Components.MessageBindings[AsyncApiNamingHelper.SanitizeKey(kvp.Key)] = ToBindings(kvp.Value);
        }

        foreach (var kvp in _options.ServerBindings.Where(kvp => kvp.Value.Count > 0))
        {
            var key = AsyncApiNamingHelper.SanitizeKey(kvp.Key);
            var bindings = ToBindings(kvp.Value);

            document.Components.ServerBindings ??= new Dictionary<string, AsyncApiBindings<IServerBinding>>();
            document.Components.ServerBindings[key] = bindings;

            if (document.Servers.TryGetValue(key, out var server))
            {
                // The server is already this document's own copy (see GetAsyncApiServers). Bindings registered
                // through AddServerBinding win over ones set on the server itself.
                server.Bindings ??= new AsyncApiBindings<IServerBinding>();
                foreach (var registered in bindings)
                {
                    server.Bindings[registered.Key] = registered.Value;
                }
            }
        }
    }

    /// <summary>
    /// A copy of a server configured on the options, with its own collections: generation adds security
    /// requirements and bindings to the document's servers, and concurrent requests adding them to the options'
    /// shared lists both corrupted those lists and failed with "Collection was modified".
    /// </summary>
    /// <remarks>
    /// The collections are copied, not the objects in them: tags, variables, bindings and security requirements are
    /// still the instances registered on the options.
    /// </remarks>
    private static AsyncApiServer CopyServer(AsyncApiServer source)
    {
        var copy = new AsyncApiServer
        {
            Host = source.Host,
            PathName = source.PathName,
            Protocol = source.Protocol,
            ProtocolVersion = source.ProtocolVersion,
            Description = source.Description,
            Title = source.Title,
            Summary = source.Summary,
            ExternalDocs = source.ExternalDocs,
        };

        if (source.Variables is { } variables)
        {
            copy.Variables = new Dictionary<string, AsyncApiServerVariable>(variables);
        }

        if (source.Security is { } security)
        {
            copy.Security = [.. security];
        }

        if (source.Tags is { } tags)
        {
            copy.Tags = [.. tags];
        }

        if (source.Extensions is { } extensions)
        {
            copy.Extensions = new Dictionary<string, IAsyncApiExtension>(extensions);
        }

        if (source.Bindings is { } bindings)
        {
            copy.Bindings = new AsyncApiBindings<IServerBinding>();
            foreach (var binding in bindings)
            {
                copy.Bindings[binding.Key] = binding.Value;
            }
        }

        return copy;
    }

    private static AsyncApiBindings<TBinding> ToBindings<TBinding>(IEnumerable<TBinding> source)
        where TBinding : IBinding
    {
        var bindings = new AsyncApiBindings<TBinding>();
        foreach (var binding in source)
        {
            bindings.Add(binding);
        }

        return bindings;
    }

    internal Dictionary<string, AsyncApiServer> GetAsyncApiServers(HttpRequest? httpRequest = null)
    {
        var servers = new Dictionary<string, AsyncApiServer>();

        // Use configured servers from options if available
        if (_options.Servers.Count > 0)
        {
            foreach (var kvp in _options.Servers)
            {
                servers[AsyncApiNamingHelper.SanitizeKey(kvp.Key)] = CopyServer(kvp.Value);
            }

            return servers;
        }

        // Fall back to HTTP request if provided
        if (httpRequest is not null)
        {
            var scheme = httpRequest.Scheme;
            var serverUrl = UriHelper.BuildAbsolute(scheme, httpRequest.Host, httpRequest.PathBase);
            if (serverUrl.EndsWith('/') && !httpRequest.PathBase.HasValue)
                serverUrl = serverUrl.TrimEnd('/');

            servers["default"] = new AsyncApiServer { Host = serverUrl, Protocol = MapProtocolFromScheme(scheme) };
            return servers;
        }

        // Last resort: development servers
        return GetDevelopmentAsyncApiServers();
    }

    private static string MapProtocolFromScheme(string scheme)
    {
        return scheme.ToLowerInvariant() switch
        {
            "http" => "http",
            "https" => "https",
            "ws" => "ws",
            "wss" => "wss",
            _ => scheme.ToLowerInvariant()
        };
    }

    private Dictionary<string, AsyncApiServer> GetDevelopmentAsyncApiServers()
    {
        if (hostEnvironment.IsDevelopment() &&
            server?.Features.Get<IServerAddressesFeature>()?.Addresses is { Count: > 0 } addresses)
        {
            var result = new Dictionary<string, AsyncApiServer>();
            var index = 0;
            foreach (var address in addresses)
            {
                var sanitizedAddress = address;
                if (address.Contains("://"))
                {
                    sanitizedAddress = address.Split("://")[1];
                }

                result[$"server{index++}"] = new AsyncApiServer { Host = sanitizedAddress };
            }

            return result;
        }

        return new Dictionary<string, AsyncApiServer>();
    }

    private async Task ApplyTransformersAsync(
        AsyncApiDocument document,
        IServiceProvider scopedServiceProvider,
        IAsyncApiSchemaTransformer[] schemaTransformers,
        CancellationToken cancellationToken)
    {
        var documentTransformerContext = new AsyncApiDocumentTransformerContext
        {
            DocumentName = documentName,
            ApplicationServices = scopedServiceProvider,
            Document = document,
            SchemaTransformers = schemaTransformers
        };

        for (var i = 0; i < _options.DocumentTransformers.Count; i++)
        {
            var transformer = _options.DocumentTransformers[i];
            await transformer.TransformAsync(document, documentTransformerContext, cancellationToken);
        }
    }
}
