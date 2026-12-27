using System.Collections.Generic;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class VersionLowerThanKept : LintRule
{
    public override string Code => "version-lower-than-kept";

    public override LintSubject Subject => LintSubject.Versions;

    public override string Title => "A version that is lower than one that is kept";

    public override string Explanation =>
        "The versions are run in the order of their numbers. With a lower number the new version comes before one that " +
        "databases already have, and a new database gets the changes in the wrong order.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "version": "1.1.0",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true }
            } }
        } }
        """,
        Right: """
        { "version": "1.3.0",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true }
            } }
        } }
        """,
        Kept: """
        { "version": "1.2.0",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true }
            } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        var version = Linter.ReadVersion(context.Manifest);
        if (version != null && context.Newest != null && version.CompareSortOrderTo(Linter.ReadVersion(context.Newest.Manifest)) < 0)
            yield return Report(context.Manifest.Root["version"], "version",
                $"'{version}' is lower than '{context.Newest.Manifest.Version}' in manifests/. The versions are then put in the wrong order.",
                $"Write a version higher than '{context.Newest.Manifest.Version}'.");
    }
}
