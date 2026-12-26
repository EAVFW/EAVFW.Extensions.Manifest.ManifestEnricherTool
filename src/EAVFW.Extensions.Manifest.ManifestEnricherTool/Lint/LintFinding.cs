namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

public enum LintSeverity
{
    /// <summary>The app runs, but something in it does not do what is written.</summary>
    Warning,
    /// <summary>The manifest or the tables cannot be made, or the app fails or loses values.</summary>
    Error,
}

/// <summary>Line and column count from 1. Line 0 stands for a file as a whole.</summary>
public sealed record SourcePosition(string File, int Line, int Column);

/// <summary>Something that is wrong, for the one who wrote it.</summary>
/// <param name="Path">Where in the manifest, such as <c>entities/Order/pluralName</c>. Empty for other files.</param>
/// <param name="Message">What is wrong, and what comes of it.</param>
/// <param name="Fix">What to write instead.</param>
public sealed record LintFinding(
    string Code,
    LintSeverity Severity,
    SourcePosition Position,
    string Path,
    string Message,
    string Fix)
{
    /// <summary>The path and the message as one text.</summary>
    public string Text => Path.Length == 0 ? Message : $"{Path}: {Message}";
}
