using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public enum ManifestNodeKind
{
    Value,
    Object,
    List,
}

/// <param name="IsShared">It came through a <c>[merge()]</c>, so it is written for several places.</param>
public sealed record ManifestMember(string Name, ManifestNode Value, SourcePosition Position, bool IsShared = false);

/// <summary>
/// A part of a manifest that knows where it is written.
/// </summary>
public sealed class ManifestNode
{
    public ManifestNodeKind Kind { get; init; }

    /// <summary>Of a value: a text, a number, a yes or no, or null.</summary>
    public object Value { get; init; }

    public List<ManifestMember> Members { get; init; } = [];

    public List<ManifestNode> Items { get; init; } = [];

    /// <summary>Of an object with a name it is the place of the name.</summary>
    public SourcePosition Position { get; init; }

    /// <summary>A value in square brackets that only the generation can work out.</summary>
    public bool IsComputed { get; init; }

    /// <summary>An object that gets members only the generation can work out.</summary>
    public bool IsOpen { get; set; }

    public bool IsObject => Kind == ManifestNodeKind.Object;

    /// <summary>The text, or null when it is something else or is worked out later.</summary>
    public string Text => IsComputed ? null : Value as string;

    /// <summary>The value as one would write it, or null for objects, lists and what is worked out later.</summary>
    public string Written => IsComputed || Kind != ManifestNodeKind.Value
        ? null
        : Value is bool flag ? (flag ? "true" : "false") : Convert.ToString(Value, CultureInfo.InvariantCulture);

    public bool IsTrue => Value is true;

    public bool IsFalse => Value is false;

    /// <summary>The name counts letter by letter, as it does in the framework.</summary>
    public ManifestNode this[string name] => Members.FirstOrDefault(member => member.Name == name)?.Value;

    public bool Has(string name) => Members.Any(member => member.Name == name);

    /// <summary>The members, except those whose name is worked out later.</summary>
    public IEnumerable<ManifestMember> Named => Members.Where(member => !member.Name.StartsWith('['));
}

public static class ManifestNodeExtensions
{
    /// <summary>The objects in an object, by name. Nothing for null.</summary>
    public static IEnumerable<ManifestMember> Objects(this ManifestNode node) =>
        node == null ? [] : node.Named.Where(member => member.Value.IsObject);
}
