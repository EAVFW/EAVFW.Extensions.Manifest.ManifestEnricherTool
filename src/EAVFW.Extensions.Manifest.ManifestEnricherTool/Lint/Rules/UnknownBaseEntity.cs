using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class UnknownBaseEntity : LintRule
{
    public override string Code => "unknown-base-entity";

    public override string Title => "Built on an entity that does not exist";

    public override string Explanation =>
        "'TPT' and 'TPC' name the entity this one is built on, and it gets the attributes of that one. When there is no " +
        "such entity, making the complete manifest stops.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": {
          "Party": { "pluralName": "Parties", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Company": { "pluralName": "Companies", "TPT": "Partty", "attributes": { "Vat": { "type": "string" } } }
        } }
        """,
        Right: """
        { "entities": {
          "Party": { "pluralName": "Parties", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Company": { "pluralName": "Companies", "TPT": "Party", "attributes": { "Vat": { "type": "string" } } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from entity in context.Manifest.Entities
        let member = entity.BaseMember
        where !context.Manifest.IsPart && member?.Value.Text != null && context.Manifest.FindEntity(member.Value.Text) == null
        let similar = Similar.Find(context.Manifest.Entities.Select(other => other.Key), member.Value.Text)
        select Report(member.Value, $"{entity.Path}/{member.Name}", $"there is no entity '{member.Value.Text}' to build on, so the complete manifest cannot be made.",
            similar == null ? "Write the key of an entity in this manifest." : $"Write '{similar}'.");
}
