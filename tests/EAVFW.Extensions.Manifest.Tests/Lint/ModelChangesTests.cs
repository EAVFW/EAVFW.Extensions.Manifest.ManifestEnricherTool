using System.Linq;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EAVFW.Extensions.Manifest.Tests.Lint
{
    [TestClass]
    public class ModelChangesTests
    {
        [TestMethod]
        public void NewAndGoneEntitiesAreListed()
        {
            var changes = Compare(
                """{ "entities": { "Old": { "pluralName": "Olds" }, "Same": { "pluralName": "Sames" } } }""",
                """{ "entities": { "Same": { "pluralName": "Sames" }, "New": { "pluralName": "News" } } }""");

            Assert.AreEqual("New", changes.Added.Single().Key);
            Assert.AreEqual("Old", changes.Removed.Single().Key);
            Assert.IsTrue(changes.HasNewEntity);
        }

        [TestMethod]
        public void AnEntityTheGenerationMakesIsNotGone()
        {
            var changes = Compare(
                """{ "entities": { "Order": {}, "Order Colour": {}, "Order Payer Reference": {}, "Order Customer Reference": {} } }""",
                """
                { "entities": { "Order": { "attributes": {
                    "Colours": { "type": { "type": "choices", "name": "Order Colour", "pluralName": "Order Colours" } },
                    "Payer": { "type": { "type": "polylookup", "referenceTypes": ["Order"] } },
                    "Buyer": { "type": { "type": "polylookup", "split": true, "referenceTypes": ["Customer"] } } } } } }
                """);

            Assert.AreEqual(0, changes.Removed.Count, string.Join(", ", changes.Removed.Select(entity => entity.Key)));
        }

        private static ModelChanges Compare(string before, string after) => new(Read(before), Read(after));

        private static LintManifest Read(string text) => new(ManifestReader.Parse("manifest.json", text).Root);
    }
}
