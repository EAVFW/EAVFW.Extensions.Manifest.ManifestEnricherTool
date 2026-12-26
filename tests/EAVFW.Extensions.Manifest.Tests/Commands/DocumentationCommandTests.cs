using EAVFW.Extensions.Docs.Extractor;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands.Documentation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.CommandLine.IO;
using System.CommandLine.Parsing;
using System.Threading.Tasks;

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
        public async Task GenerateSaysWhatIsMissing()
        {
            var console = new TestConsole();

            Assert.AreEqual(1, await new Parser(new DocumentationGeneratorCommand()).InvokeAsync([], console));

            StringAssert.Contains(console.Out.ToString(), "-gm, -p, -w, -o");
        }
    }
}
