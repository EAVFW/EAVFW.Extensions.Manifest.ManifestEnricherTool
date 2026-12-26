


using EAVFW.Extensions.Manifest.ManifestEnricherTool;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.CommandLine;
using System.CommandLine.IO;
using System.CommandLine.NamingConventionBinder;
using System.CommandLine.Parsing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Xml.Linq;

public class InstallCommand : Command
{
    private readonly IHttpClientFactory httpClientFactory;
    public Option<string> Version = new Option<string>("--version", "The version to install. The newest one that is not a preview when left out");
    public Argument<string> PackageName = new Argument<string>("PackageName", "The package to install, a valid nuget package");

    public Option<string> ShortName = new Option<string>("--short-name", "If provided, the installed extension is not merged in but added as a separate module");


    public InstallCommand(IHttpClientFactory httpClientFactory) : base("install", "installs a manifest extension")
    {
        Version.AddAlias("-v");
        Version.IsRequired = false;

        Add(Version);

        ShortName.AddAlias("ShortName");
        ShortName.IsRequired = false;
        Add(ShortName);

        Add(PackageName);

        Handler = CommandHandler.Create<ParseResult, IConsole>(Run);
        this.httpClientFactory=httpClientFactory;
    }

    private async Task<int> Run(ParseResult parseResult, IConsole console)
    {
        var packageName= parseResult.GetValueForArgument(PackageName);
        var packageVersion = parseResult.GetValueForOption(Version);

        int Fail(string message)
        {
            console.Error.WriteLine(message);
            return 1;
        }

        var manifestFiles = Directory.GetFiles(Directory.GetCurrentDirectory(), "manifest.json", SearchOption.AllDirectories)
            .Where(c=>Directory.GetFiles(Path.GetDirectoryName(c),"*.csproj").Any())
            .ToArray();

        if (manifestFiles.Length != 1)
            return Fail(manifestFiles.Length == 0
                ? "There is no manifest.json with a project beside it in this folder or below it."
                : "There is more than one manifest.json with a project beside it. Run this in the folder of one of them: " + string.Join(", ", manifestFiles));

        var manifestFilePath = manifestFiles[0];

        var http = httpClientFactory.CreateClient();
        var services = JToken.Parse(await http.GetStringAsync($"https://api.nuget.org/v3/index.json"));

        // A version that is asked for may be a preview.
        var package = await FindPackageAsync(http, services, packageName, includePreviews: packageVersion != null);
        if (package == null)
            return Fail(packageVersion != null
                ? $"There is no package '{packageName}' on NuGet."
                : $"There is no package '{packageName}' on NuGet with a version that is not a preview. Ask for a preview with --version.");

        var id = package["id"].ToString();
        var version = packageVersion ?? package["version"].ToString();

        var data = await DownloadAsync(http, services, id, version);
        if (data == null)
            return Fail($"There is no version {version} of {id} on NuGet.");

        using var content = new ZipArchive(new MemoryStream(data));

        var file = content.GetEntry("eavfw/manifest/manifest.extensions.json");
        if (file == null)
            return Fail($"{id} {version} is not an extension: it brings nothing to the manifest.");

        console.WriteLine($"Installing {id} {version}");

        using var extensions = new StreamReader(file.Open());
        var manifest = JToken.ReadFrom(new JsonTextReader(extensions)) as JObject;

        var shortName = parseResult.GetValueForOption(ShortName);
        if (!string.IsNullOrEmpty(shortName))
        {
            var fileName = Path.ChangeExtension(manifestFilePath, $".{shortName}.json");

            if (File.Exists(fileName))
            {
                var original = JToken.Parse(File.ReadAllText(fileName)) as JObject;

                manifest.Merge(original, new JsonMergeSettings
                {
                    // union array values together to avoid duplicates
                    MergeArrayHandling = MergeArrayHandling.Union,
                    PropertyNameComparison = System.StringComparison.OrdinalIgnoreCase,
                    MergeNullValueHandling = MergeNullValueHandling.Ignore
                });

                WarnAboutComments(console, fileName);
                ManifestText.Overwrite(fileName, manifest.ToString(Formatting.Indented));
            }
            else
            {
                File.WriteAllText(fileName, manifest.ToString(Formatting.Indented));
            }

            console.WriteLine($"Written: {fileName}");
        }
        else
        {
          //  File.Copy(manifestFilePath, Path.ChangeExtension(manifestFilePath,$".{Directory.GetFiles(Path.GetDirectoryName(manifestFilePath), "*.bac.json").Count()}.bac.json"));

            var original = JToken.Parse(File.ReadAllText(manifestFilePath)) as JObject;

            manifest.Merge(original, new JsonMergeSettings
            {
                // union array values together to avoid duplicates
                MergeArrayHandling = MergeArrayHandling.Union,
                PropertyNameComparison = System.StringComparison.OrdinalIgnoreCase,
                MergeNullValueHandling = MergeNullValueHandling.Ignore
            });

            WarnAboutComments(console, manifestFilePath);
            ManifestText.Overwrite(manifestFilePath, manifest.ToString(Formatting.Indented));
            console.WriteLine($"Written: {manifestFilePath}");
        }


        var csprojct = Directory.GetFiles(Path.GetDirectoryName(manifestFilePath), "*.csproj");
        if (csprojct.Length==1)
        {
            var proj = XDocument.Load(csprojct[0]);

            var clean_itemgroup_elements = proj.Root.Elements("ItemGroup").Where(ig => ig.Elements().All(n=>n.Name == "PackageReference") && !ig.Attributes("Condition").Any() ).ToArray();

            var with_packages = clean_itemgroup_elements.SelectMany(ig => ig.Elements("PackageReference"))
                .Where(k => string.Equals(k.Attribute("Include").Value, id, System.StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (!with_packages.Any())
            {
                if (clean_itemgroup_elements.Any())
                {
                    clean_itemgroup_elements.FirstOrDefault().Add(new XElement("PackageReference", new XAttribute("Include",id), new XAttribute("Version",version)));

                   
                }
                else
                {
                    proj.Root.Add(new XElement("ItemGroup", new XElement("PackageReference", new XAttribute("Include", id), new XAttribute("Version", version))));
                }

                proj.Save(csprojct[0]);
                console.WriteLine($"Added {id} {version} to {csprojct[0]}");
            }
            else if (with_packages[0].Attribute("Version") is XAttribute current && current.Value != version)
            {
                if (packageVersion != null)
                {
                    current.Value = version;
                    proj.Save(csprojct[0]);
                    console.WriteLine($"Changed {id} to {version} in {csprojct[0]}");
                }
                else
                {
                    console.WriteLine($"Warning: {csprojct[0]} keeps {id} {current.Value}, while the manifest now has what {version} brings. Use --version to change both.");
                }
            }
        }
        else
        {
            console.WriteLine($"Warning: there are several projects beside the manifest, so add the package {id} {version} to the right one yourself.");
        }

        return 0;
    }

    private static void WarnAboutComments(IConsole console, string path)
    {
        if (ManifestText.HasComments(File.ReadAllText(path)))
            console.WriteLine($"Warning: the comments in {path} are not kept. Get them back from git if you need them.");
    }

    private static async Task<JToken> FindPackageAsync(HttpClient http, JToken services, string name, bool includePreviews)
    {
        var search = GetService(services, "SearchQueryService");
        var found = JToken.Parse(await http.GetStringAsync($"{search}?q={System.Uri.EscapeDataString(name)}&skip=0&take=10&prerelease={includePreviews}&semVerLevel=2.0.0"));

        return found["data"].FirstOrDefault(package =>
            string.Equals(package["id"].ToString(), name, System.StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<byte[]> DownloadAsync(HttpClient http, JToken services, string id, string version)
    {
        var packages = GetService(services, "PackageBaseAddress/3.0.0");
        using var response = await http.GetAsync($"{packages}{id}/{version}/{id}.{version}.nupkg".ToLowerInvariant());

        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync();
    }

    private static string GetService(JToken services, string type) =>
        services.SelectTokens($"$.resources[?(@['@type']=='{type}')]['@id']").First().ToString();
}
