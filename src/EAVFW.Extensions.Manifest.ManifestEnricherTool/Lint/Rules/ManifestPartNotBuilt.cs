using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ManifestPartNotBuilt : LintRule
{
    public override string Code => "manifest-part-not-built";

    public override LintSubject Subject => LintSubject.Project;

    public override string Title => "A part of the manifest that is not in the build";

    public override string Explanation =>
        "The build looks at manifest.json to see whether the complete manifest must be made again. It does not see that a " +
        "part, such as manifest.sales.json, has changed. The classes and the tables are then made from the old one.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "attributes": { "Total": { "type": "decimal" } } } } }
        """,
        Right: """
        { "entities": { "Order": { "attributes": { "Total": { "type": "integer" } } } } }
        """,
        File: "src/Crm.Models/manifest.sales.json");

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        var complete = Path.Combine(context.Folder, "obj", "manifest.g.json");
        return File.Exists(complete)
            ? from part in ManifestMerger.GetManifestFiles(context.Folder).Skip(1).Order(StringComparer.Ordinal)
              where File.GetLastWriteTimeUtc(part) > File.GetLastWriteTimeUtc(complete)
              select Report(new SourcePosition(part, 0, 0), "",
                  "this file is newer than obj/manifest.g.json, so the classes and the tables do not have your change.",
                  $"Run '{CommandTexts.Current.Generate}', and build again.")
            : [];
    }
}
