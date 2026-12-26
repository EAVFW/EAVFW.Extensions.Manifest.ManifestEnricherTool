using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class SitemapUnknownView : LintRule
{
    public override string Code => "sitemap-unknown-view";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "A place in the navigation with an unknown view";

    public override string Explanation =>
        "'viewName' is the key of the view that opens. When the entity has no such view the first one opens instead, so " +
        "people see other records than the name in the navigation promises.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "apps": { "CRM": { "title": "Harbour CRM" } },
          "entities": { "Order": { "pluralName": "Orders", "sitemap": { "app": "CRM", "area": "Sales", "group": "orders", "viewName": "Opened" },
            "views": { "Open": { "columns": { "Number": {} } } },
            "attributes": { "Number": { "type": "string", "isPrimaryField": true } } } } }
        """,
        Right: """
        { "apps": { "CRM": { "title": "Harbour CRM" } },
          "entities": { "Order": { "pluralName": "Orders", "sitemap": { "app": "CRM", "area": "Sales", "group": "orders", "viewName": "Open" },
            "views": { "Open": { "columns": { "Number": {} } } },
            "attributes": { "Number": { "type": "string", "isPrimaryField": true } } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from place in context.PlacesOf(ManifestKeys.SitemapPlace)
        let name = place.Node["viewName"]
        where name?.Text != null && place.Entity != null
        let views = place.Entity.Node["views"]
        where views is not { IsOpen: true } and not { IsComputed: true } && views?.Has(name.Text) != true
        select Report(name, $"{place.Path}/viewName", $"'{place.Entity.Key}' has no view '{name.Text}', so the first view opens instead.",
            views == null ? $"Add the view under 'views', or remove 'viewName'." : $"The views are: {string.Join(", ", views.Named.Select(view => view.Name))}.");
}
