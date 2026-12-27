using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class ActionNeverRuns : LintRule
{
    public override string Code => "action-never-runs";

    public override string Title => "A step of a command that waits for nothing";

    public override string Explanation =>
        "'runAfter' names the steps this one waits for and how they must have gone. When there is no such step, or the " +
        "word is not 'Succeeded' or 'Failed', it waits for ever.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "forms": { "Main": { "type": "Main",
             "ribbon": { "finish": { "text": "Finish", "workflow": { "actions": {
               "fill": { "type": "UpdateRecord", "inputs": { "data": { "ordernumber": "100" } } },
               "save": { "type": "SaveForm", "runAfter": { "fil": ["Succeeded"] } }
             } } } },
             "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDER": {} } } } } } },
             "columns": { "Order Number": { "tab": "GENERAL", "column": "LEFT", "section": "ORDER" } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "forms": { "Main": { "type": "Main",
             "ribbon": { "finish": { "text": "Finish", "workflow": { "actions": {
               "fill": { "type": "UpdateRecord", "inputs": { "data": { "ordernumber": "100" } } },
               "save": { "type": "SaveForm", "runAfter": { "fill": ["Succeeded"] } }
             } } } },
             "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDER": {} } } } } } },
             "columns": { "Order Number": { "tab": "GENERAL", "column": "LEFT", "section": "ORDER" } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """);

    private static readonly string[] Outcomes = ["Succeeded", "Failed"];

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from place in context.PlacesOf(ManifestKeys.Action)
        from before in place.Node["runAfter"]?.Named ?? []
        let reason = !place.Parent.Node.IsOpen && !place.Parent.Node.Has(before.Name)
            ? $"there is no action '{before.Name}'"
            : before.Value.Items.FirstOrDefault(item => item.Text != null && !Outcomes.Contains(item.Text)) is { } word
                ? $"'{word.Text}' is not known in the browser"
                : null
        where reason != null
        select Report(before.Position, $"{place.Path}/runAfter/{before.Name}", $"{reason}, so this action never runs.",
            $"Use the name of an action beside it ({string.Join(", ", place.Parent.Node.Named.Select(action => action.Name).Where(name => name != place.Name))}), with \"Succeeded\" or \"Failed\".");
}
