using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class SitemapWithoutApp : LintRule
{
    public override string Code => "sitemap-without-app";

    public override string Title => "A place in the navigation without its app";

    public override string Explanation =>
        "'app' says in which app the entry stands, and it is how a single entry is told from several with a key each. " +
        "Without it the navigation shows the parts of the entry as if they were entries. A name that is not under 'apps' is " +
        "a warning: the entry is shown, but the app has no title.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "apps": { "CRM": { "title": "Harbour CRM" } },
          "entities": { "Order": { "pluralName": "Orders", "sitemap": { "app": "Sales", "area": "Sales", "group": "orders" },
            "views": { "Open": { "columns": { "Number": {} } } },
            "attributes": { "Number": { "type": "string", "isPrimaryField": true } } } } }
        """,
        Right: """
        { "apps": { "CRM": { "title": "Harbour CRM" } },
          "entities": { "Order": { "pluralName": "Orders", "sitemap": { "app": "CRM", "area": "Sales", "group": "orders" },
            "views": { "Open": { "columns": { "Number": {} } } },
            "attributes": { "Number": { "type": "string", "isPrimaryField": true } } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        var apps = context.Manifest.Root["apps"];
        var names = apps?.Named.Select(app => app.Name).ToArray() ?? [];
        var fix = names.Length switch
        {
            0 => "Add the app under 'apps', and write its key in 'app'.",
            1 => $"Write \"app\": \"{names[0]}\".",
            _ => $"Write one of the keys under 'apps': {string.Join(", ", names)}.",
        };

        foreach (var place in context.PlacesOf(ManifestKeys.SitemapPlace).Where(place => !place.Node.IsOpen))
        {
            var app = place.Node["app"];
            if (app == null && context.Manifest.IsPart)
                continue;
            if (app == null)
                yield return Report(place.Node, place.Path, "'app' is missing. The navigation then shows the entry wrongly.", fix);
            else if (app.Text != null && apps?.IsOpen != true && !names.Contains(app.Text) && !context.Manifest.IsPart)
                yield return Report(app, $"{place.Path}/app", $"there is no app '{app.Text}' under 'apps'. The entry is shown, but without the title and the languages of an app.", fix, LintSeverity.Warning);
        }
    }
}
