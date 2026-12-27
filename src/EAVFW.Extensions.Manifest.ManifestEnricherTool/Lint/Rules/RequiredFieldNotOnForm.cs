using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class RequiredFieldNotOnForm : LintRule
{
    public override string Code => "required-field-not-on-form";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "A required attribute a new record cannot get";

    public override string Explanation =>
        "On the page of a new record only the first tab is open. When a required attribute is not on it, people cannot " +
        "fill it in, and the record cannot be saved unless code on the server sets the value. Attributes that come from " +
        "[merge()] are left alone, as such values are most often set by the server.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders",
          "forms": { "Main": { "type": "Main",
             "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDER": {} } } } } } },
             "columns": { "Order Number": { "tab": "GENERAL", "column": "LEFT", "section": "ORDER" } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" },
          "Due": { "type": { "type": "date", "required": true } }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders",
          "forms": { "Main": { "type": "Main",
             "layout": { "tabs": { "GENERAL": { "columns": { "LEFT": { "sections": { "ORDER": {} } } } } } },
             "columns": {
               "Order Number": { "tab": "GENERAL", "column": "LEFT", "section": "ORDER" },
               "Due": { "tab": "GENERAL", "column": "LEFT", "section": "ORDER" } } } },
          "attributes": {
          "Order Number": { "type": "string", "isPrimaryField": true },
          "Total": { "type": "decimal" },
          "Due": { "type": { "type": "date", "required": true } }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from form in context.PlacesOf(ManifestKeys.Form)
        where form.Node["type"]?.Text == "Main" && !HasWizardForNew(form.Entity)
        let layout = FormLayout.Read(form.Node)
        let fields = form.Node["columns"]
        where !layout.IsUnknown && layout.FirstTab != null && fields is { IsOpen: false, IsComputed: false }
        from attribute in form.Entity.AllAttributes
        where attribute.IsRequired && !attribute.IsShared && !IsFilledIn(attribute)
        let field = fields[attribute.Key]
        where field == null || !field.IsOpen && field["tab"]?.Text is { } tab && !tab.Equals(layout.FirstTab, StringComparison.OrdinalIgnoreCase)
        select Report(attribute.Position, attribute.Path,
            $"the attribute is required, but the form '{form.Name}' does not have it on the first tab. A new record can then not be saved.",
            $"Put the field on the tab '{layout.FirstTab}', or let a plugin set the value.");

    /// <summary>The server sets these on every entity that has them.</summary>
    private static readonly string[] SetByServer = ["createdon", "createdbyid", "modifiedon", "modifiedbyid", "ownerid"];

    private static bool IsFilledIn(LintAttribute attribute) =>
        SetByServer.Contains(attribute.LogicalName) || attribute.Node.Has("default") || attribute.Node.Has("readonly") || attribute.TypeName is null or "boolean" ||
        attribute.Node["isRowVersion"] is { IsTrue: true } || attribute.Node["isPrimaryKey"] is { IsTrue: true };

    private static bool HasWizardForNew(LintEntity entity) =>
        entity.Node["wizards"].Objects().Any(wizard => wizard.Value["triggers"].Objects().Any(trigger => trigger.Value["ribbon"]?.Text == "NEW"));
}
