using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class RelatedListOnUnknownForm : LintRule
{
    public override string Code => "related-list-on-unknown-form";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "A list of related records that has no place";

    public override string Explanation =>
        "A lookup can put a list on the form of the entity it points at: the orders on the page of a customer. It names a " +
        "form, a tab, a column and a section there. When one of them is not found, the list is not shown.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": {
          "Customer": { "pluralName": "Customers",
            "forms": { "Main": { "type": "Main",
              "layout": { "tabs": { "GENERAL": { "columns": { "ONE": { "sections": { "ABOUT": {}, "ORDERS": {} } } } } } },
              "columns": { "Name": { "tab": "GENERAL", "column": "ONE", "section": "ABOUT" } } } },
            "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Customer": { "type": { "type": "lookup", "referenceType": "Customer",
              "forms": { "Main": { "type": "Main", "tab": "GENERAL", "column": "ONE", "section": "SALES" } } } }
          } }
        } }
        """,
        Right: """
        { "entities": {
          "Customer": { "pluralName": "Customers",
            "forms": { "Main": { "type": "Main",
              "layout": { "tabs": { "GENERAL": { "columns": { "ONE": { "sections": { "ABOUT": {}, "ORDERS": {} } } } } } },
              "columns": { "Name": { "tab": "GENERAL", "column": "ONE", "section": "ABOUT" } } } },
            "attributes": { "Name": { "type": "string", "isPrimaryField": true } } },
          "Order": { "pluralName": "Orders", "attributes": {
            "Number": { "type": "string", "isPrimaryField": true },
            "Customer": { "type": { "type": "lookup", "referenceType": "Customer",
              "forms": { "Main": { "type": "Main", "tab": "GENERAL", "column": "ONE", "section": "ORDERS" } } } }
          } }
        } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from list in context.PlacesOf(ManifestKeys.LookupForm)
        where list.Node["type"]?.Text == "Main" && !list.Node.IsOpen
        from target in GetTargets(context, list)
        let finding = Look(context, list, target)
        where finding != null
        select finding;

    private static IEnumerable<LintEntity> GetTargets(LintContext context, ManifestPlace list)
    {
        var type = list.Find(ManifestKeys.AttributeType).Node;
        var names = type["referenceTypes"]?.Items.Select(item => item.Text) ?? [type["referenceType"]?.Text];
        return names.Select(name => context.Manifest.FindEntity(name ?? "")).Where(entity => entity != null);
    }

    private LintFinding Look(LintContext context, ManifestPlace list, LintEntity target)
    {
        // The list is also on the forms of entities that are built on the target.
        var entities = context.Manifest.Entities.Where(entity => entity == target || entity.Base == target).ToArray();
        var forms = entities.SelectMany(entity => entity.Node["forms"].Objects()).ToArray();

        // An entity without a form gets one that is made for it.
        if (forms.Length == 0 || entities.Any(entity => entity.Node["forms"] is { IsOpen: true } or { IsComputed: true }))
            return null;

        // The key counts, and so does 'name' when it is the key of the form. What the form is called itself does not.
        var named = forms.Where(form => form.Name == list.Name || form.Name == list.Node["name"]?.Text).ToArray();
        if (named.Length == 0)
            return Report(list.Node, list.Path, $"'{target.Key}' has no form '{list.Name}', so the list of '{list.Entity.PluralName}' is not shown.",
                $"Write the key of a form instead of '{list.Name}'. The forms are: {string.Join(", ", forms.Select(form => form.Name).Distinct())}.");

        var layouts = named.Select(form => FormLayout.Read(form.Value)).ToArray();
        return layouts.Any(layout => layout.IsUnknown || layout.Has(list.Node))
            ? null
            : Report(list.Node, list.Path,
                $"the form '{named[0].Name}' of '{target.Key}' has no place {FormLayout.Describe(list.Node)}, so the list of '{list.Entity.PluralName}' is not shown.",
                $"Use one of the places, or add yours to the layout of that form. The places are: {layouts[0]}.");
    }
}
