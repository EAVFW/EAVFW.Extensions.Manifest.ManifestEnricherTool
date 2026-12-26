using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class BadExpression : LintRule
{
    public override string Code => "bad-expression";

    public override string Title => "An expression that cannot be worked out";

    public override string Explanation =>
        "The browser works out expressions such as @equal(formvalue('stage'), 3). When one has a spelling mistake, a part " +
        "that should be hidden is shown, and a field is neither required nor locked. The names of functions are written " +
        "exactly as in the docs. The linter cannot see functions of your own: list them as 'functions' under 'names' in " +
        "eavfw-lint.json. Without that list a function it does not know is a warning.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "forms": { "Main": { "type": "Main",
             "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDER": {} } } } } } },
             "columns": { "Order Number": { "tab": "GENERAL", "column": "LEFT", "section": "ORDER",
               "visible": "@equal(formvalue('total'), 3"  } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "forms": { "Main": { "type": "Main",
             "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDER": {} } } } } } },
             "columns": { "Order Number": { "tab": "GENERAL", "column": "LEFT", "section": "ORDER",
               "visible": "@equal(formvalue('total'), 3)"  } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """);

    /// <summary>The settings the browser works out. Others are texts for somebody else, such as a workflow.</summary>
    private static readonly string[] Keys =
        ["visible", "required", "readonly", "disabled", "label", "title", "html", "message", "isValid", "visibleOnCard", "visibleOnCreate", "default"];

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from place in context.Places
        from key in Keys
        where place.Shape.Keys.ContainsKey(key)
        let node = place.Node[key]
        where BrowserExpression.IsExpression(node?.Text)
        let finding = Look(context, node, $"{place.Path}/{key}")
        where finding != null
        select finding;

    private LintFinding Look(LintContext context, ManifestNode node, string path)
    {
        var functions = BrowserExpression.ReadFunctions(node.Text);
        if (functions == null)
            return Report(node, path, "the expression cannot be read, so the rule does not work.",
                "Look for a bracket or a quote that is missing. Texts stand in single quotes, and there are no signs such as > or ==: write greater(a, b).");

        var own = context.Settings.GetNames("functions");
        var known = BrowserExpression.BuiltIn.Concat(own ?? []).ToArray();
        var unknown = functions.FirstOrDefault(name => !known.Contains(name));
        if (unknown == null)
            return null;

        var similar = Similar.Find(known, unknown);
        return Report(node, path, $"there is no function '{unknown}', so the rule does not work.",
            (similar == null ? "" : $"Write '{similar}'. ") +
            $"A function of your own is added under 'functions' in the extensions, and to 'functions' under 'names' in {LintSettings.FileName}.",
            own == null && similar == null ? LintSeverity.Warning : LintSeverity.Error);
    }
}
