using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed partial class FilterWithManifestKey : LintRule
{
    public override string Code => "filter-with-manifest-key";

    public override string Title => "A filter with the key of an attribute";

    public override string Explanation =>
        "A filter is OData and is sent to the server as it is written. The server knows the logical names, which are in " +
        "small letters without spaces, and a lookup ends in 'id'. With another name the list shows an error.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All": { "filter": "Order Number eq '100'", "columns": { "Order Number": {} } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All": { "filter": "ordernumber eq '100'", "columns": { "Order Number": {} } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """);

    [GeneratedRegex(@"\{\{.*?\}\}|'(?:[^']|'')*'")]
    private static partial Regex Values();

    [GeneratedRegex(@"^\s*(?:not\s+)?(?<name>[^\d\s'-][^']*?)\s+(?:eq|ne|gt|ge|lt|le|in)(?:\s|$)")]
    private static partial Regex Comparison();

    [GeneratedRegex(@"\s+(?:and|or)\s+|[()]")]
    private static partial Regex Parts();

    [GeneratedRegex(@"^\w+(?: \w+)*(?:/\w+(?: \w+)*)?$")]
    private static partial Regex Name();

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from filter in GetFilters(context)
        where filter.Entity != null && !filter.Entity.HasUnknownAttributes && filter.Node?.Text != null
        from name in ReadNames(filter.Node.Text)
        where !IsKnown(context, filter.Entity, name)
        select Report(filter.Node, $"{filter.Path}/filter",
            $"'{name}' is not a logical name of '{filter.Entity.Key}'. A filter is OData and uses logical names.", Advise(filter.Entity, name));

    internal static IEnumerable<(string Path, ManifestNode Node, LintEntity Entity)> GetFilters(LintContext context)
    {
        foreach (var place in context.Places)
        {
            if (place.Shape == ManifestKeys.View || place.Shape == ManifestKeys.LookupForm)
                yield return (place.Path, place.Node["filter"], place.Entity);
            else if (place.Shape == ManifestKeys.Field && place.Entity?.FindAttribute(place.Name)?.Target is { } target)
                yield return (place.Path, place.Node["filter"], context.Manifest.FindEntity(target));
            else if (place.Shape == ManifestKeys.AttributeType && place.Node["referenceType"]?.Text is { } reference)
                yield return (place.Path, place.Node["filter"], context.Manifest.FindEntity(reference));
        }
    }

    /// <summary>What is compared in a filter. Calls of functions are left alone.</summary>
    private static IEnumerable<string> ReadNames(string filter) =>
        from part in Parts().Split(Values().Replace(filter, "''"))
        let comparison = Comparison().Match(part)
        where comparison.Success && Name().IsMatch(comparison.Groups["name"].Value)
        select comparison.Groups["name"].Value;

    private static bool IsKnown(LintContext context, LintEntity entity, string name)
    {
        var steps = name.Split('/', 2);
        if (steps.Length == 1)
            return name.Equals("id", StringComparison.OrdinalIgnoreCase) ||
                entity.AllAttributes.Any(attribute => attribute.LogicalName == null || attribute.LogicalName.Equals(name, StringComparison.OrdinalIgnoreCase));

        // Through a lookup it goes by the name without id. Lookups of several kinds are left alone.
        var lookup = entity.AllAttributes.FirstOrDefault(attribute => attribute.LogicalName != null && attribute.IsLookup && LinkName(attribute).Equals(steps[0], StringComparison.OrdinalIgnoreCase));
        var target = lookup?.Target == null ? null : context.Manifest.FindEntity(lookup.Target);
        return target == null ? lookup != null : target.HasUnknownAttributes || IsKnown(context, target, steps[1]);
    }

    private static string LinkName(LintAttribute attribute) =>
        attribute.LogicalName.EndsWith("id") ? attribute.LogicalName[..^2] : attribute.LogicalName;

    private static string Advise(LintEntity entity, string name)
    {
        if (name.Contains('/'))
            return "Write the logical name of the lookup without 'id', and then the logical name in the other entity: 'customer/city'.";

        var plain = Similar.Simplify(name);
        var meant = entity.AllAttributes.FirstOrDefault(attribute =>
            plain == Similar.Simplify(attribute.Key) || plain == Similar.Simplify(attribute.SchemaName ?? "") || plain + "id" == attribute.LogicalName)?.LogicalName
            ?? Similar.Find(entity.AllAttributes.Select(attribute => attribute.LogicalName), name);
        return meant == null
            ? $"The logical names are: {string.Join(", ", entity.AllAttributes.Select(attribute => attribute.LogicalName).Take(20))}."
            : $"Write '{meant}'.";
    }
}
