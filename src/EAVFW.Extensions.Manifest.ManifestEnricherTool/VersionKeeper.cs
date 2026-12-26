using System;
using System.IO;
using Semver;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool
{
    /// <summary>
    /// Keeps a version of the model in the folder <c>manifests</c>, and begins the next in <c>manifest.json</c>.
    /// </summary>
    public static class VersionKeeper
    {
        /// <param name="folder">The folder of the model.</param>
        /// <returns>The file that a version is kept in, also when it is not there yet.</returns>
        public static string GetKeptFile(string folder, string version) =>
            Path.Combine(folder, "manifests", $"manifest.{version}.g.json");

        /// <returns>Null when it is not a version like 1.0.0.</returns>
        public static SemVersion ReadVersion(string version) =>
            SemVersion.TryParse(version ?? "", SemVersionStyles.Strict, out var read) ? read : null;

        public static SemVersion GetNext(SemVersion version) => version.WithPatch(version.Patch + 1);

        /// <summary>Raises the version in the manifest, and keeps the complete manifest of the version that was.</summary>
        /// <param name="manifest">The manifest one writes. Everything but its version stays as it is.</param>
        /// <param name="complete">The complete manifest of the version, as it is in the databases.</param>
        /// <returns>The new version.</returns>
        /// <exception cref="InvalidDataException">The manifest has no version. Nothing is written then.</exception>
        public static SemVersion Begin(string folder, string manifest, string complete, SemVersion version)
        {
            var next = GetNext(version);
            ManifestText.ReplaceVersion(File.ReadAllText(manifest), next.ToString());

            // The kept file comes first, and whole. If it stops here, one runs it again, and the version is raised then.
            var kept = GetKeptFile(folder, version.ToString());
            Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
            var unfinished = $"{kept}.{Environment.ProcessId}.tmp";
            File.Copy(complete, unfinished, overwrite: true);
            File.Move(unfinished, kept);

            ManifestText.SetVersion(manifest, next.ToString());
            return next;
        }
    }
}
