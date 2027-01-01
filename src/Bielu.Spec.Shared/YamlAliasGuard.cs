using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace Bielu.Spec.Shared;

/// <summary>
/// Refuses YAML whose aliases would exhaust the stack or the memory of whatever turns the document into a tree: an
/// alias to a node that contains it, aliases to aliases that expand a few hundred bytes into gigabytes, and nesting too
/// deep to walk, which aliases can build out of nodes that are each shallow.
/// </summary>
/// <remarks>
/// It reads the parser's events and builds no nodes, so that nothing has followed the aliases yet. Call it before
/// handing YAML to a reader that does not check for this itself.
/// </remarks>
public static class YamlAliasGuard
{
    /// <summary>
    /// How much aliases may add to a document, over all of its aliases together. A node counts as one, and a scalar as
    /// one more for every <see cref="CharactersPerUnit"/> characters. What a document spells out is not limited.
    /// </summary>
    private const long MaxAliasExpansion = 100_000;

    private const int CharactersPerUnit = 100;

    /// <summary>
    /// How deep sequences and mappings may nest with every alias followed. YamlDotNet refuses a document that spells
    /// out more than this, but does not count what an alias adds.
    /// </summary>
    private const int MaxDepth = 100;

    /// <summary>Throws when the aliases in <paramref name="content"/> are not safe to follow.</summary>
    /// <param name="content">The YAML, or JSON, text to check.</param>
    /// <exception cref="YamlException">
    /// An alias refers to a node that contains it or to an anchor that is not defined before it, the aliases expand to
    /// too much, or the document nests too deep. Any other error in the YAML is left for the reader of the document to report.
    /// </exception>
    public static void ThrowIfUnsafe(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        var parser = new Parser(new StringReader(content));
        var anchors = new Dictionary<AnchorName, Node>();
        var open = new Stack<Node>();
        long expansion = 0;

        while (TryMoveNext(parser))
        {
            switch (parser.Current)
            {
                case DocumentStart:
                    anchors.Clear();
                    break;
                case Scalar scalar:
                    var size = 1 + (scalar.Value.Length / CharactersPerUnit);
                    Define(scalar.Anchor, new Node { Size = size });
                    AddToParent(size, 0);
                    break;
                case SequenceStart or MappingStart:
                    var collection = new Node { Size = 1, Height = 1, IsOpen = true };
                    Define(((NodeEvent)parser.Current).Anchor, collection);
                    open.Push(collection);
                    ThrowIfTooDeep(0, parser.Current);
                    break;
                case SequenceEnd or MappingEnd:
                    var closed = open.Pop();
                    closed.IsOpen = false;
                    AddToParent(closed.Size, closed.Height);
                    break;
                case AnchorAlias alias:
                    // YamlDotNet also takes an alias before its anchor, which YAML does not allow. Such an alias
                    // can close a cycle as well, so it is refused rather than followed.
                    if (!anchors.TryGetValue(alias.Value, out var target))
                    {
                        throw new YamlException(alias.Start, alias.End, $"The alias '{alias.Value}' refers to an anchor that is not defined before it.");
                    }

                    if (target.IsOpen)
                    {
                        throw new YamlException(alias.Start, alias.End, $"The alias '{alias.Value}' refers to a node that contains it.");
                    }

                    // Checked at every alias, so no size can grow far enough to overflow.
                    expansion += target.Size;
                    if (expansion > MaxAliasExpansion)
                    {
                        throw new YamlException(alias.Start, alias.End, "The document's aliases expand to too much content.");
                    }

                    ThrowIfTooDeep(target.Height, alias);
                    AddToParent(target.Size, target.Height);
                    break;
            }
        }

        void Define(AnchorName anchor, Node node)
        {
            if (!anchor.IsEmpty)
            {
                anchors[anchor] = node;
            }
        }

        void ThrowIfTooDeep(int height, ParsingEvent at)
        {
            if (open.Count + height > MaxDepth)
            {
                throw new YamlException(at.Start, at.End, "The document nests too deep.");
            }
        }

        void AddToParent(long size, int height)
        {
            if (open.TryPeek(out var parent))
            {
                parent.Size += size;
                parent.Height = Math.Max(parent.Height, height + 1);
            }
        }
    }

    private static bool TryMoveNext(Parser parser)
    {
        try
        {
            return parser.MoveNext();
        }
        catch (Exception ex) when (ex is YamlException or InvalidOperationException)
        {
            // Not valid YAML from here on, which the parser reports as either. Whoever reads the document runs into
            // the same error and reports it.
            return false;
        }
    }

    private sealed class Node
    {
        /// <summary>The size of the node with every alias in it followed.</summary>
        public long Size { get; set; }

        /// <summary>How many levels of sequences and mappings the node is, with every alias in it followed.</summary>
        public int Height { get; set; }

        public bool IsOpen { get; set; }
    }
}
