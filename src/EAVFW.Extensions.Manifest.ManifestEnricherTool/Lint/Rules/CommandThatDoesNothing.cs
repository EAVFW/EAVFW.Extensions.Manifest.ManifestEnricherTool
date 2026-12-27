using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class CommandThatDoesNothing : LintRule
{
    public override string Code => "command-that-does-nothing";

    public override string Title => "A command nobody has written";

    public override string Explanation =>
        "A command does what the manifest says, with 'workflow', or what a component in the app with the same name does. " +
        "With neither it is not shown. The linter cannot see the code of the app: without 'commands' under 'names' in " +
        "eavfw-lint.json this is a warning.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All": { "ribbon": { "approve": { "text": "Approve" } }, "columns": { "Order Number": {} } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "views": { "All": { "ribbon": { "approve": { "text": "Approve", "workflow": "ApproveOrder" } }, "columns": { "Order Number": {} } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """,
        Settings: """
        { "names": { "commands": ["print"] } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context)
    {
        var commands = context.Settings.GetNames("commands");
        return
            from place in context.PlacesOf(ManifestKeys.Command)
            where place.Parent.Shape == ManifestKeys.Ribbon && !place.Node.IsOpen && place.Node["visible"] is not { IsFalse: true }
            where !ManifestKeys.StandardCommands.Contains(place.Name) && commands?.Contains(place.Name) != true && !DoesSomething(place.Node["workflow"])
            select Report(place.Node, place.Path, "this command does nothing.",
                $"Give it \"workflow\" with the name of a workflow, or with actions of the type UpdateRecord or SaveForm. If a component in 'commands' of the extensions is called '{place.Name}', add the name to 'commands' under 'names' in {LintSettings.FileName}.",
                commands == null ? LintSeverity.Warning : LintSeverity.Error);
    }

    private static bool DoesSomething(ManifestNode workflow) =>
        workflow != null && (workflow.IsComputed || workflow.Text is { Length: > 0 } || workflow["actions"] is { } actions &&
            (actions.IsOpen || actions.Members.Count > 0 && actions.Members.All(action => action.Value["type"] is { IsComputed: true } || action.Value["type"]?.Text is "UpdateRecord" or "SaveForm")));
}
