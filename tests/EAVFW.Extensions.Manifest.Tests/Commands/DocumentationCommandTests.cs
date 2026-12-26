using EAVFW.Extensions.Docs.Extractor;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands.Documentation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.CommandLine.IO;
using System.CommandLine.Parsing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using WorkflowEngine.Core;

namespace EAVFW.Extensions.Manifest.Tests.Commands
{
    [TestClass]
    public class DocumentationCommandTests
    {
        [TestMethod]
        public async Task ExtractNeedsAnAssembly()
        {
            using var services = new ServiceCollection().AddDocument().BuildServiceProvider();
            var command = new DocumentationSourceExtractorCommand(services.GetRequiredService<IDocumentLogic>());

            Assert.AreEqual(126, await new Parser(command).InvokeAsync(["-t", "Plugins"]));
        }

        [TestMethod]
        public async Task ExtractMakesTheFolderItWritesIn()
        {
            var folder = Directory.CreateTempSubdirectory("eavfw-");
            try
            {
                using var services = new ServiceCollection().AddDocument().BuildServiceProvider();
                var command = new DocumentationSourceExtractorCommand(services.GetRequiredService<IDocumentLogic>());
                var assembly = typeof(DocumentationCommandTests).Assembly.Location;
                var output = Path.Combine(folder.FullName, "docs", "source");

                Assert.AreEqual(0, await new Parser(command).InvokeAsync(["-t", "Plugins", "-a", assembly, "-p", assembly, "-o", output]));

                Assert.IsTrue(File.Exists(Path.Combine(output, "plugins.json")));
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        }

        [TestMethod]
        public async Task ExtractFindsTheWorkflowsOfAWizard()
        {
            var folder = Directory.CreateTempSubdirectory("eavfw-");
            try
            {
                using var services = new ServiceCollection().AddDocument().BuildServiceProvider();
                var command = new DocumentationSourceExtractorCommand(services.GetRequiredService<IDocumentLogic>());
                var assembly = typeof(DocumentationCommandTests).Assembly.Location;
                var manifest = Path.Combine(folder.FullName, "manifest.g.json");
                File.WriteAllText(manifest, """
                    { "entities": { "Deal": { "wizards": { "Offer": { "tabs": { "First": { "columns": {},
                        "onTransitionIn": { "workflow": "SendOffer" },
                        "onTransitionOut": { "workflow": "SendOffer" },
                        "actions": { "Send": { "workflow": "SendOffer" } }
                    } } } } } } }
                    """);
                // A library without .NET code can be beside the assemblies.
                File.WriteAllText(Path.Combine(folder.FullName, "native.dll"), "");
                File.Copy(assembly, Path.Combine(folder.FullName, Path.GetFileName(assembly)));

                Assert.AreEqual(0, await new Parser(command).InvokeAsync(["-t", "Wizards", "-a", assembly,
                    "-p", Path.Combine(folder.FullName, "*.dll"), "-gm", manifest, "-o", folder.FullName]));

                var file = Directory.GetFiles(Path.Combine(folder.FullName, "wizards")).Single();
                Assert.AreEqual(3, Regex.Matches(File.ReadAllText(file), "x-workflowSummary").Count);
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        }

        [TestMethod]
        public async Task GenerateSaysWhatIsMissing()
        {
            var console = new TestConsole();

            Assert.AreEqual(1, await new Parser(new DocumentationGeneratorCommand()).InvokeAsync([], console));

            StringAssert.Contains(console.Out.ToString(), "-gm, -p, -w, -o");
        }
    }

    /// <summary>Sends the offer.</summary>
    public class SendOffer : Workflow
    {
    }
}
