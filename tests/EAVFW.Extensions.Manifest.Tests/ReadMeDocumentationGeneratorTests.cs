using EAVFW.Extensions.Docs.Extractor;
using EAVFW.Extensions.Docs.Generator;
using EAVFW.Extensions.Manifest.SDK;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace EAVFW.Extensions.Manifest.Tests
{
    [TestClass]
    public class ReadMeDocumentationGeneratorTests
    {
        private const string Model = """
            { "entities": {
                "Work Order": { "moduleSource": "manifest.json", "attributes": {
                    "Parent": { "type": { "type": "lookup", "referenceType": "Work Order" } },
                    "Customer": { "type": { "type": "lookup", "referenceType": "Customer" } },
                    "Place": { "type": { "type": "lookup", "referenceType": "Place" } } } },
                "Customer": { "moduleSource": "manifest.sales.json", "attributes": {} },
                "Place": { "attributes": {} } } }
            """;

        [TestMethod]
        public async Task ALookupIsALinkToItsEntity()
        {
            var text = await GenerateAsync(component: null);

            StringAssert.Contains(text, "[Work Order](#Work-Order)");
            StringAssert.Contains(text, "Lookup: [Work Order](#Work-Order)<br/>");
            StringAssert.Contains(text, "Lookup: [Customer](#Customer)<br/>");
            StringAssert.Contains(text, "Lookup: [Place](#Place)<br/>");
        }

        [TestMethod]
        public async Task ALookupToAnEntityThatIsLeftOutIsNoLink()
        {
            var text = await GenerateAsync("manifest.json");

            StringAssert.Contains(text, "Lookup: [Work Order](#Work-Order)<br/>");
            StringAssert.Contains(text, "Lookup: Customer (manifest.sales.json)<br/>");
            StringAssert.Contains(text, "Lookup: Place<br/>");
        }

        [TestMethod]
        public async Task TheRibbonOfAWizardIsWrittenAsInTheManifest()
        {
            var text = await GenerateAsync(component: null, """
                { "Customer": { "wizards": {
                    "New": { "title": "New", "tabs": {}, "triggers": { "Start": { "ribbon": "NEW" } } },
                    "Later": { "title": "Later", "tabs": {} } } } }
                """);

            StringAssert.Contains(text, "| Ribbon | NEW |");
            StringAssert.Contains(text, "#### Later");
        }

        private static async Task<string> GenerateAsync(string component, string wizards = "{}")
        {
            var file = Path.GetTempFileName();
            try
            {
                var generator = new ReadMeDocumentationGenerator();
                generator.AddGeneratedManifest(JsonSerializer.Deserialize<ManifestDefinition>(Model));
                generator.AddPluginSource(new List<PluginDocumentation>());
                generator.AddWizardSource(JsonSerializer.Deserialize<Dictionary<string, EntityDefinition>>(wizards));
                await generator.Write(new FileInfo(file), component);

                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                return await new StreamReader(stream).ReadToEndAsync();
            }
            finally
            {
                File.Delete(file);
            }
        }
    }
}
