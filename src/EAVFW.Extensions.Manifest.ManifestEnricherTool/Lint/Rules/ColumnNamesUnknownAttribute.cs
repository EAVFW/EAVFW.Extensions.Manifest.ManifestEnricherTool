using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ColumnNamesUnknownAttribute : LintRule
{
    public const string RuleCode = "column-names-unknown-attribute";

    public override string Code => RuleCode;

    public override LintSeverity Severity => LintSeverity.Error;

    public override string Title => "A column or a field that is not an attribute";

    public override string Explanation =>
        "The keys under 'columns' in a view and in a form are attributes of the entity, letter by letter as they are written in " +
        "the manifest. In a view 'Customer/City' reaches through a lookup. With another name nothing is shown. " +
        "It is an error in a view and a warning in a form.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All Orders": { "columns": { "number": {} } } },
          "attributes": { "Number": { "type": "string", "isPrimaryField": true } }
        } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All Orders": { "columns": { "Number": {} } } },
          "attributes": { "Number": { "type": "string", "isPrimaryField": true } }
        } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from place in context.Places
        where (place.Shape == ManifestKeys.ViewColumn || place.Shape == ManifestKeys.Field && !place.Node.Has("entityName")) && place.Entity != null
        let missing = FindMissing(context.Manifest, place.Entity, place.Name)
        where missing.Entity != null
        select Report(place.Node, place.Path,
            $"'{missing.Entity.Key}' has no attribute '{missing.Name}', so nothing is shown.", Advise(missing.Entity, missing.Name),
            place.Shape == ManifestKeys.ViewColumn ? LintSeverity.Error : LintSeverity.Warning);

    /// <returns>The entity that lacks an attribute, and the name it lacks. No entity when all is there.</returns>
    private static (LintEntity Entity, string Name) FindMissing(LintManifest manifest, LintEntity entity, string column)
    {
        if (entity.HasUnknownAttributes || entity.HasAttribute(column))
            return default;

        var steps = column.Split('/', 2);
        if (steps.Length == 1 || !entity.HasAttribute(steps[0]))
            return (entity, steps[0]);

        // A lookup of several kinds has no single entity to look in.
        return entity.FindAttribute(steps[0])?.Target is { } target && manifest.FindEntity(target) is { } next
            ? FindMissing(manifest, next, steps[1])
            : default;
    }

    private static string Advise(LintEntity entity, string name)
    {
        var meant = entity.AllAttributes.FirstOrDefault(attribute => attribute.LogicalName == name.ToLowerInvariant())?.Key
            ?? Similar.Find(entity.AllAttributes.Select(attribute => attribute.Key), name);
        return meant == null
            ? $"Add the attribute '{name}' to '{entity.Key}'" +
                (entity.AllAttributes.Any() ? $", or use one of: {string.Join(", ", entity.AllAttributes.Select(attribute => attribute.Key).Take(20))}." : ".")
            : $"Write '{meant}', the key of the attribute.";
    }
}
