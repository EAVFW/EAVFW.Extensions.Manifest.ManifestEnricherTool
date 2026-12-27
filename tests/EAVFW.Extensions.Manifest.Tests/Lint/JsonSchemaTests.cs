using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;
using EAVFW.Extensions.Manifest.SDK;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFW.Extensions.Manifest.Tests.Lint;

[TestClass]
public class JsonSchemaTests
{
    [TestMethod]
    public void TheSchemaHasEveryKeyOfAnAttribute()
    {
        var definitions = JObject.Parse(JsonSchemaWriter.Write())["definitions"]!;

        CollectionAssert.AreEqual(ManifestKeys.Attribute.Keys.Keys.ToArray(),
            ((JObject)definitions["attribute"]!["properties"]!).Properties().Select(property => property.Name).ToArray());
        Assert.IsTrue(definitions["type"]!.SelectTokens("properties.type..enum[*]").Any(word => word.Value<string>() == "polylookup"));
    }

    [TestMethod]
    public void EveryReferenceInTheSchemaIsThere()
    {
        var schema = JObject.Parse(JsonSchemaWriter.Write());

        foreach (var reference in schema.SelectTokens("$..$ref").Select(token => token.Value<string>()))
            Assert.IsNotNull(schema["definitions"]![reference!.Split('/').Last()], reference);
    }

    [TestMethod]
    public void EveryKeyOfTheFrameworkIsKnown()
    {
        foreach (var (type, shape) in new Dictionary<Type, ManifestShape>
        {
            [typeof(EntityDefinition)] = ManifestKeys.Entity,
            [typeof(AttributeObjectDefinition)] = ManifestKeys.Attribute,
            [typeof(TypeDefinition)] = ManifestKeys.AttributeType,
            [typeof(WizardDefinition)] = ManifestKeys.Wizard,
        })
        {
            foreach (var name in type.GetProperties().Select(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name).Where(name => name != null))
                Assert.IsTrue(shape.Keys.ContainsKey(name!), $"{type.Name}: {name}");
        }
    }
}
