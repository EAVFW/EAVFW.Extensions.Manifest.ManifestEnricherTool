using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed record AttributeChange(LintAttribute Before, LintAttribute After);

/// <summary>What is different in the tables between a kept version and the manifest.</summary>
public sealed class ModelChanges
{
    public ModelChanges(LintManifest before, LintManifest after)
    {
        Entities = [.. from entity in after.Entities
            let earlier = before.FindEntity(entity.Key)
            where earlier != null
            select new EntityChange(earlier, entity)];
        Added = [.. after.Entities.Where(entity => before.FindEntity(entity.Key) == null)];

        var made = after.Entities.SelectMany(GetMadeEntities).ToHashSet();
        Removed = [.. before.Entities.Where(entity => after.FindEntity(entity.Key) == null && !made.Contains(entity.Key))];
    }

    /// <summary>The entities that are in both versions.</summary>
    public IReadOnlyList<EntityChange> Entities { get; }

    /// <summary>The entities that are new. Their tables are too.</summary>
    public IReadOnlyList<LintEntity> Added { get; }

    /// <summary>The entities that are gone. Their tables stay in the database.</summary>
    public IReadOnlyList<LintEntity> Removed { get; }

    public bool HasNewEntity => Added.Count > 0;

    /// <summary>Whether a database would have to change.</summary>
    public bool ChangesTables => HasNewEntity || Entities.Any(entity => entity.ChangesTable);

    /// <summary>Attributes that are in both versions, and have a name for their column in both.</summary>
    public IEnumerable<AttributeChange> Attributes => Entities.SelectMany(entity => entity.Same);

    /// <summary>The entities that the generation makes for choices and lookups of several kinds. A kept version has them; the manifest one writes does not.</summary>
    private static IEnumerable<string> GetMadeEntities(LintEntity entity) => entity.Attributes.SelectMany(attribute =>
    {
        var name = attribute.Type?["name"]?.Text;
        return attribute.TypeName switch
        {
            "choices" => [name],
            "polylookup" when attribute.Type?["split"] is { IsTrue: true } => attribute.Targets.Select(target => $"{entity.Key} {target.Text} Reference"),
            "polylookup" when attribute.Type?["inline"] is not { IsTrue: true } => [$"{name ?? $"{entity.Key} {attribute.Key}"} Reference"],
            _ => Array.Empty<string>(),
        };
    });
}

public sealed class EntityChange
{
    public EntityChange(LintEntity before, LintEntity after)
    {
        Before = before;
        After = after;
        Same = [.. from attribute in after.Attributes
            let earlier = before.Attributes.FirstOrDefault(other => other.Key == attribute.Key)
            where earlier != null
            select new AttributeChange(earlier, attribute)];

        var added = after.Attributes.Where(attribute => before.Attributes.All(other => other.Key != attribute.Key) && attribute.HasColumn).ToList();
        var removed = after.HasUnknownAttributes
            ? []
            : before.Attributes.Where(attribute => after.FindAttribute(attribute.Key) == null && !IsMadeByTool(attribute)).ToList();

        // An attribute that is gone and a new one of the same type is most often one that got another name.
        foreach (var attribute in added.ToArray())
        {
            var earlier = removed.Where(other => HasSameType(other, attribute)).ToArray();
            var match = earlier.FirstOrDefault(other => LooksLike(other.Key, attribute.Key)) ??
                (earlier.Length == 1 && added.Count == 1 && removed.Count == 1 ? earlier[0] : null);
            if (match == null)
                continue;

            Renamed.Add(new AttributeChange(match, attribute));
            added.Remove(attribute);
            removed.Remove(match);
        }

        Added = added;
        Removed = removed;
    }

    public LintEntity Before { get; }

    public LintEntity After { get; }

    public IReadOnlyList<AttributeChange> Same { get; }

    public List<AttributeChange> Renamed { get; } = [];

    /// <summary>New ones that are not an old one with another name.</summary>
    public IReadOnlyList<LintAttribute> Added { get; }

    /// <summary>Those that are gone and have not got another name.</summary>
    public IReadOnlyList<LintAttribute> Removed { get; }

    public bool ChangesTable =>
        Added.Count > 0 || Removed.Count > 0 || Renamed.Count > 0 ||
        !ManifestExpander.IsSame(Before.Node["keys"], After.Node["keys"]) ||
        Same.Any(change => !HasSameType(change.Before, change.After) || Setting(change.Before, "maxLength") != Setting(change.After, "maxLength"));

    private static string Setting(LintAttribute attribute, string name) => attribute.Type?[name]?.Written;

    private static bool HasSameType(LintAttribute a, LintAttribute b) =>
        (a.TypeName ?? "string") == (b.TypeName ?? "string") && a.Target == b.Target;

    private static bool LooksLike(string a, string b)
    {
        var words = b.ToLowerInvariant().Split(' ');
        return a.ToLowerInvariant().Split(' ').Any(word => word.Length > 2 && words.Contains(word)) || Similar.Find([a], b) != null;
    }

    /// <summary>The key, and the lookups a lookup of several kinds is spread over. They are in no manifest one writes.</summary>
    private static bool IsMadeByTool(LintAttribute attribute) =>
        attribute.Node["isPrimaryKey"] is { IsTrue: true } || !attribute.HasColumn ||
        attribute.Entity.Attributes.Any(other => other.TypeName == "polylookup" &&
            other.Type?["referenceTypes"]?.Items.Any(item => item.Text == attribute.Key) == true);
}
