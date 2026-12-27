using EAVFW.Extensions.Manifest.ManifestEnricherTool;
using EAVFW.Extensions.Manifest.SDK;
using EAVFW.Extensions.Manifest.SDK.Migrations;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace EAVFW.Cli.Commands;

/// <summary>A complete manifest and what is made with it, in a temporary folder until <see cref="MoveTo"/>.</summary>
public sealed class CompleteManifest : IDisposable
{
    private const string FileName = "manifest.g.json";

    /// <summary>The generation writes to the current folder, and a program has only one.</summary>
    private static readonly SemaphoreSlim CurrentFolder = new(1, 1);

    private readonly string _folder;

    private CompleteManifest(string folder)
    {
        _folder = folder;
        Manifest = Read(File)!;
    }

    /// <summary>The whole path of the complete manifest.</summary>
    public string File => Path.Combine(_folder, "obj", FileName);

    public LintManifest Manifest { get; }

    /// <summary>Runs the generation. Nothing in the app is changed.</summary>
    /// <param name="manifest">The manifest. Its parts are in the same folder.</param>
    /// <param name="modelFolder">The folder that the build runs the generation in.</param>
    public static async Task<CompleteManifest> MakeAsync(string manifest, string modelFolder, string? prefix)
    {
        var folder = Directory.CreateTempSubdirectory("eavfw-").FullName;
        try
        {
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddManifestSDK<SQLClientParameterGenerator>()
                .Configure<ManifestEnricherOptions>(options => options.Path = modelFolder)
                .BuildServiceProvider();
            var merged = await new ManifestMerger(new ModuleMetadataEnricher()).MergeManifests(new FileInfo(manifest));

            await CurrentFolder.WaitAsync();
            var before = Directory.GetCurrentDirectory();
            try
            {
                Directory.SetCurrentDirectory(folder);
                using var _ = await services.GetRequiredService<IManifestEnricher>().LoadJsonDocumentAsync(merged, prefix, NullLogger.Instance);
            }
            finally
            {
                Directory.SetCurrentDirectory(before);
                CurrentFolder.Release();
            }

            return new CompleteManifest(folder);
        }
        catch
        {
            Directory.Delete(folder, recursive: true);
            throw;
        }
    }

    /// <summary>Puts the files in the folder <c>obj</c> of the model, the complete manifest last. Each comes there in one piece.</summary>
    /// <returns>The files that are new or different.</returns>
    public IReadOnlyList<string> MoveTo(string obj)
    {
        var made = Path.GetDirectoryName(File)!;
        var written = new List<string>();
        foreach (var file in Directory.EnumerateFiles(made, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).OrderBy(file => file == File))
        {
            var target = Path.Combine(obj, Path.GetRelativePath(made, file));
            if (System.IO.File.Exists(target) && System.IO.File.ReadAllBytes(target).AsSpan().SequenceEqual(System.IO.File.ReadAllBytes(file)))
            {
                // The build makes the manifest again when the one in obj is older than manifest.json.
                System.IO.File.SetLastWriteTimeUtc(target, DateTime.UtcNow);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var half = $"{target}.{Environment.ProcessId}.tmp";
            try
            {
                System.IO.File.Copy(file, half, overwrite: true);
                System.IO.File.SetLastWriteTimeUtc(half, DateTime.UtcNow);
                System.IO.File.Move(half, target, overwrite: true);
            }
            finally
            {
                System.IO.File.Delete(half);
            }

            written.Add(target);
        }

        return written;
    }

    /// <returns>Null when there is no such file, or it is no manifest.</returns>
    public static LintManifest? Read(string file) =>
        System.IO.File.Exists(file) && ManifestReader.Read(file).Root is { IsObject: true } root ? new LintManifest(root) : null;

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
