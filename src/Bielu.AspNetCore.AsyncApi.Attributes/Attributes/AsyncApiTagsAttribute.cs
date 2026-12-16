namespace Bielu.AspNetCore.AsyncApi.Attributes;

/// <summary>
/// Tags an <c>[AsyncApi]</c> class, or one of its <c>[Channel]</c> methods. The tags are added to
/// every operation the member declares, and <c>AsyncApiOptions.AddIncludedTag</c> and
/// <c>AsyncApiOptions.AddExcludedTag</c> decide by them which members a document uses. On a Wolverine
/// message class, documented with <c>AddWolverine()</c>, they do the same for the message's routes and listeners.
/// </summary>
/// <remarks>
/// Tags on a class apply to all its members. The attribute can be repeated; the tags of every instance count.
/// </remarks>
/// <example>
/// <code>
/// [AsyncApi]
/// [AsyncApiTags("billing")]
/// public class InvoiceEvents
/// {
///     [Channel("invoices/issued")]
///     [AsyncApiTags("internal")]
///     [SendOperation(typeof(InvoiceIssued))]
///     public void Issued() { }
/// }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface | AttributeTargets.Method,
    AllowMultiple = true)]
public sealed class AsyncApiTagsAttribute(params string[] tags) : Attribute
{
    /// <summary>The tag names.</summary>
    public string[] Tags { get; } = tags ?? throw new ArgumentNullException(nameof(tags));
}
