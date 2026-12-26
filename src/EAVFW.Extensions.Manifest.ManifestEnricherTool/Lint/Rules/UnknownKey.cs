using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class UnknownKey : LintRule
{
    public override string Code => "unknown-key";

    public override LintSeverity Severity => LintSeverity.Warning;

    public override string Title => "A key that nobody reads";

    public override string Explanation =>
        "The generation, the framework and the user interface leave out keys they do not know, without a word. So a key " +
        "with a spelling mistake, or one in the wrong object, does nothing.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Name": { "type": "string", "isPrimryField": true }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Name": { "type": "string", "isPrimaryField": true }
        } } } }
        """);

    /// <summary>Keys other rules say more about.</summary>
    private static readonly string[] ToldElsewhere = ["required", "maxlength"];

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from place in context.Places
        where place.Shape.Each == null
        from member in place.Node.Named
        where !place.Shape.Keys.ContainsKey(member.Name) && !IsKnownElsewhere(context, place, member.Name)
        select Report(member.Position, $"{place.Path}/{member.Name}".TrimStart('/'),
            $"the key '{member.Name}' is not known here, so it does nothing.", Advise(place, member));

    private static bool IsKnownElsewhere(LintContext context, ManifestPlace place, string key) =>
        key.StartsWith('$') || key.StartsWith("//") || key.StartsWith("x-") || context.Settings.ExtraKeys.Contains(key) ||
        (place.Shape == ManifestKeys.Attribute || place.Shape == ManifestKeys.AttributeType) && ToldElsewhere.Contains(key.ToLowerInvariant());

    /// <summary>Names from other tools, and what they are called here.</summary>
    private static readonly Dictionary<string, string> Instead = new()
    {
        ["fields"] = "columns",
        ["properties"] = "attributes",
        ["values"] = "options",
        ["choices"] = "options",
        ["enum"] = "options",
        ["target"] = "referenceType",
        ["reference"] = "referenceType",
        ["entity"] = "referenceType",
        ["label"] = "displayName",
    };

    private static string Advise(ManifestPlace place, ManifestMember member)
    {
        var shape = place.Shape;
        var key = member.Name;
        const string Extra = $"If an extension or your own code reads it, add it to 'extraKeys' in {LintSettings.FileName}.";
        if (shape == ManifestKeys.Attribute && ManifestKeys.AttributeType.Keys.ContainsKey(key))
            return $"Move it into 'type', which is then an object: \"type\": {{ \"type\": \"...\", \"{key}\": ... }}.";
        if (shape == ManifestKeys.AttributeType && ManifestKeys.Attribute.Keys.ContainsKey(key))
            return $"Move '{key}' out of 'type', to stand beside it.";

        // An entity or an attribute one level too far out must be moved. To remove it would lose it.
        if (shape == ManifestKeys.Manifest && member.Value.IsObject && (member.Value.Has("attributes") || member.Value.Has("pluralName")))
            return "It looks like an entity. Move it into 'entities'.";
        if (shape == ManifestKeys.Entity && member.Value.IsObject && (member.Value.Has("type") || member.Value.Has("isPrimaryField")))
            return "It looks like an attribute. Move it into 'attributes'.";

        var similar = Instead.GetValueOrDefault(key.ToLowerInvariant()) is { } known && shape.Keys.ContainsKey(known) && !place.Node.Has(known)
            ? known
            : Similar.Find(shape.Keys.Keys, key);
        return similar == null ? $"Remove it. {Extra}" : $"Write '{similar}'. {Extra}";
    }
}
