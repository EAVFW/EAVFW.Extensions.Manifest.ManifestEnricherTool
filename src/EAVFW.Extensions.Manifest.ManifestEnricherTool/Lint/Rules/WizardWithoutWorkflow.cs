using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class WizardWithoutWorkflow : LintRule
{
    public override string Code => "wizard-without-workflow";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "A wizard that saves nothing";

    public override string Explanation =>
        "A wizard collects values, and a workflow does something with them. Without a workflow on any step the values are " +
        "gone when the wizard closes.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "wizards": { "NewOrder": { "title": "New order",
            "triggers": { "START": { "ribbon": "NEW" } },
            "tabs": { "WHAT": { "title": "What",
              "columns": { "ONE": { "sections": { "MAIN": { "fields": { "Order Number": {} } } } } } } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "wizards": { "NewOrder": { "title": "New order",
            "triggers": { "START": { "ribbon": "NEW" } },
            "tabs": { "WHAT": { "title": "What",
              "columns": { "ONE": { "sections": { "MAIN": { "fields": { "Order Number": {} } } } } },
              "actions": { "create": { "text": "Create", "workflow": "CreateOrder" } } } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from place in context.PlacesOf(ManifestKeys.Wizard)
        let steps = place.Node["tabs"]
        where steps is { IsOpen: false, IsComputed: false } && !steps.Members.Any(step => MaySave(step.Value))
        select Report(place.Node, place.Path, "no step starts a workflow, so nothing is saved at the end.",
            "Name a workflow in 'actions' of the last step, or use a form if you only want to save one record.");

    /// <summary>A panel of one's own can save too.</summary>
    private static bool MaySave(ManifestNode step) =>
        step.IsOpen || step.IsComputed || step.Has("control") || step["actions"] is { IsOpen: true } or { IsComputed: true } ||
        step["actions"].Objects().Any(action => action.Value.Has("workflow")) ||
        step["onTransitionOut"]?.Has("workflow") == true || step["onTransitionIn"]?.Has("workflow") == true;
}
