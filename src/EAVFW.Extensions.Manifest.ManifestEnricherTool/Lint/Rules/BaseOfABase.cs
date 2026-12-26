using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class BaseOfABase : LintRule
{
    public override string Code => "base-of-a-base";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "Built on an entity that is built on another";

    public override string Explanation =>
        "The user interface shows the attributes of an entity and of the one it is built on. It does not go further, so " +
        "those of a third entity are in the table but on no form.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": {
          "Party": { "pluralName": "Parties", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Company": { "pluralName": "Companies", "TPT": "Party", "attributes": { "Vat": { "type": "string" } } },
          "Supplier": { "pluralName": "Suppliers", "TPT": "Company", "attributes": { "Terms": { "type": "string" } } }
        } }
        """,
        Right: """
        { "entities": {
          "Party": { "pluralName": "Parties", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Company": { "pluralName": "Companies", "TPT": "Party", "attributes": { "Vat": { "type": "string" } } },
          "Supplier": { "pluralName": "Suppliers", "TPT": "Party", "attributes": { "Terms": { "type": "string" } } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from entity in context.Manifest.Entities
        where entity.Base?.Base != null
        select Report(entity.BaseMember.Value, $"{entity.Path}/{entity.BaseMember.Name}",
            $"'{entity.Base.Key}' is itself built on '{entity.Base.Base.Key}'. The user interface shows attributes from one step only.",
            $"Build it on '{entity.Base.Base.Key}' directly.");
}
