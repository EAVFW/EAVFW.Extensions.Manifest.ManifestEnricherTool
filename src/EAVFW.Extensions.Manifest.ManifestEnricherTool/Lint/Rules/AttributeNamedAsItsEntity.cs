using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public sealed class AttributeNamedAsItsEntity : LintRule
{
    public override string Code => "attribute-named-as-its-entity";

    public override string Title => "An attribute with the name of its entity";

    public override string Explanation =>
        "The entity becomes a class in C# and the attribute a property in it, and a property cannot have the name of its class. A lookup " +
        "also becomes a property without 'Id' at the end. The project of the models then does not build. It is a warning " +
        "when no code is made from the manifest.";

    public override LintExample Example { get; } = new(
        Wrong: """
        { "entities": { "Customer": { "pluralName": "Customers", "attributes": {
          "Name": { "type": "string", "isPrimaryField": true },
          "Customer": { "type": { "type": "lookup", "referenceType": "Customer" } }
        } } } }
        """,
        Right: """
        { "entities": { "Customer": { "pluralName": "Customers", "attributes": {
          "Name": { "type": "string", "isPrimaryField": true },
          "Parent Customer": { "type": { "type": "lookup", "referenceType": "Customer" } }
        } } } }
        """);

    public override IEnumerable<LintFinding> Check(LintContext context) =>
        from attribute in context.Attributes
        let name = attribute.SchemaName
        let entity = attribute.Entity.SchemaName
        where name != null && entity != null && (name == entity || attribute.IsLookup && name == entity + "Id")
        select Report(attribute.Position, attribute.Path, $"the attribute becomes a property '{entity}' in the class '{entity}', which C# does not allow.",
            attribute.IsLookup ? $"Write another key, such as 'Parent {attribute.Key}'." : $"Write another key, such as '{attribute.Key} Name'.", context.CodeSeverity);
}
