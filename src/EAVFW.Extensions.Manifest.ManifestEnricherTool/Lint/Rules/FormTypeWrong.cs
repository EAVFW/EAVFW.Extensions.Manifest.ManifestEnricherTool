using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class FormTypeWrong : LintRule
{
    public override string Code => "form-type-wrong";

    public override string Title => "An unknown type of form";

    public override string Explanation =>
        "The type says where a form is used: 'Main' is the page of a record, 'Modal' the dialog for a new record from a " +
        "lookup, and 'QuickCreate' the small form beside a list. Another word, or small letters, and the form is never " +
        "used.";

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

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from place in context.Places
        where place.Shape == ManifestKeys.Form || place.Shape == ManifestKeys.LookupForm
        let type = place.Node["type"]
        where type?.Text != null && !ManifestKeys.FormTypes.Contains(type.Text)
        select Report(type, $"{place.Path}/type", $"'{type.Text}' is not known, so the form is not used.",
            ManifestKeys.FormTypes.FirstOrDefault(known => known.Equals(type.Text, StringComparison.OrdinalIgnoreCase)) is { } meant
                ? $"Write '{meant}', with a capital letter."
                : "Write 'Main' for a page, 'Modal' for a dialog or 'QuickCreate' for the small form beside a list.");
}
