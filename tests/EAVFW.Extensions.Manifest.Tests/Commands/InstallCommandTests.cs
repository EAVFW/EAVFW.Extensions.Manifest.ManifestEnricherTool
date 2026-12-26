using EAVFW.Extensions.Manifest.ManifestEnricherTool;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.CommandLine;
using System.CommandLine.IO;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFW.Extensions.Manifest.Tests.Commands
{
    /// <summary>
    /// Installs through the root command, which has a --version of its own. The answers of NuGet are made here.
    /// </summary>
    [TestClass]
    public class InstallCommandTests
    {
        private const string Written = "{\r\n  \"version\": \"1.0.0\"\r\n}\r\n";

        private readonly TestConsole _console = new TestConsole();
        private string _folder;
        private string _before;

        private string Manifest => File.ReadAllText(Path.Combine(_folder, "manifest.json"));

        private string Project => File.ReadAllText(Path.Combine(_folder, "Acme.Models.csproj"));

        [TestInitialize]
        public void CreateProject()
        {
            _folder = Directory.CreateTempSubdirectory("eavfw-").FullName;
            File.WriteAllText(Path.Combine(_folder, "manifest.json"), Written);
            File.WriteAllText(Path.Combine(_folder, "Acme.Models.csproj"), "<Project />");

            _before = Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(_folder);
        }

        [TestCleanup]
        public void DeleteFolder()
        {
            Directory.SetCurrentDirectory(_before);
            Directory.Delete(_folder, recursive: true);
        }

        [TestMethod]
        public async Task TheNewestVersionIsInstalled()
        {
            Assert.AreEqual(0, await InstallAsync("acme.notes"));

            StringAssert.Contains(Manifest, "\"from\": \"2.0.0\"");
            StringAssert.Contains(Project, "<PackageReference Include=\"Acme.Notes\" Version=\"2.0.0\" />");
            StringAssert.Contains(_console.Out.ToString(), "Installing Acme.Notes 2.0.0");
            Assert.IsFalse(_console.Out.ToString().Contains("totalDownloads"), "The answers of NuGet are not shown.");
        }

        [DataTestMethod]
        [DataRow("--version")]
        [DataRow("-v")]
        public async Task TheVersionThatIsAskedForIsInstalled(string option)
        {
            Assert.AreEqual(0, await InstallAsync("Acme.Notes", option, "1.5.0"));

            StringAssert.Contains(Manifest, "\"from\": \"1.5.0\"");
            StringAssert.Contains(Project, "Version=\"1.5.0\"");
        }

        [TestMethod]
        public async Task AnotherVersionTakesThePlaceOfTheFirst()
        {
            await InstallAsync("Acme.Notes", "--version", "1.5.0");
            await InstallAsync("Acme.Notes", "--version", "2.0.0");

            StringAssert.Contains(Project, "Version=\"2.0.0\"");
            Assert.IsFalse(Project.Contains("1.5.0"));
        }

        [DataTestMethod]
        [DataRow("There is no version 9.0.0 of Acme.Notes on NuGet.", "Acme.Notes", "--version", "9.0.0")]
        [DataRow("There is no package 'Acme.Unknown' on NuGet with a version that is not a preview. Ask for a preview with --version.", "Acme.Unknown")]
        [DataRow("There is no package 'Acme.Unknown' on NuGet.", "Acme.Unknown", "-v", "1.0.0")]
        public async Task WhatIsNotThereIsSaid(string message, params string[] arguments)
        {
            Assert.AreEqual(1, await InstallAsync(arguments));

            Assert.AreEqual(message, _console.Error.ToString().Trim());
            Assert.AreEqual(Written, Manifest);
        }

        [DataTestMethod]
        [DataRow("--short-name")]
        [DataRow("ShortName")]
        public async Task TheExtensionCanHaveAFileOfItsOwn(string option)
        {
            Assert.AreEqual(0, await InstallAsync("Acme.Notes", option, "notes"));

            Assert.AreEqual(Written, Manifest);
            StringAssert.Contains(File.ReadAllText(Path.Combine(_folder, "manifest.notes.json")), "\"from\": \"2.0.0\"");
        }

        [TestMethod]
        public async Task LostCommentsAreSaid()
        {
            File.WriteAllText(Path.Combine(_folder, "manifest.json"), "{\r\n  // Why\r\n  \"version\": \"1.0.0\"\r\n}");

            await InstallAsync("Acme.Notes");

            StringAssert.Contains(_console.Out.ToString(), "Warning: the comments in ");
            Assert.AreEqual(Manifest.Split('\n').Length, Manifest.Split("\r\n").Length, "The line endings stay.");
        }

        private Task<int> InstallAsync(params string[] arguments)
        {
            var command = new App(NullLogger<App>.Instance, [new InstallCommand(new NuGet())], null, new ManifestMerger(new ModuleMetadataEnricher()));
            return command.InvokeAsync(["install", .. arguments], _console);
        }

        /// <summary>Has the package Acme.Notes in the versions 1.5.0 and 2.0.0.</summary>
        private sealed class NuGet : HttpMessageHandler, IHttpClientFactory
        {
            public HttpClient CreateClient(string name) => new HttpClient(this, disposeHandler: false);

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                Task.FromResult(Answer(request.RequestUri.AbsolutePath) is HttpContent content
                    ? new HttpResponseMessage(HttpStatusCode.OK) { Content = content }
                    : new HttpResponseMessage(HttpStatusCode.NotFound));

            private static HttpContent Answer(string path) => path switch
            {
                "/v3/index.json" => new StringContent("""
                    {
                      "resources": [
                        { "@id": "https://nuget.example.test/query", "@type": "SearchQueryService" },
                        { "@id": "https://nuget.example.test/files/", "@type": "PackageBaseAddress/3.0.0" }
                      ]
                    }
                    """),
                "/query" => new StringContent("""
                    {
                      "data": [
                        { "id": "Acme.Notes.More", "version": "3.0.0", "totalDownloads": 2 },
                        { "id": "Acme.Notes", "version": "2.0.0", "totalDownloads": 1 }
                      ]
                    }
                    """),
                "/files/acme.notes/1.5.0/acme.notes.1.5.0.nupkg" => new ByteArrayContent(Pack("1.5.0")),
                "/files/acme.notes/2.0.0/acme.notes.2.0.0.nupkg" => new ByteArrayContent(Pack("2.0.0")),
                _ => null,
            };

            private static byte[] Pack(string version)
            {
                var package = new MemoryStream();

                using (var archive = new ZipArchive(package, ZipArchiveMode.Create, leaveOpen: true))
                using (var writer = new StreamWriter(archive.CreateEntry("eavfw/manifest/manifest.extensions.json").Open()))
                    writer.Write($$"""{ "variables": { "notes": { "from": "{{version}}" } } }""");

                return package.ToArray();
            }
        }
    }
}
