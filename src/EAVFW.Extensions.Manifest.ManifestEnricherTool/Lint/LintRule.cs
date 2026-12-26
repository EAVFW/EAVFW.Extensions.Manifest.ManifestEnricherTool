using System.Collections.Generic;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>What a rule looks at.</summary>
public enum LintSubject
{
    /// <summary>The manifest as it is now.</summary>
    Manifest,
    /// <summary>The manifest and the versions kept in <c>manifests</c>.</summary>
    Versions,
    /// <summary>Other files of the project.</summary>
    Project,
}

/// <summary>Manifests that show a rule. The tests run every one of them.</summary>
/// <param name="Wrong">The rule finds something here, and no other rule does.</param>
/// <param name="Right">No rule finds anything here.</param>
/// <param name="Kept">The version before, for rules that compare.</param>
/// <param name="Settings">What stands in <c>eavfw-lint.json</c>, for rules that need it.</param>
/// <param name="RightSettings">What stands there in the right example, when it is something else.</param>
/// <param name="File">For rules about other files: the file that Wrong and Right show, from the folder of the project.</param>
/// <param name="Others">The other files such a rule needs, by name.</param>
public sealed record LintExample(
    string Wrong,
    string Right,
    string Kept = null,
    string Settings = null,
    string RightSettings = null,
    string File = null,
    IReadOnlyDictionary<string, string> Others = null);

/// <summary>
/// One mistake the linter knows. Every class that is built on this one is a rule; there is no other list.
/// </summary>
public abstract class LintRule
{
    /// <summary>The name of the rule. It never changes, as settings and searches use it.</summary>
    public abstract string Code { get; }

    public virtual LintSeverity Severity => LintSeverity.Error;

    public virtual LintSubject Subject => LintSubject.Manifest;

    /// <summary>The rule in one line.</summary>
    public abstract string Title { get; }

    /// <summary>What happens when nobody corrects it, for <c>--explain</c>.</summary>
    public abstract string Explanation { get; }

    public abstract LintExample Example { get; }

    /// <summary>Without it nothing else can be trusted, so it cannot be turned off.</summary>
    public virtual bool IsAlwaysOn => false;

    public abstract IEnumerable<LintFinding> Check(LintContext context);

    protected LintFinding Report(ManifestNode node, string path, string message, string fix, LintSeverity? severity = null) =>
        Report(node.Position, path, message, fix, severity);

    protected LintFinding Report(SourcePosition position, string path, string message, string fix, LintSeverity? severity = null) =>
        new(Code, severity ?? Severity, position, path, message, fix);
}
