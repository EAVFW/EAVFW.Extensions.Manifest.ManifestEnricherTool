using System;
using System.CommandLine;
using System.CommandLine.IO;
using System.CommandLine.NamingConventionBinder;
using System.CommandLine.Parsing;
using System.IO;
using System.Linq;
using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;
using LibGit2Sharp;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Commands
{
    /// <summary>Looks for mistakes in a manifest. The rules are in the folder <c>Lint/Rules</c>.</summary>
    public class LintCommand : Command
    {
        private readonly Argument<string> _path = new("path", () => ".", "The folder of the manifest, such as src/MyApp.Models, or the folder of the project");

        private readonly Option<LintFormat> _format = new("--format", () => LintFormat.Text, "text, json, or github for notes at the lines of a pull request");

        private readonly Option<bool> _strict = new("--strict", "Return 1 for warnings too");

        private readonly Option<string> _since = new("--since", "The commit that the files in manifests/ are compared with. HEAD without it; use origin/main for a pull request");

        private readonly Option<string> _explain = new("--explain", "Tell more about a rule, with an example. 'all' lists the rules");

        private readonly Option<FileInfo> _writeSchema = new("--write-schema", $"Write the JSON schema that helps in an editor, and stop. Call it {JsonSchemaWriter.FileName}");

        public LintCommand() : base("lint", "Look for mistakes in the manifest and say what to write instead. It needs no database and changes nothing")
        {
            Add(_path);
            Add(_format);
            Add(_strict);
            Add(_since);
            Add(_explain);
            Add(_writeSchema);

            Handler = CommandHandler.Create<ParseResult, IConsole>(Run);
        }

        private int Run(ParseResult parseResult, IConsole console)
        {
            if (parseResult.GetValueForOption(_explain) is { } code)
                return Explain(code, console);

            if (parseResult.GetValueForOption(_writeSchema) is { } schema)
            {
                File.WriteAllText(schema.FullName, JsonSchemaWriter.Write());
                console.WriteLine($"Wrote {schema.FullName}");
                return 0;
            }

            var path = parseResult.GetValueForArgument(_path);
            var manifest = FindManifest(path);
            if (manifest == null)
                return Fail(console, $"there is no manifest.json in '{path}'. Name its folder, for example: {CommandTexts.Current.Lint} src/MyApp.Models");

            var since = parseResult.GetValueForOption(_since);
            if (since != null && !HasCommit(manifest, since))
                return Fail(console, $"git does not know '{since}' here. In a pull request, fetch the branch first: actions/checkout needs fetch-depth: 0.");

            var format = parseResult.GetValueForOption(_format);
            LintResult result;
            try
            {
                result = Linter.Run(Path.GetDirectoryName(manifest), Path.GetFileName(manifest), since ?? "HEAD");
            }
            catch (Exception exception)
            {
                return Fail(console, $"the manifest could not be checked: {exception.Message} This is a mistake in the linter. Please report it.");
            }

            console.Write(LintReport.Write(result, format, GetFolder(format, manifest)));

            return result.Errors > 0 || parseResult.GetValueForOption(_strict) && result.Warnings > 0 ? 1 : 0;
        }

        private static int Explain(string code, IConsole console)
        {
            if (code == "all")
            {
                foreach (var each in Linter.Rules)
                    console.WriteLine($"{each.Code,-30} {each.Severity.ToString().ToLowerInvariant(),-8} {each.Title}");
                return 0;
            }

            var rule = Linter.Rules.FirstOrDefault(rule => rule.Code == code);
            if (rule != null)
            {
                console.WriteLine(LintExplanation.Write(rule));
                return 0;
            }

            var similar = Similar.Find(Linter.Rules.Select(other => other.Code), code);
            return Fail(console, $"there is no rule '{code}'. {(similar == null ? "Use --explain all to see them." : $"Did you mean '{similar}'?")}");
        }

        private static int Fail(IConsole console, string message)
        {
            console.Error.WriteLine($"{CommandTexts.Current.Lint}: error: {message}");
            return 1;
        }

        /// <returns>The manifest in the folder, or the only one in the projects below it. Null when there is none.</returns>
        private static string FindManifest(string path)
        {
            if (File.Exists(path))
            {
                // A part says nothing on its own, so the whole manifest is read.
                var whole = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), "manifest.json");
                return ManifestMerger.GetManifestFiles(Path.GetDirectoryName(whole)).Any(part => Path.GetFileName(part) == Path.GetFileName(path)) && File.Exists(whole)
                    ? whole
                    : Path.GetFullPath(path);
            }

            foreach (var name in new[] { "manifest.json", "manifest.extensions.json" })
            {
                if (File.Exists(Path.Combine(path, name)))
                    return Path.GetFullPath(Path.Combine(path, name));
            }

            var source = Path.Combine(path, "src");
            var found = Directory.Exists(source)
                ? Directory.GetDirectories(source).Select(folder => Path.Combine(folder, "manifest.json")).Where(File.Exists).ToArray()
                : [];
            return found.Length == 1 ? Path.GetFullPath(found[0]) : null;
        }

        private static bool HasCommit(string manifest, string since)
        {
            var root = Repository.Discover(Path.GetDirectoryName(manifest));
            if (root == null)
                return false;

            using var repository = new Repository(root);
            return repository.Lookup<Commit>(since) != null;
        }

        /// <summary>GitHub wants files from the top of the repository. People want them from where they are.</summary>
        private static string GetFolder(LintFormat format, string manifest) =>
            format != LintFormat.GitHub
                ? Directory.GetCurrentDirectory()
                : Environment.GetEnvironmentVariable("GITHUB_WORKSPACE") is { Length: > 0 } workspace && !Path.GetRelativePath(workspace, manifest).StartsWith("..")
                    ? workspace
                    : GitRepositoryLocator.FindGitRepositoryRoot(Path.GetDirectoryName(manifest)) ?? Directory.GetCurrentDirectory();
    }
}
