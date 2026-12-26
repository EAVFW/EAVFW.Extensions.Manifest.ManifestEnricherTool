using EAVFW.Extensions.Manifest.ManifestEnricherTool;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands.GPT;
using EAVFW.Extensions.Manifest.SDK;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.CommandLine;
using System.CommandLine.IO;
using System.IO;
using System.Threading.Tasks;

namespace EAVFW.Extensions.Manifest.Tests
{
    [TestClass]
    public class AppTests
    {
        private readonly TestConsole _console = new TestConsole();

        [TestMethod]
        public async Task AMistakeInTheManifestIsToldInOneLine()
        {
            var folder = Directory.CreateTempSubdirectory("eavfw-");
            try
            {
                var file = Path.Combine(folder.FullName, "manifest.json");
                File.WriteAllText(file, """
                    { "version": "1.0.0", "entities": { "Widget": { "pluralName": "Widgets", "attributes": {
                        "Name": { "isPrimaryField": true },
                        "Foo": { "type": { "type": "lookup", "referenceType": "Nope" } } } } } }
                    """);

                Assert.AreEqual(1, await CreateApp().InvokeAsync(["--path", file, "--customizationprefix", "Acme"], _console));

                Assert.AreEqual("manifest.json: error: The attribute 'Foo' of the entity 'Widget' is a lookup to 'Nope', but there is no entity 'Nope'.",
                    _console.Error.ToString()!.Trim());
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        }

        [TestMethod]
        public async Task TheHelpLeavesOutWhatIsNotFinished()
        {
            Assert.AreEqual(0, await CreateApp(new GPTCommand(new GPTReviewCommand(new GPTReviewPrCommand()))).InvokeAsync(["--help"], _console));

            Assert.IsFalse(_console.Out.ToString()!.Contains("gpt"), _console.Out.ToString());
        }

        [TestMethod]
        public async Task ABrokenManifestIsToldInOneLineWithItsPlace()
        {
            var (code, folder) = await Generate("""{ "version": "1.0.0" "entities": {} }""");

            Assert.AreEqual(1, code);
            StringAssert.StartsWith(_console.Error.ToString(), $"{Path.Combine(folder, "manifest.json")}(1,");
            StringAssert.Contains(_console.Error.ToString(), "): error broken-json: ");
            Assert.AreEqual(1, _console.Error.ToString()!.Trim().Split('\n').Length);
        }

        [TestMethod]
        public async Task WhatTheLinterCallsAnErrorIsAWarningWhenTheManifestIsMade()
        {
            var (code, folder) = await Generate("""
                { "version": "1.0.0", "entities": { "Widget": { "pluralName": "Widgets", "attributes": {
                    "Name": { "type": "string", "isPrimaryField": true }, "Stage": { "type": { "type": "choice", "name": "Stage", "options": {} } } } } } }
                """);

            Assert.AreEqual(0, code);
            StringAssert.Contains(_console.Out.ToString(), $"{Path.Combine(folder, "manifest.json")}(2,");
            StringAssert.Contains(_console.Out.ToString(), ": warning choice-without-options: ");
            Assert.IsFalse(_console.Out.ToString()!.Contains("more to say"));
        }

        [TestMethod]
        public async Task TheNumberOfWarningsIsToldWhenTheManifestIsMade()
        {
            await Generate("""
                { "version": "1.0.0", "entities": { "Widget": { "pluralName": "Widgets", "attributes": {
                    "Name": { "type": "string", "isPrimaryField": true, "maxLength": 20 } } } } }
                """);

            StringAssert.Contains(_console.Out.ToString(), "The linter has 1 more to say. Run 'eavfw-manifest lint' ");
        }

        [TestMethod]
        public async Task WhatStopsTheGenerationIsToldWithoutATrace()
        {
            var (code, _) = await Generate("""
                { "version": "1.0.0", "entities": { "Widget": { "pluralName": "Widgets", "attributes": {
                    "Name": { "type": "string", "isPrimaryField": true }, "[merge()]": "[variables('audit')]" } } } }
                """);

            Assert.AreEqual(1, code);
            StringAssert.Contains(_console.Out.ToString(), "warning unknown-variable: ");
            Assert.AreEqual("manifest.json: error: The complete manifest could not be made. Correct the mistake above first.",
                _console.Error.ToString()!.Trim());
        }

        [TestMethod]
        public async Task ABrokenKeptVersionDoesNotStopTheGeneration()
        {
            var (code, _) = await Generate(Fine, """{ "version": "0.9.0", """);

            Assert.AreEqual(0, code, _console.Error.ToString());
            StringAssert.Contains(_console.Out.ToString(), "warning broken-json: ");
        }

        [TestMethod]
        public async Task TextAfterTheManifestDoesNotStopTheGeneration()
        {
            var (code, _) = await Generate(Fine + " }");

            Assert.AreEqual(0, code, _console.Error.ToString());
            StringAssert.Contains(_console.Out.ToString(), "warning broken-json: ");
        }

        private const string Fine = """
            { "version": "1.0.0", "entities": { "Widget": { "pluralName": "Widgets", "attributes": {
                "Name": { "type": "string", "isPrimaryField": true } } } } }
            """;

        private async Task<(int Code, string Folder)> Generate(string manifest, string kept = null)
        {
            var folder = Directory.CreateTempSubdirectory("eavfw-");
            try
            {
                var file = Path.Combine(folder.FullName, "manifest.json");
                File.WriteAllText(file, manifest);
                if (kept != null)
                    File.WriteAllText(Path.Combine(folder.CreateSubdirectory("manifests").FullName, "manifest.0.9.0.g.json"), kept);

                return (await CreateApp().InvokeAsync(["--path", file, "--customizationprefix", "Acme"], _console), folder.FullName);
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        }

        private static App CreateApp(params Command[] commands)
        {
            var services = new ServiceCollection().AddLogging().AddManifestSDK<SQLClientParameterGenerator>().BuildServiceProvider();

            return new App(NullLogger<App>.Instance, commands, services.GetRequiredService<IManifestEnricher>(),
                new ManifestMerger(new ModuleMetadataEnricher()));
        }
    }
}
