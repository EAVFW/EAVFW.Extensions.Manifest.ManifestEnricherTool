using EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

namespace EAVFW.Cli.Commands;

/// <summary>The commands as one writes them in an app, for texts that say what to do.</summary>
public static class CommandNames
{
    public const string Generate = "dotnet eavfw generate";
    public const string Lint = "dotnet eavfw lint";
    public const string Show = "dotnet eavfw show";
    public const string NewVersion = "dotnet eavfw new-version";

    /// <summary>The same for the texts of the linter.</summary>
    public static CommandTexts ForLinter { get; } = new()
    {
        Tool = "eavfw",
        Lint = Lint,
        Generate = Generate,
        BeginVersion = $"Run '{NewVersion}'. Your change stays as it is, and goes into the new version.",
    };
}
