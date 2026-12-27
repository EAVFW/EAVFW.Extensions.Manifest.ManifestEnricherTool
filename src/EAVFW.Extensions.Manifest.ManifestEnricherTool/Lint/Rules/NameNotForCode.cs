using System.Globalization;
using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class NameNotForCode : LintRule
{
    public override string Code => "name-not-for-code";

    public override string Title => "A name that cannot be a name in C#";

    public override string Explanation =>
        "Entities, attributes and options become classes, properties and members of an enum in C#. Such a name has letters, digits " +
        "and _, and does not begin with a digit. Spaces are taken out, and '/' becomes 'Or'. With another sign the project of the " +
        "models does not build, or is built with old code, and the message points at a file nobody wrote. It is a warning when " +
        "no code is made from the manifest.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Stage": { "type": { "type": "choice", "name": "Order Stage", "options": { "New": 0, "In-Transit": 1 } } }
        } } } }
        """,
        Right: """
        { "entities": { "Order": { "pluralName": "Orders", "attributes": {
          "Number": { "type": "string", "isPrimaryField": true },
          "Stage": { "type": { "type": "choice", "name": "Order Stage", "options": { "New": 0, "In Transit": { "value": 1, "text": "In-Transit" } } } }
        } } } }
        """);

    /// <summary>Words of the language that somebody could take for a name. Those of an option get a capital letter.</summary>
    private static readonly HashSet<string> Words =
    [
        "abstract", "base", "bool", "case", "char", "checked", "class", "const", "decimal", "default", "delegate", "double", "enum",
        "event", "explicit", "extern", "fixed", "float", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace",
        "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public", "readonly", "ref", "return",
        "sealed", "short", "static", "string", "struct", "switch", "this", "throw", "typeof", "using", "virtual", "void", "volatile", "while",
    ];

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        CheckEntities(context).Concat(CheckAttributes(context)).Concat(CheckOptions(context));

    private IEnumerable<LintFinding> CheckEntities(LintContext context) =>
        from entity in context.Manifest.Entities
        where entity.SchemaName != null && !IsName(LintEntity.ToColumnName(entity.SchemaName))
        select Report(entity.Node, entity.Path, $"'{entity.SchemaName}' cannot be the name of a class in C#, so no code is made from the manifest.",
            "Write a key with letters, digits and spaces that does not begin with a digit.", context.CodeSeverity);

    private IEnumerable<LintFinding> CheckAttributes(LintContext context) =>
        from attribute in context.Attributes
        where attribute.SchemaName != null && !IsName(attribute.SchemaName)
        select Report(attribute.Position, attribute.Path, $"'{attribute.SchemaName}' cannot be the name of a property in C#, so the code made from it does not build.",
            "Write a key with letters, digits and spaces that does not begin with a digit. To show another name, write it in 'locale' of the attribute.", context.CodeSeverity);

    private IEnumerable<LintFinding> CheckOptions(LintContext context) =>
        from attribute in context.Attributes
        where attribute.TypeName is "choice" or "choices"
        from option in attribute.Type?["options"]?.Named ?? []
        let name = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(option.Name.Replace("/", " Or ")).Replace(" ", "")
        where !IsName(name)
        let number = (option.Value["value"] ?? option.Value).Written ?? "1"
        select Report(option.Position, $"{attribute.Path}/type/options/{option.Name}", $"'{name}' cannot be the name of an option in C#, so the code made from it is wrong.",
            $"Write a key with letters, digits and spaces that does not begin with a digit, and the text for people in 'text': \"{Suggest(option.Name)}\": {{ \"value\": {number}, \"text\": \"{option.Name}\" }}.", context.CodeSeverity);

    private static bool IsName(string name) =>
        name.Length > 0 && (char.IsLetter(name[0]) || name[0] == '_') && name.All(letter => char.IsLetterOrDigit(letter) || letter == '_') && !Words.Contains(name);

    private static string Suggest(string option)
    {
        var name = string.Join(" ", new string([.. option.Select(letter => char.IsLetterOrDigit(letter) ? letter : ' ')]).Split(' ', System.StringSplitOptions.RemoveEmptyEntries));
        return name.Length == 0 ? "Other" : char.IsDigit(name[0]) ? $"Option {name}" : name;
    }
}
