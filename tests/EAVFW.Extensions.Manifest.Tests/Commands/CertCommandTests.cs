using EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.CommandLine;
using System.CommandLine.IO;
using System.Threading.Tasks;

namespace EAVFW.Extensions.Manifest.Tests.Commands
{
    [TestClass]
    public class CertCommandTests
    {
        private readonly TestConsole _console = new TestConsole();

        [TestMethod]
        public async Task TheSubjectIsRequired()
        {
            Assert.AreEqual(1, await new CertCommand().InvokeAsync([], _console));

            StringAssert.Contains(_console.Error.ToString(), "Option '--subject' is required.");
        }

        [TestMethod]
        public async Task ASubjectThatIsNoneIsExplained()
        {
            Assert.AreEqual(1, await new CertCommand().InvokeAsync(["--subject", "acme"], _console));

            Assert.AreEqual("'acme' is not the subject of a certificate. Write it like CN=acme.", _console.Error.ToString()!.Trim());
        }
    }
}
