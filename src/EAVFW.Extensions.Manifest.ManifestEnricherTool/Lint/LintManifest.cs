using System;
using System.Collections.Generic;
using System.Linq;
using EAVFW.Extensions.Manifest.SDK;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>A manifest with its variables put in place, and the names the framework gives to tables and columns.</summary>
public sealed class LintManifest
{
    private readonly ManifestExpander _expander;

    /// <param name="written">All files in one, before the variables are put in place.</param>
    /// <param name="isPart">The manifest of an extension, which is put into the manifest of an app.</param>
    public LintManifest(ManifestNode written, bool isPart = false)
    {
        Written = written;
        IsPart = isPart;
        _expander = new ManifestExpander(written["variables"]);

        Root = new ManifestNode
        {
            Kind = ManifestNodeKind.Object,
            Position = written.Position,
            IsOpen = written.IsOpen,
            // Variables are looked at where they are used.
            Members = [.. written.Members.Select(member => member.Name == "variables" ? member : member with { Value = _expander.Expand(member.Value) })],
        };

        AddMergeOfEveryAttribute();
        Entities = [.. Root["entities"].Objects().Select(entity => new LintEntity(this, entity))];
    }

    public ManifestNode Written { get; }

    public ManifestNode Root { get; }

    public IReadOnlyList<LintEntity> Entities { get; }

    /// <summary>The rest stands in the manifest of an app, so a name that is not here may still be right.</summary>
    public bool IsPart { get; }

    public string Version => Root["version"]?.Written;

    public LintEntity FindEntity(string key) => Entities.FirstOrDefault(entity => entity.Key == key);

    /// <summary>Whether there is a variable. The name may be a path with dots.</summary>
    public ManifestNode FindVariable(string name) => _expander.Find(name);

    /// <summary>With <c>variables.options.insertMergeLayoutVariable</c> every attribute gets the same settings.</summary>
    private void AddMergeOfEveryAttribute()
    {
        var name = Written["variables"]?["options"]?["insertMergeLayoutVariable"]?.Text;
        if (string.IsNullOrEmpty(name) || _expander.Find(name) is not { } settings)
            return;

        var shared = _expander.Expand(settings);
        foreach (var attribute in Root["entities"].Objects().SelectMany(entity => entity.Value["attributes"].Objects()))
        {
            if (shared.IsObject)
                ManifestExpander.Add(attribute.Value, shared, _ => true);
        }
    }
}

public sealed class LintEntity
{
    private static readonly ISchemaNameManager Names = new DefaultSchemaNameManager();

    private readonly LintManifest _manifest;

    public LintEntity(LintManifest manifest, ManifestMember member)
    {
        _manifest = manifest;
        Key = member.Name;
        Node = member.Value;
        Attributes = [.. Node["attributes"].Objects().Select(attribute => new LintAttribute(this, attribute))];
    }

    public string Key { get; }

    public ManifestNode Node { get; }

    public string Path => $"entities/{Key}";

    /// <summary>Its own attributes, not those of the entity it is built on.</summary>
    public IReadOnlyList<LintAttribute> Attributes { get; }

    /// <summary>Some attributes are worked out later, so nobody can say what is missing.</summary>
    public bool HasUnknownAttributes =>
        WithBases.Any(entity => entity.Node.IsOpen || entity.Node["attributes"] is { IsOpen: true } or { IsComputed: true } ||
            entity.BaseMember != null && entity.Base == null);

    public ManifestMember BaseMember => Node.Members.FirstOrDefault(member => member.Name is "TPT" or "TPC");

    public LintEntity Base => BaseMember?.Value.Text is { } name && name != Key ? _manifest.FindEntity(name) : null;

    /// <summary>This entity and those it is built on. Entities that are built on each other are given once.</summary>
    private IEnumerable<LintEntity> WithBases
    {
        get
        {
            var seen = new HashSet<LintEntity>();
            for (var entity = this; entity != null && seen.Add(entity); entity = entity.Base)
                yield return entity;
        }
    }

    /// <summary>Its own attributes and those of the entities it is built on, its own first.</summary>
    public IEnumerable<LintAttribute> AllAttributes =>
        WithBases.SelectMany(entity => entity.Attributes).DistinctBy(attribute => attribute.Key);

    /// <summary>Also the attributes the framework adds: the id, and a lookup for each kind of an inline polylookup.</summary>
    public bool HasAttribute(string key) =>
        key == "Id" || AllAttributes.Any(attribute => attribute.Key == key || attribute.TypeName == "polylookup" &&
            attribute.Type?["inline"] is { IsTrue: true } && attribute.Targets.Any(target => target.Text == key));

    public LintAttribute FindAttribute(string key) => AllAttributes.FirstOrDefault(attribute => attribute.Key == key);

    /// <summary>The name for more than one, or null when it is missing or worked out later.</summary>
    public string PluralName => Node["pluralName"]?.Text;

    public string TableName => Node.Has("collectionSchemaName")
        ? Node["collectionSchemaName"].Text
        : ToTableName(PluralName);

    public string SchemaName => Node.Has("schemaName") ? Node["schemaName"].Text : NameOf(Node, Key)?.Replace(" ", "");

    public string LogicalName => Node.Has("logicalName") ? Node["logicalName"].Text : SchemaName?.ToLowerInvariant();

    public static string ToTableName(string pluralName) => string.IsNullOrWhiteSpace(pluralName) ? null : Names.ToSchemaName(pluralName);

    public static string ToColumnName(string name) => name == null ? null : Names.ToSchemaName(name);

    /// <summary>The display name, or the key without one. Null when it is worked out later.</summary>
    public static string NameOf(ManifestNode node, string key) => node.Has("displayName") ? node["displayName"].Text : key;
}

public sealed class LintAttribute(LintEntity entity, ManifestMember member)
{
    private static readonly string[] LookupTypes = ["lookup", "polylookup", "customer"];

    public LintEntity Entity { get; } = entity;

    public string Key { get; } = member.Name;

    public ManifestNode Node { get; } = member.Value;

    public SourcePosition Position { get; } = member.Position;

    /// <summary>It is written once for several entities, with <c>[merge()]</c>.</summary>
    public bool IsShared { get; } = member.IsShared;

    public string Path => $"{Entity.Path}/attributes/{Key}";

    /// <summary>The settings of the type, when it is written as an object.</summary>
    public ManifestNode Type => Node["type"] is { IsObject: true } type ? type : null;

    /// <summary>In small letters. Null when it is missing or worked out later.</summary>
    public string TypeName => (Type?["type"] ?? Node["type"])?.Text?.ToLowerInvariant();

    /// <summary>As it is written.</summary>
    public ManifestNode TypeNameNode => Type?["type"] ?? Node["type"];

    public bool IsRequired => Type?["required"] is { IsTrue: true };

    public bool IsLookup => LookupTypes.Contains(TypeName);

    /// <summary>The choices have a table of their own, and some lookups of several kinds are spread over other columns.</summary>
    public bool HasColumn =>
        TypeName != "choices" && Node["metadataOnly"] is not { IsTrue: true } &&
        !(TypeName == "polylookup" && (Type?["split"] is { IsTrue: true } || Type?["inline"] is { IsTrue: true }));

    /// <summary>The name of the column. Null when it is worked out later.</summary>
    public string SchemaName
    {
        get
        {
            if (Node.Has("schemaName"))
                return Node["schemaName"].Text;

            var name = LintEntity.ToColumnName(LintEntity.NameOf(Node, Key));
            return name != null && Type != null && IsLookup && !name.EndsWith("Id") ? name + "Id" : name;
        }
    }

    public string LogicalName => Node.Has("logicalName") ? Node["logicalName"].Text : SchemaName?.ToLowerInvariant();

    /// <summary>The key of the entity a lookup points at.</summary>
    public string Target => TypeName == "lookup" ? Type?["referenceType"]?.Text : null;

    /// <summary>What a lookup says it can point at, as it is written.</summary>
    public IReadOnlyList<ManifestNode> Targets => TypeName switch
    {
        "lookup" when Type?["referenceType"] is { } target => [target],
        "polylookup" => Type?["referenceTypes"]?.Items ?? [],
        _ => [],
    };

    /// <summary>How a setting that stands beside the type gets into it, without losing what is there.</summary>
    public string DescribeMove(string key, string setting) => Type != null
        ? $"Remove '{key}' and write {setting} inside 'type', beside what is there."
        : $"Remove '{key}' and write \"type\": {{ \"type\": \"{TypeNameNode?.Text ?? "string"}\", {setting} }}.";
}
