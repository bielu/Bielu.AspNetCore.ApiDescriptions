using System.Reflection;
using System.Runtime.CompilerServices;
using Bielu.AspNetCore.AsyncApi.Attributes;
using Bielu.AspNetCore.AsyncApi.CloudEvents;
using Bielu.AspNetCore.AsyncApi.Extensions;
using Bielu.AspNetCore.AsyncApi.Extensions.Protocols.SignalR;
using Bielu.AspNetCore.AsyncApi.Helpers;
using Bielu.AspNetCore.AsyncApi.Services;
using Bielu.AspNetCore.AsyncApi.Services.Schemas;
using Bielu.AspNetCore.AsyncApi.Services.XmlDocs;
using Bielu.AspNetCore.AsyncApi.Transformers;
using ByteBard.AsyncAPI;
using ByteBard.AsyncAPI.Bindings.Kafka;
using ByteBard.AsyncAPI.Models;
using ByteBard.AsyncAPI.Models.Interfaces;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolverine;
using Wolverine.Configuration;
using Wolverine.Runtime;
using Wolverine.Runtime.Handlers;
using Wolverine.Runtime.Routing;
using Wolverine.Util;

namespace Bielu.AspNetCore.AsyncApi.Wolverine;

/// <summary>
/// Adds a channel per external Wolverine endpoint, a message per routed message type and a
/// <c>send</c>/<c>receive</c> operation per route or listener, all read from the running
/// <see cref="IWolverineRuntime"/>.
/// </summary>
internal sealed class WolverineDocumentTransformer(WolverineAsyncApiOptions options) : IAsyncApiDocumentTransformer
{
    private const string SignalRScheme = "signalr";
    private const string KafkaScheme = "kafka";
    private const string WolverineHubTypeName = "Wolverine.SignalR.WolverineHub";

    /// <summary>The <c>datacontenttype</c> Wolverine's <c>CloudEventsMapper</c> writes on every event.</summary>
    private const string CloudEventsDataContentType = "application/json; charset=utf-8";

    /// <summary>The extension attributes Wolverine's <c>CloudEventsMapper</c> writes when the envelope has them.</summary>
    private static readonly Dictionary<string, string> CloudEventsExtensions = new(StringComparer.Ordinal)
    {
        ["tenantid"] = "The Wolverine tenant id of the message, if any.",
        ["topic"] = "The topic or group the message was sent to, if any.",
        ["traceid"] = "The Wolverine correlation id of the message.",
        ["traceparent"] = "The W3C trace context of the activity that sent the message.",
        ["tracestate"] = "The W3C trace state of the activity that sent the message, if any.",
    };

    /// <summary>
    /// Whether <c>InteropWithCloudEvents()</c> was called on the endpoint. Wolverine keeps that only as the
    /// mapping callback it runs when it builds the endpoint's envelope mapper, which a stubbed or not yet started
    /// endpoint never does, so the callback itself is recognized: the compiler names it after the method that
    /// created it. Anything unexpected about the endpoint's shape means "not detected"; list such an endpoint in
    /// <see cref="WolverineAsyncApiOptions.DescribeCloudEvents"/> instead.
    /// </summary>
    internal static bool InteropsWithCloudEvents(Endpoint endpoint)
    {
        for (var type = endpoint.GetType(); type is not null; type = type.BaseType)
        {
            if (type.GetField("_customizeMapping", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(endpoint) is Delegate mapping)
            {
                return mapping.GetInvocationList().Any(callback =>
                    callback.Method.Name.Contains("InteropWithCloudEvents", StringComparison.Ordinal));
            }
        }

        return false;
    }

    public async Task TransformAsync(AsyncApiDocument document, AsyncApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        var services = context.ApplicationServices;
        var runtime = services.GetService<IWolverineRuntime>() ?? throw new InvalidOperationException(
            $"{nameof(WolverineAsyncApiOptionsExtensions.AddWolverine)}() documents Wolverine's routing, but no Wolverine runtime is " +
            "registered. Add Wolverine to the host (UseWolverine/AddWolverine) or remove AddWolverine() from this AsyncAPI document.");
        var schemas = services.GetRequiredKeyedService<AsyncApiJsonSchemaService>(context.DocumentName);
        var xmlDocs = services.GetRequiredKeyedService<XmlDocumentationProvider>(context.DocumentName);

        // The document's IncludedTags and ExcludedTags apply to a message type's [AsyncApiTags] as they apply to
        // an [AsyncApi] member's: a message they leave out gets none of its routes or listeners documented.
        var documentOptions = services.GetRequiredService<IOptionsMonitor<AsyncApiOptions>>().Get(context.DocumentName);
        bool IncludedByTags(Type messageType) => documentOptions.IncludesTags(ReflectionAsyncApiMetadataProvider.TagsOf(messageType));

        var builder = new Builder(document, context, schemas, xmlDocs, options, services);

        var assemblies = options.Assemblies.Count > 0
            ? options.Assemblies
            : runtime.Options.ApplicationAssembly is { } application ? [application] : [];

        // Loaded here rather than through IncludeXmlComments because the default assembly is only
        // known once Wolverine is running; the provider skips files it has already loaded.
        foreach (var assembly in assemblies)
        {
            xmlDocs.Load(AsyncApiOptions.GetXmlDocumentationPath(assembly));
        }

        var routes = assemblies.SelectMany(CandidateTypes)
            .Where(_ => options.IsIncluded(AsyncApiAction.Send))
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .SelectMany(messageType => runtime.RoutingFor(messageType).Routes.OfType<MessageRoute>()
                .Where(route => options.IsIncluded(route.Uri))
                // Wolverine doesn't list a message's routes in a stable order, and a message's second route gets an
                // operation id qualified by its channel, so the routes are sorted to give each one the same id every run.
                .OrderBy(route => route.Uri.ToString(), StringComparer.Ordinal)
                .Select(route => (MessageType: messageType, route.Uri)))
            .ToList();
        var listeners = runtime.Options.Transports.AllEndpoints()
            .Where(e => e is { IsListener: true, MessageType: not null } && options.IsIncluded(e.Uri) &&
                        options.IsIncluded(AsyncApiAction.Receive))
            .OrderBy(e => e.Uri.ToString(), StringComparer.Ordinal)
            .ToList();

        var describesReplies = !document.IsAsyncApiVersion(AsyncApiVersion.AsyncApi2_0);
        var chains = describesReplies ? ChainsByMessageType(runtime) : null;
        var replies = listeners.ToDictionary(
            endpoint => endpoint,
            endpoint => chains is null ? new List<Type>() : ReplyTypes(runtime, HandlingChains(chains, endpoint)));

        // Channel keys are numbered in the order channels are met, so every endpoint the tags could leave out still
        // reserves its key, and so does its reply: each documented channel then has the key it has without tag
        // filters, and a reference to a left-out channel resolves to nothing rather than to another one.
        var documentedRoutes = routes.Where(route => IncludedByTags(route.MessageType)).ToList();
        var documentedListeners = listeners.Where(e => IncludedByTags(e.MessageType!)).ToList();
        var documentedEndpoints = documentedRoutes.Select(route => route.Uri)
            .Concat(documentedListeners.Select(e => e.Uri))
            .ToHashSet();
        builder.ReserveChannelKeys(
            routes,
            listeners.Select(endpoint => (endpoint.Uri, endpoint.MessageType!, (IReadOnlyList<Type>)replies[endpoint])),
            documentedEndpoints);

        foreach (var (messageType, endpointUri) in documentedRoutes)
        {
            await builder.AddOperationAsync(AsyncApiAction.Send, endpointUri, messageType, cancellationToken);
        }

        foreach (var endpoint in documentedListeners)
        {
            var operation = await builder.AddOperationAsync(AsyncApiAction.Receive, endpoint.Uri, endpoint.MessageType!, cancellationToken);
            if (operation is not null)
            {
                await builder.AddReplyAsync(operation.Value.Id, operation.Value.Operation, endpoint.Uri, endpoint.MessageType!,
                    replies[endpoint], cancellationToken);
            }
        }

        if (options.CloudEventsDescribed)
        {
            builder.DescribeCloudEvents(runtime);
        }
    }

    /// <summary>
    /// Every handler chain of the running app, by the message type it handles. <see cref="HandlerGraph.AllChains"/>
    /// is read rather than <c>ChainFor(Type)</c> because a message type can have several chains: Wolverine 6
    /// nests handlers bound to an endpoint ("sticky" handlers) under the message type's chain, and Wolverine 7
    /// gives each handler type a chain of its own, where <c>ChainFor(Type)</c> throws.
    /// </summary>
    private static Dictionary<Type, HandlerChain[]> ChainsByMessageType(IWolverineRuntime runtime) =>
        (runtime as WolverineRuntime)?.Handlers.AllChains()
            .GroupBy(chain => chain.MessageType)
            .ToDictionary(group => group.Key, group => group.ToArray())
        ?? [];

    /// <summary>
    /// The chains that handle what <paramref name="endpoint"/> receives, the way Wolverine picks them: those
    /// bound to the endpoint, otherwise those bound to no endpoint. A listener whose handlers are all bound to
    /// other endpoints has no handler of its own and no reply: Wolverine relays its messages when those
    /// endpoints are all local queues, and otherwise rejects them with <c>NoHandlerForEndpointException</c>.
    /// </summary>
    private static IEnumerable<HandlerChain> HandlingChains(Dictionary<Type, HandlerChain[]> chains, Endpoint endpoint)
    {
        if (!chains.TryGetValue(endpoint.MessageType!, out var candidates))
        {
            return [];
        }

        var bound = candidates.Where(chain => chain.Endpoints.Contains(endpoint)).ToArray();
        return bound.Length > 0 ? bound : candidates.Where(chain => chain.Endpoints.Count == 0);
    }

    /// <summary>
    /// The message types the handlers in <paramref name="chains"/> return that are documented as their
    /// reply. Wolverine's own types (side effects, <c>OutgoingMessages</c>, ...) and open-ended ones such as
    /// <see cref="object"/> are left out, since they do not describe a payload.
    /// </summary>
    /// <remarks>
    /// A handler does not say whether its return value is a reply: Wolverine sends it to the request's
    /// <c>reply-uri</c> when the request names its type in <c>reply-requested</c>, and publishes it through
    /// the routing rules otherwise. A returned type with no route can therefore only ever leave as a reply,
    /// so it is always documented; a routed one is ambiguous and needs
    /// <see cref="WolverineAsyncApiOptions.IncludeReplies"/>.
    /// </remarks>
    private List<Type> ReplyTypes(IWolverineRuntime runtime, IEnumerable<HandlerChain> chains) =>
        chains.SelectMany(ReturnedMessageTypes)
            .Where(t => t is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
                        && t != typeof(object)
                        && t.Assembly != typeof(IWolverineRuntime).Assembly
                        && (options.RepliesIncluded || !runtime.RoutingFor(t).Routes.Any()))
            .Distinct()
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// What the handlers in <paramref name="chain"/> return as messages. Wolverine publishes each element of a
    /// returned array or collection on its own, but leaves collections out of
    /// <see cref="HandlerChain.PublishedTypes"/>, so their element types are added here.
    /// </summary>
    private static IEnumerable<Type> ReturnedMessageTypes(HandlerChain chain) =>
        chain.PublishedTypes().Concat(chain.Handlers
            .SelectMany(handler => handler.Creates)
            .Select(variable => ElementType(variable.VariableType))
            .OfType<Type>());

    private static Type? ElementType(Type type) =>
        type.IsArray
            ? type.GetElementType()
            : type.GetInterfaces().Append(type)
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                ?.GetGenericArguments()[0];

    private static IEnumerable<Type> CandidateTypes(Assembly assembly) =>
        assembly.GetExportedTypes().Where(t =>
            t is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
            && !t.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false));

    private sealed class Builder(
        AsyncApiDocument document,
        AsyncApiDocumentTransformerContext context,
        AsyncApiJsonSchemaService schemas,
        XmlDocumentationProvider xmlDocs,
        WolverineAsyncApiOptions options,
        IServiceProvider services)
    {
        private readonly Dictionary<Uri, string> _channelKeys = [];
        private readonly Dictionary<Uri, string> _reservedChannelKeys = [];
        private readonly Dictionary<(Uri EndpointUri, Type MessageType), string> _reservedReplyKeys = [];
        private readonly Dictionary<(AsyncApiAction Action, Uri EndpointUri, Type MessageType), string> _reservedOperationIds = [];
        private readonly HashSet<string> _reservedOperationIdSet = new(StringComparer.Ordinal);
        private readonly HashSet<string> _reservedKeys = new(StringComparer.Ordinal);
        private readonly HashSet<(AsyncApiAction Action, Uri EndpointUri, Type MessageType)> _operations = [];
        private readonly Dictionary<string, string> _messageTypeNames = [];
        private string? _hubPath;

        /// <summary>
        /// Describes the messages of the endpoints that send CloudEvents as the structured-mode envelope Wolverine
        /// writes. A message also used on another channel is copied first, so that channel keeps the plain message.
        /// The channel keeps listing the message under the same key, so the operations referencing it are unchanged.
        /// A message whose payload cannot be wrapped (one not in JSON Schema) is left as it is, on every channel.
        /// </summary>
        public void DescribeCloudEvents(IWolverineRuntime runtime)
        {
            var cloudEventsChannels = _channelKeys
                .Where(entry => SendsCloudEvents(entry.Key, runtime))
                .Select(entry => entry.Value)
                .ToHashSet(StringComparer.Ordinal);
            if (cloudEventsChannels.Count == 0)
            {
                return;
            }

            // Whether each component could be described, so a message shared by several channels is wrapped once.
            var described = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var channelKey in cloudEventsChannels.Order(StringComparer.Ordinal))
            {
                var channel = document.Channels[channelKey];
                foreach (var messageKey in channel.Messages.Keys.ToList())
                {
                    if (!_messageTypeNames.TryGetValue(messageKey, out var messageTypeName)
                        || !document.Components.Messages.TryGetValue(messageKey, out var message))
                    {
                        continue;
                    }

                    var sharedWithPlainChannel = document.Channels
                        .Where(other => !cloudEventsChannels.Contains(other.Key))
                        .Any(other => other.Value.Messages.Values.Any(entry => IsReferenceTo(entry, messageKey)));
                    var componentKey = sharedWithPlainChannel ? $"{messageKey}.cloudevent" : messageKey;

                    if (!described.TryGetValue(componentKey, out var applied))
                    {
                        var target = sharedWithPlainChannel ? Copy(message) : message;
                        applied = CloudEventsDocumentTransformer.ApplyStructured(document, target, new CloudEventsDocumentTransformer.EventAttributes(
                            Type: messageTypeName,
                            Source: runtime.Options.ServiceName,
                            DataSchema: null,
                            DataContentType: CloudEventsDataContentType,
                            Extensions: CloudEventsExtensions));
                        if (applied && sharedWithPlainChannel)
                        {
                            document.Components.Messages[componentKey] = target;
                        }

                        described[componentKey] = applied;
                    }

                    if (!applied)
                    {
                        continue;
                    }

                    channel.Messages[messageKey] = new AsyncApiMessageReference($"#/components/messages/{componentKey}");
                }
            }
        }

        /// <summary>
        /// Whether the endpoint sends CloudEvents: SignalR always does, a broker endpoint when it was listed in
        /// <see cref="WolverineAsyncApiOptions.DescribeCloudEvents"/> or configured with <c>InteropWithCloudEvents()</c>.
        /// </summary>
        private bool SendsCloudEvents(Uri endpointUri, IWolverineRuntime runtime) =>
            endpointUri.Scheme == SignalRScheme
            || options.CloudEventsEndpoints.Contains(endpointUri)
            || runtime.Options.Transports.AllEndpoints().FirstOrDefault(e => e.Uri == endpointUri) is { } endpoint
            && InteropsWithCloudEvents(endpoint);

        private static bool IsReferenceTo(AsyncApiMessage entry, string messageKey) =>
            entry is AsyncApiMessageReference { Reference.Reference: { } reference }
            && reference == $"#/components/messages/{messageKey}";

        private static AsyncApiMessage Copy(AsyncApiMessage message) => new()
        {
            Name = message.Name,
            Title = message.Title,
            Summary = message.Summary,
            Description = message.Description,
            ContentType = message.ContentType,
            Payload = message.Payload,
            Headers = message.Headers,
            CorrelationId = message.CorrelationId,
            Tags = message.Tags,
            ExternalDocs = message.ExternalDocs,
            Bindings = message.Bindings,
            Traits = message.Traits,
            Examples = message.Examples?.Select(example => new AsyncApiMessageExample
            {
                Name = example.Name,
                Summary = example.Summary,
                Headers = example.Headers is null ? null : new Dictionary<string, AsyncApiAny>(example.Headers),
                Payload = example.Payload?.GetNode() is { } node ? new AsyncApiAny(node.DeepClone()) : null,
            }).ToList(),
        };

        /// <summary>
        /// Adds the operation and returns it with its id, or <see langword="null"/> when the same route was
        /// already documented.
        /// </summary>
        public async Task<(string Id, AsyncApiOperation Operation)?> AddOperationAsync(
            AsyncApiAction action, Uri endpointUri, Type messageType, CancellationToken cancellationToken)
        {
            if (!_operations.Add((action, endpointUri, messageType)))
            {
                return null;
            }

            var channelKey = GetOrCreateChannel(endpointUri);
            var channel = document.Channels[channelKey];

            var messageKey = await GetOrCreateMessageAsync(messageType, endpointUri.Scheme != SignalRScheme, cancellationToken);
            channel.Messages.TryAdd(messageKey, new AsyncApiMessageReference($"#/components/messages/{messageKey}"));

            // The reserved id, unless something took it since it was reserved: a schema transformer can add operations
            // through its context's document while the payload above is generated. Then the id is picked afresh, past
            // the ids reserved for the operations still to come, so they keep theirs.
            var operationId = _reservedOperationIds.TryGetValue((action, endpointUri, messageType), out var reservedId)
                              && !document.Operations.ContainsKey(reservedId)
                ? reservedId
                : OperationId(action, messageKey, channelKey, id => document.Operations.ContainsKey(id) || _reservedOperationIdSet.Contains(id));

            var docs = xmlDocs.GetDocumentation(messageType);
            var operation = new AsyncApiOperation
            {
                Action = action,
                Title = operationId,
                Summary = docs?.Summary,
                Channel = new AsyncApiChannelReference($"#/channels/{channelKey}"),
                Messages = [new AsyncApiMessageReference($"#/channels/{channelKey}/messages/{messageKey}")],
                Bindings = OperationBindings(endpointUri, action),
            };
            ApplyOperationMetadata(operation, messageType);
            AddTags(operation, messageType);
            document.Operations[operationId] = operation;
            return (operationId, operation);
        }

        /// <summary>
        /// Sets the <c>reply</c> of <paramref name="operation"/> to <paramref name="replyTypes"/>, on a channel
        /// of its own. That channel has no address: Wolverine replies to whichever endpoint the request names
        /// in its <c>reply-uri</c> header, which is what the reply address points at.
        /// </summary>
        public async Task AddReplyAsync(
            string operationId, AsyncApiOperation operation, Uri endpointUri, Type messageType, IReadOnlyList<Type> replyTypes, CancellationToken cancellationToken)
        {
            if (replyTypes.Count == 0)
            {
                return;
            }

            var channelKey = _reservedReplyKeys.TryGetValue((endpointUri, messageType), out var reservedKey)
                ? reservedKey
                : UniqueKey(ReplyChannelKey(operationId), IsChannelKeyTaken);
            var channel = new AsyncApiChannel
            {
                Description = $"Replies to '{operationId}'. Wolverine sends them to the endpoint named in the request's '{EnvelopeConstants.ReplyUriKey}' header.",
            };
            document.Channels[channelKey] = channel;

            var reply = new AsyncApiOperationReply
            {
                Address = new AsyncApiOperationReplyAddress
                {
                    Location = $"$message.header#/{EnvelopeConstants.ReplyUriKey}",
                    Description = $"The Wolverine endpoint the reply is sent to. A reply is sent when the request's '{EnvelopeConstants.ReplyRequestedKey}' header names the reply's message type.",
                },
                Channel = new AsyncApiChannelReference($"#/channels/{channelKey}"),
                Messages = [],
            };

            foreach (var replyType in replyTypes)
            {
                var messageKey = await GetOrCreateMessageAsync(replyType, supportsHeaderCorrelation: true, cancellationToken);
                channel.Messages.TryAdd(messageKey, new AsyncApiMessageReference($"#/components/messages/{messageKey}"));
                reply.Messages.Add(new AsyncApiMessageReference($"#/channels/{channelKey}/messages/{messageKey}"));
            }

            operation.Reply = reply;
        }

        /// <summary>
        /// Reserves the channel keys of every route and listener, and of each listener's reply, in the order the
        /// channels are added when nothing is filtered out: routes first, then each listener followed by its reply.
        /// Operation ids are worked out along the way and reserved too, as the reply key is made from its operation's
        /// id. Channels and operations that end up documented then keep the keys they have in the unfiltered document,
        /// whatever the tags leave out, so an id the tags free is never taken by another Wolverine operation. Operations
        /// of the attribute pipeline are only seen as they are in the document: one the tags left out before this
        /// transformer ran doesn't hold its id here.
        /// </summary>
        public void ReserveChannelKeys(
            IEnumerable<(Type MessageType, Uri EndpointUri)> routes,
            IEnumerable<(Uri EndpointUri, Type MessageType, IReadOnlyList<Type> ReplyTypes)> listeners,
            IReadOnlySet<Uri> documentedEndpoints)
        {
            var operationIds = new HashSet<string>(document.Operations.Keys, StringComparer.Ordinal);
            var operations = new HashSet<(AsyncApiAction, Uri, Type)>();

            foreach (var (messageType, endpointUri) in routes)
            {
                Reserve(AsyncApiAction.Send, endpointUri, messageType, []);
            }

            foreach (var (endpointUri, messageType, replyTypes) in listeners)
            {
                Reserve(AsyncApiAction.Receive, endpointUri, messageType, replyTypes);
            }

            void Reserve(AsyncApiAction action, Uri endpointUri, Type messageType, IReadOnlyList<Type> replyTypes)
            {
                if (!operations.Add((action, endpointUri, messageType)))
                {
                    return;
                }

                ReserveChannelKey(endpointUri, documentedEndpoints.Contains(endpointUri));
                if (!_reservedChannelKeys.TryGetValue(endpointUri, out var channelKey))
                {
                    return;
                }

                var messageKey = AsyncApiNamingHelper.SanitizeKey(messageType.ToMessageTypeName());
                var operationId = OperationId(action, messageKey, channelKey, operationIds.Contains);
                operationIds.Add(operationId);
                _reservedOperationIds[(action, endpointUri, messageType)] = operationId;
                _reservedOperationIdSet.Add(operationId);
                if (replyTypes.Count == 0)
                {
                    return;
                }

                var replyKey = UniqueKey(ReplyChannelKey(operationId), IsChannelKeyTaken);
                _reservedReplyKeys[(endpointUri, messageType)] = replyKey;
                _reservedKeys.Add(replyKey);
            }
        }

        /// <summary>
        /// The id of an operation: the first route of a message gets the short id; any further route is qualified by
        /// its channel, and numbered if that still clashes (two operation ids can sanitize to the same key).
        /// </summary>
        private static string OperationId(AsyncApiAction action, string messageKey, string channelKey, Func<string, bool> isTaken)
        {
            var verb = action == AsyncApiAction.Send ? "send" : "receive";
            var operationId = AsyncApiNamingHelper.SanitizeKey($"{verb}.{messageKey}");
            return isTaken(operationId)
                ? UniqueKey(AsyncApiNamingHelper.SanitizeKey($"{verb}.{messageKey}.{channelKey}"), isTaken)
                : operationId;
        }

        private static string ReplyChannelKey(string operationId) => AsyncApiNamingHelper.SanitizeKey($"{operationId}.reply");

        /// <summary>
        /// Gives <paramref name="endpointUri"/> its channel key without adding the channel, so endpoints that end up
        /// documented keep the keys they would have if every reserved endpoint were documented. An endpoint the
        /// document leaves out (<paramref name="documented"/> false) reserves nothing when its address can't be
        /// found, such as a SignalR route with no Wolverine hub mapped: it never becomes a channel, so it must not
        /// fail the document. A documented one still throws, as it would when its channel is added.
        /// </summary>
        private void ReserveChannelKey(Uri endpointUri, bool documented)
        {
            if (_channelKeys.ContainsKey(endpointUri) || _reservedChannelKeys.ContainsKey(endpointUri))
            {
                return;
            }

            var address = documented ? ResolveAddress(endpointUri) : TryResolveAddress(endpointUri);
            if (address is null)
            {
                return;
            }

            var channelKey = UniqueKey(AsyncApiNamingHelper.SanitizeKey(address), IsChannelKeyTaken);
            _reservedChannelKeys[endpointUri] = channelKey;
            _reservedKeys.Add(channelKey);
        }

        private bool IsChannelKeyTaken(string key) => document.Channels.ContainsKey(key) || _reservedKeys.Contains(key);

        /// <summary>
        /// Returns the key of the channel for <paramref name="endpointUri"/>, adding the channel on first use.
        /// Each endpoint gets its own channel, numbered when its address sanitizes to a key already in use
        /// (say a Kafka topic and a RabbitMQ queue both named "orders"), so neither loses its bindings. An endpoint
        /// whose key was reserved (<see cref="ReserveChannelKey"/>) gets that key.
        /// </summary>
        private string GetOrCreateChannel(Uri endpointUri)
        {
            if (_channelKeys.TryGetValue(endpointUri, out var existingKey))
            {
                return existingKey;
            }

            var address = ResolveAddress(endpointUri);
            var channelKey = _reservedChannelKeys.TryGetValue(endpointUri, out var reservedKey)
                ? reservedKey
                : UniqueKey(AsyncApiNamingHelper.SanitizeKey(address), IsChannelKeyTaken);
            _channelKeys[endpointUri] = channelKey;

            var channel = new AsyncApiChannel
            {
                Address = address,
                Description = endpointUri.Scheme == SignalRScheme
                    ? $"Wolverine's SignalR transport. Clients receive each message on the '{options.SignalRClientMethod}' method as a CloudEvents JSON document whose 'type' is the message name and whose 'data' is the payload."
                    : $"Wolverine endpoint {endpointUri}.",
                Bindings = ChannelBindings(endpointUri, address),
            };

            var serverKey = AsyncApiNamingHelper.SanitizeKey(options.ServerNameFor(endpointUri.Scheme));
            if (document.Servers?.ContainsKey(serverKey) == true)
            {
                channel.Servers.Add(new AsyncApiServerReference($"#/servers/{serverKey}"));
            }

            document.Channels[channelKey] = channel;
            return channelKey;
        }

        private static string UniqueKey(string key, Func<string, bool> isTaken)
        {
            var candidate = key;
            for (var suffix = 2; isTaken(candidate); suffix++)
            {
                candidate = $"{key}.{suffix}";
            }

            return candidate;
        }

        private async Task<string> GetOrCreateMessageAsync(Type messageType, bool supportsHeaderCorrelation, CancellationToken cancellationToken)
        {
            var name = messageType.ToMessageTypeName();
            var key = AsyncApiNamingHelper.SanitizeKey(name);
            _messageTypeNames[key] = name;

            document.Components ??= new AsyncApiComponents();
            document.Components.Messages ??= new Dictionary<string, AsyncApiMessage>();
            if (document.Components.Messages.TryGetValue(key, out var existing))
            {
                // The attribute pipeline (or an earlier route of this same message) may have created this
                // component already; still apply Wolverine's own metadata so it isn't silently dropped.
                ApplyMessageMetadata(existing, messageType, supportsHeaderCorrelation);
                return key;
            }

            // Registered the way the attribute pipeline registers payloads: keyed by the schema reference id
            // (honoring AsyncApiOptions.CreateSchemaReferenceId), inlined when that opts the type out.
            var (schemaKey, schema) = await schemas.GetOrCreateComponentSchemaAsync(
                document, messageType, services, context.SchemaTransformers, cancellationToken);

            // A [Message] on the class supplies the descriptive fields. The component key (and so the
            // channel and operation ids derived from it) stays Wolverine's wire name: Name only changes the
            // displayed `name`, and MessageId, which AsyncAPI documents have no field for here, is ignored.
            var attribute = messageType.GetCustomAttributes<MessageAttribute>(inherit: false)
                .FirstOrDefault(a => a.PayloadType is null || a.PayloadType == messageType);
            var docs = xmlDocs.GetDocumentation(messageType);
            var message = new AsyncApiMessage
            {
                Name = attribute?.Name ?? name,
                Title = attribute?.Title ?? messageType.Name,
                Summary = attribute?.Summary ?? docs?.Summary,
                Description = attribute?.Description ?? docs?.Remarks,
                Payload = schemaKey is not null
                    ? new AsyncApiJsonSchemaReference($"#/components/schemas/{schemaKey}")
                    : new AsyncApiMultiFormatSchema { Schema = schema as AsyncApiJsonSchema },
            };
            document.Components.Messages[key] = message;

            if (attribute is not null)
            {
                AttributeMetadataMapper.ApplyMessageAttribute(document, message, attribute);

                if (attribute.HeadersType is { } headersType)
                {
                    var (headersKey, headersSchema) = await schemas.GetOrCreateComponentSchemaAsync(
                        document, headersType, services, context.SchemaTransformers, cancellationToken);
                    message.Headers = headersKey is not null
                        ? new AsyncApiJsonSchemaReference($"#/components/schemas/{headersKey}")
                        : new AsyncApiMultiFormatSchema { Schema = headersSchema as AsyncApiJsonSchema };
                }
            }

            ApplyMessageMetadata(message, messageType, supportsHeaderCorrelation);
            return key;
        }

        /// <summary>
        /// Applies Wolverine's own message metadata to <paramref name="message"/>. Called once per route of
        /// <paramref name="messageType"/>, so every addition here must be idempotent: it must not duplicate a
        /// reference already present, and it must not erase something an earlier call (or the attribute
        /// pipeline) already set.
        /// </summary>
        private void ApplyMessageMetadata(AsyncApiMessage message, Type messageType, bool supportsHeaderCorrelation)
        {
            // Only ever added, never cleared: a message with routes through both a broker and SignalR still
            // gets the header location, from whichever call here is for the broker route.
            if (options.CorrelationIdIncluded && supportsHeaderCorrelation && message.CorrelationId is null)
            {
                message.CorrelationId = new AsyncApiCorrelationId
                {
                    Location = $"$message.header#/{EnvelopeConstants.CorrelationIdKey}",
                    Description = "The correlation id Wolverine stamps on every envelope it sends through a broker.",
                };
            }

            if (!options.Metadata.TryGetValue(messageType, out var metadata))
            {
                return;
            }

            // Options win over the class attribute, so this replaces whatever [Message] set.
            if (!string.IsNullOrWhiteSpace(metadata.ExternalDocsUrl))
            {
                message.ExternalDocs = new AsyncApiExternalDocumentation
                {
                    Url = new Uri(metadata.ExternalDocsUrl, UriKind.Absolute),
                    Description = metadata.ExternalDocsDescription,
                };
            }

            foreach (var traitKey in metadata.MessageTraits)
            {
                var reference = $"#/components/messageTraits/{AsyncApiNamingHelper.SanitizeKey(traitKey)}";
                message.Traits ??= new List<AsyncApiMessageTrait>();
                var alreadyReferenced = message.Traits
                    .OfType<AsyncApiMessageTraitReference>()
                    .Any(existing => string.Equals(existing.Reference?.Reference, reference, StringComparison.Ordinal));
                if (!alreadyReferenced)
                {
                    message.Traits.Add(new AsyncApiMessageTraitReference(reference));
                }
            }
        }

        /// <summary>
        /// Adds the <c>[AsyncApiTags]</c> of <paramref name="messageType"/> to <paramref name="operation"/>, as the
        /// attribute pipeline adds a member's tags to its operations, and lists them under <c>components.tags</c>.
        /// </summary>
        private void AddTags(AsyncApiOperation operation, Type messageType)
        {
            var tags = ReflectionAsyncApiMetadataProvider.TagsOf(messageType);
            if (tags.Count == 0)
            {
                return;
            }

            operation.Tags ??= new List<AsyncApiTag>();
            AttributeMetadataMapper.AddTags(document, operation.Tags, [.. tags]);
        }

        private void ApplyOperationMetadata(AsyncApiOperation operation, Type messageType)
        {
            if (!options.Metadata.TryGetValue(messageType, out var metadata))
            {
                return;
            }

            foreach (var traitKey in metadata.OperationTraits)
            {
                operation.Traits ??= new List<AsyncApiOperationTrait>();
                operation.Traits.Add(new AsyncApiOperationTraitReference(
                    $"#/components/operationTraits/{AsyncApiNamingHelper.SanitizeKey(traitKey)}"));
            }

            if (metadata.SecuritySchemes.Count > 0)
            {
                operation.Security ??= new List<AsyncApiSecurityScheme>();
                AuthenticationSchemeDocumentTransformer.AddReferences(
                    operation.Security,
                    metadata.SecuritySchemes.Select(AsyncApiNamingHelper.SanitizeKey).ToList());
            }
        }

        private string ResolveAddress(Uri endpointUri) =>
            TryResolveAddress(endpointUri) ?? throw new InvalidOperationException(
                $"Could not work out the channel address for {endpointUri}: found {WolverineHubPaths().Count} mapped Wolverine hubs. " +
                $"Call {nameof(WolverineAsyncApiOptions.MapChannel)}(new Uri(\"{endpointUri}\"), \"/your/hub\") to set it.");

        /// <summary>
        /// The channel address of <paramref name="endpointUri"/>, or <see langword="null"/> for a SignalR endpoint
        /// whose address has to be found from the mapped hubs and isn't (no Wolverine hub is mapped, or several are).
        /// </summary>
        private string? TryResolveAddress(Uri endpointUri)
        {
            if (options.ChannelAddresses.TryGetValue(endpointUri, out var mapped))
            {
                return mapped;
            }

            if (endpointUri.Scheme == SignalRScheme)
            {
                return _hubPath ??= WolverineHubPaths() is [var path] ? path : null;
            }

            var lastSegment = endpointUri.Segments.LastOrDefault(s => s != "/")?.Trim('/');
            return string.IsNullOrEmpty(lastSegment) ? endpointUri.Host : lastSegment;
        }

        private List<string> WolverineHubPaths() =>
            services.GetService<EndpointDataSource>()?.Endpoints
                .OfType<RouteEndpoint>()
                .Where(e => e.Metadata.GetMetadata<HubMetadata>() is { } hub && IsWolverineHub(hub.HubType))
                .Select(e => e.RoutePattern.RawText)
                .OfType<string>()
                .Where(p => !p.EndsWith("/negotiate", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? [];

        private static bool IsWolverineHub(Type? type)
        {
            for (; type is not null; type = type.BaseType)
            {
                if (type.FullName == WolverineHubTypeName)
                {
                    return true;
                }
            }

            return false;
        }

        private static AsyncApiBindings<IChannelBinding>? ChannelBindings(Uri endpointUri, string address) => endpointUri.Scheme switch
        {
            SignalRScheme => new AsyncApiBindings<IChannelBinding> { new SignalRChannelBinding { Hub = address } },
            KafkaScheme => new AsyncApiBindings<IChannelBinding> { new KafkaChannelBinding { Topic = address } },
            _ => null,
        };

        private AsyncApiBindings<IOperationBinding>? OperationBindings(Uri endpointUri, AsyncApiAction action) => endpointUri.Scheme switch
        {
            SignalRScheme => new AsyncApiBindings<IOperationBinding>
            {
                new SignalROperationBinding
                {
                    Target = options.SignalRClientMethod,
                    Direction = action == AsyncApiAction.Send
                        ? SignalRProtocol.Directions.ServerToClient
                        : SignalRProtocol.Directions.ClientToServer,
                    CallType = SignalRProtocol.CallTypes.Send,
                },
            },
            _ => null,
        };
    }
}
