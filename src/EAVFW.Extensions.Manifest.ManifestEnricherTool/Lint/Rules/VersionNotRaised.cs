using System.Collections.Generic;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class VersionNotRaised : LintRule
{
    public override string Code => "version-not-raised";

    public override LintSubject Subject => LintSubject.Versions;

    public override string Title => "The tables change, but the version does not";

    public override string Explanation =>
        "Each version of the model is kept in the folder manifests, and a database runs each version once. A database " +
        "that already has this version never gets the change. The build says nothing about it.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "version": "1.0.0",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Total": { "type": "decimal" }
            } }
        } }
        """,
        Right: """
        { "version": "1.0.1",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true },
              "Total": { "type": "decimal" }
            } }
        } }
        """,
        Kept: """
        { "version": "1.0.0",
          "entities": {
            "Customer": { "pluralName": "Customers", "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
            "Order": { "pluralName": "Orders", "attributes": {
              "Number": { "type": "string", "isPrimaryField": true }
            } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        if (context.Changes?.ChangesTables == true && context.Manifest.Version == context.Newest.Manifest.Version)
            yield return Report(context.Manifest.Root["version"], "version",
                $"'{context.Manifest.Version}' is already kept in manifests/. Your change would never reach a database that has it.",
                "Put your change aside, run 'dotnet tool run eavfw-manifest manifest new-migration' with the folder of this manifest, and make the change after that.");
    }
}
