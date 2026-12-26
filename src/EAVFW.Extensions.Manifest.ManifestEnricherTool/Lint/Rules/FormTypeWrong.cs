using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class FormTypeWrong : LintRule
{
    public override string Code => "form-type-wrong";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "An unknown or missing type of form";

    public override string Explanation =>
        "The type says where a form is used: 'Main' is the page of a record, 'Modal' the dialog for a new record from a " +
        "lookup, and 'QuickCreate' the small form beside a list. With another word, small letters, or no type in a lookup, the " +
        "form is never used.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "forms": { "Main": { "type": "main",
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
             "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDER": {} } } } } } },
             "columns": { "Order Number": { "tab": "GENERAL", "column": "LEFT", "section": "ORDER" } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) => CheckKnown(context).Concat(CheckMissing(context));

    /// <summary>Only a list of related records needs the type at all times: the page of a record opens the first form without it.</summary>
    private IEnumerable<LintFinding> CheckMissing(LintContext context) =>
        from place in context.PlacesOf(ManifestKeys.LookupForm)
        where !context.Manifest.IsPart && !place.Node.IsOpen && !place.Node.IsComputed && !place.Node.Has("type")
        select Report(place.Node, place.Path, "'type' is missing, so the form is not used.",
            "Write \"type\": \"Main\" to list the records on that form, or \"Modal\" to make a new record in a dialog.");

    private IEnumerable<LintFinding> CheckKnown(LintContext context) =>
        from place in context.Places
        where place.Shape == ManifestKeys.Form || place.Shape == ManifestKeys.LookupForm
        let type = place.Node["type"]
        where type?.Text != null && !ManifestKeys.FormTypes.Contains(type.Text)
        select Report(type, $"{place.Path}/type", $"'{type.Text}' is not known, so the form is not used.",
            ManifestKeys.FormTypes.FirstOrDefault(known => known.Equals(type.Text, StringComparison.OrdinalIgnoreCase)) is { } meant
                ? $"Write '{meant}', with a capital letter."
                : "Write 'Main' for a page, 'Modal' for a dialog or 'QuickCreate' for the small form beside a list.");
}
