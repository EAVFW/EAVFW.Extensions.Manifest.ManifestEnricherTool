using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class UnknownSortWord : LintRule
{
    public override string Code => "unknown-sort-word";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "An unknown word in 'sorted'";

    public override string Explanation =>
        "A list is sorted from the start by the column with 'sorted'. Only the two words 'ascending' and 'descending', in " +
        "small letters, are known. With anything else the list is not sorted.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All": { "columns": { "Order Number": { "sorted": "desc" } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All": { "columns": { "Order Number": { "sorted": "descending" } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from place in context.PlacesOf(ManifestKeys.ViewColumn)
        let sorted = place.Node["sorted"]
        where sorted?.Written != null && !ManifestKeys.SortWords.Contains(sorted.Written)
        select Report(sorted, $"{place.Path}/sorted", $"'{sorted.Written}' is not known, so the list is not sorted.",
            sorted.Written.StartsWith("desc", StringComparison.OrdinalIgnoreCase) ? "Write 'descending'." : "Write 'ascending' or 'descending'.");
}
