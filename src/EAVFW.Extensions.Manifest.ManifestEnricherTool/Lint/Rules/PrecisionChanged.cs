using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class PrecisionChanged : LintRule
{
    public override string Code => "precision-changed";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override LintSubject Subject => LintSubject.Versions;

    public override string Title => "Another number of digits in a decimal";

    public override string Explanation =>
        "A column that exists keeps its size. The app and the database then disagree, and digits are cut off without a " +
        "word.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Total": { "type": { "type": "decimal", "sql": { "precision": 18, "scale": 6 } } }
            } }
        } }
        """,
        Right: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Total": { "type": { "type": "decimal", "sql": { "precision": 18, "scale": 2 } } }
            } }
        } }
        """,
        Kept: """
        { "version": "1.0.0",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Total": { "type": { "type": "decimal", "sql": { "precision": 18, "scale": 2 } } }
            } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from change in context.Changes?.Attributes ?? []
        where change.Before.TypeName == "decimal" && change.After.TypeName == "decimal"
        let before = Describe(change.Before)
        let after = Describe(change.After)
        where before != after
        select Report(change.After.Type?["sql"]?.Position ?? change.After.Position, $"{change.After.Path}/type/sql",
            $"the change from {before} to {after} is not carried over to a column that exists.",
            "Take the change back, or change the column by hand in each database.");

    /// <summary>Precision and scale, with what the framework takes when nothing is written.</summary>
    private static string Describe(LintAttribute attribute)
    {
        var sql = attribute.Type?["sql"];
        return $"({sql?["precision"]?.Written ?? "18"}, {sql?["scale"]?.Written ?? "4"})";
    }
}
