using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>
/// Puts the variables of a manifest where they are used, as the generation does. What needs more than
/// <c>[variables('name')]</c> is marked as worked out later, so that no rule guesses about it.
/// </summary>
public sealed partial class ManifestExpander(ManifestNode variables)
{
    private const string Merge = "[merge()]";

    /// <summary>What is being put in place now. A variable that uses itself is found here.</summary>
    private readonly HashSet<ManifestNode> _open = new(ReferenceEqualityComparer.Instance);

    [GeneratedRegex(@"^\[variables\('(?<name>[^']*)'\)(?<path>(\.\w+|\['[^']+'\])*)\]$")]
    private static partial Regex Variable();

    [GeneratedRegex(@"\w+|(?<=')[^']+(?=')")]
    private static partial Regex Step();

    /// <summary>The variable with this name, which may be a path with dots.</summary>
    public ManifestNode Find(string name) => FindIn(variables, name.Split('.'));

    private static ManifestNode FindIn(ManifestNode node, IEnumerable<string> path) =>
        path.Aggregate(node, (found, step) => found?[step]);

    public ManifestNode Expand(ManifestNode node) => node.Kind switch
    {
        ManifestNodeKind.Object => ExpandObject(node),
        ManifestNodeKind.List => new ManifestNode
        {
            Kind = ManifestNodeKind.List,
            Position = node.Position,
            Items = [.. node.Items.Select(item => Expand(item))],
        },
        _ => node.Value is string text && text.StartsWith('[') && text.EndsWith(']') ? ExpandText(node, text) : node,
    };

    private ManifestNode ExpandText(ManifestNode node, string text)
    {
        if (text.StartsWith("[["))
            return new ManifestNode { Value = text[1..^1], Position = node.Position };

        var variable = Variable().Match(text);
        var found = variable.Success ? Find(variable.Groups["name"].Value) : null;
        if (found != null)
            found = FindIn(found, Step().Matches(variable.Groups["path"].Value).Select(step => step.Value));

        if (found == null || !_open.Add(found))
            return new ManifestNode { Value = text, Position = node.Position, IsComputed = true };

        var expanded = Expand(found);
        _open.Remove(found);
        return expanded;
    }

    private ManifestNode ExpandObject(ManifestNode node)
    {
        var expanded = new ManifestNode { Kind = ManifestNodeKind.Object, Position = node.Position, IsOpen = node.IsOpen };

        foreach (var member in node.Members)
        {
            if (member.Name != Merge)
            {
                // A name in brackets is worked out later.
                expanded.IsOpen |= member.Name.StartsWith('[') && !member.Name.StartsWith("[[");
                expanded.Members.Add(member with { Value = Expand(member.Value) });
            }
        }

        var index = node.Members.FindIndex(member => member.Name == Merge);
        if (index < 0)
            return expanded;

        var shared = Expand(node.Members[index].Value);
        if (!shared.IsObject)
            expanded.IsOpen = true;
        else
            Add(expanded, shared, name => node.Members.FindIndex(member => member.Name == name) < index);

        return expanded;
    }

    /// <summary>The names in the shared part win over those written before it, and inside objects always.</summary>
    public static void Add(ManifestNode node, ManifestNode shared, Func<string, bool> isWrittenBefore)
    {
        node.IsOpen |= shared.IsOpen;
        foreach (var member in shared.Members)
        {
            var index = node.Members.FindIndex(own => own.Name == member.Name);
            if (index < 0)
                node.Members.Add(member with { IsShared = true });
            else if (node.Members[index].Value.IsObject && member.Value.IsObject)
                Add(node.Members[index].Value, member.Value, _ => true);
            else if (isWrittenBefore(member.Name))
                node.Members[index] = member with { IsShared = true };
        }
    }

    /// <summary>Puts a part of the manifest into it, as the generation merges the files.</summary>
    public static void AddPart(ManifestNode node, ManifestNode part)
    {
        foreach (var member in part.Members)
        {
            var index = node.Members.FindIndex(own => string.Equals(own.Name, member.Name, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
                node.Members.Add(member);
            else if (node.Members[index].Value is { IsObject: true } own && member.Value.IsObject)
                AddPart(own, member.Value);
            else if (node.Members[index].Value is { Kind: ManifestNodeKind.List } list && member.Value.Kind == ManifestNodeKind.List)
                list.Items.AddRange(member.Value.Items.Where(item => !list.Items.Any(other => IsSame(item, other))));
            else if (member.Value.Kind != ManifestNodeKind.Value || member.Value.Value != null)
                node.Members[index] = member with { Name = node.Members[index].Name };
        }
    }

    public static bool IsSame(ManifestNode a, ManifestNode b) =>
        a == b || (a != null && b != null && a.Kind == b.Kind && a.Kind switch
        {
            ManifestNodeKind.Object => a.Members.Count == b.Members.Count &&
                a.Members.All(member => IsSame(member.Value, b[member.Name])),
            ManifestNodeKind.List => a.Items.Count == b.Items.Count && a.Items.Zip(b.Items).All(pair => IsSame(pair.First, pair.Second)),
            _ => a.Written == b.Written && a.Value?.GetType() == b.Value?.GetType(),
        });
}
