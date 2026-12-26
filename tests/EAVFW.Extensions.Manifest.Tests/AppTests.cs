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

        private static App CreateApp(params Command[] commands)
        {
            var services = new ServiceCollection().AddLogging().AddManifestSDK<SQLClientParameterGenerator>().BuildServiceProvider();

            return new App(NullLogger<App>.Instance, commands, services.GetRequiredService<IManifestEnricher>(),
                new ManifestMerger(new ModuleMetadataEnricher()));
        }
    }
}
