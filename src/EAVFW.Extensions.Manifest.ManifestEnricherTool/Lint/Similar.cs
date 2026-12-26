using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>Finds the name somebody meant.</summary>
public static class Similar
{
    /// <returns>Null when nothing is close enough to be a good guess.</returns>
    public static string Find(IEnumerable<string> names, string wanted)
    {
        var plain = Simplify(wanted);
        return names
            .Where(name => name != null && name != wanted)
            .Select(name => (name, distance: GetDistance(Simplify(name), plain)))
            .Where(found => found.distance <= Math.Clamp(plain.Length / 3, 1, 3) && found.distance < plain.Length)
            .OrderBy(found => found.distance)
            .Select(found => found.name)
            .FirstOrDefault();
    }

    public static string Simplify(string name) =>
        new string([.. name.Where(char.IsLetterOrDigit)]).ToLowerInvariant();

    public static int GetDistance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var before = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var above = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), before + (a[i - 1] == b[j - 1] ? 0 : 1));
                before = above;
            }
        }

        return row[b.Length];
    }
}
