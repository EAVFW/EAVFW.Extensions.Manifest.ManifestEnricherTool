using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class EntityWithoutPluralName : LintRule
{
    public const string RuleCode = "entity-without-plural-name";

    public override string Code => RuleCode;

    public override string Title => "An entity without 'pluralName'";

    public override string Explanation =>
        "The name of the table and the address in the API come from 'pluralName', unless 'collectionSchemaName' is written. Without " +
        "both the table has no name, so making the tables stops.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "attributes": {
          "Number": { "type": "string", "isPrimaryField": true }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true }
        } } } }
        """);

    /// <summary>The manifest of an extension may add to an entity of the app, which has the name there.</summary>
    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from entity in context.Manifest.Entities
        where !context.Manifest.IsPart && entity.Node is { IsObject: true, IsOpen: false }
        where new[] { "pluralName", "collectionSchemaName" }.All(key => entity.Node[key] is null or { IsComputed: false } && string.IsNullOrWhiteSpace(entity.Node[key]?.Written))
        select Report(entity.Node, entity.Path, "the entity has no 'pluralName', so its table gets no name and cannot be made.",
            $"Write \"pluralName\": \"...\", the name for more than one '{entity.Key}'.");
}
