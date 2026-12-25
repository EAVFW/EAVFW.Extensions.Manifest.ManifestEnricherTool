using System;
using System.Collections.Generic;
using System.Linq;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.DataSources
{
    /// <summary>
    /// The values for the <c>$(Name)</c> places in a script. The ones about the first administrator are written the way
    /// the script expects them between quotes; the rest are put in as they are.
    /// </summary>
    public class ScriptValues(IReadOnlyDictionary<string, string> values)
    {
        private readonly KeyValuePair<string, string>[] _values =
            values.Select(value => KeyValuePair.Create(value.Key, Write(value.Key, value.Value))).ToArray();

        public string InsertInto(string script) =>
            _values.Aggregate(script, (text, value) => text.Replace($"$({value.Key})", value.Value));

        private static string Write(string name, string value) => name switch
        {
            "UserGuid" or "SystemAdminSecurityGroupId" => WriteId(name, value),
            "UserName" or "UserEmail" or "UserPrincipalName" => value.Replace("'", "''"),
            _ => value,
        };

        /// <summary>SQLite keeps ids as text in upper case.</summary>
        private static string WriteId(string name, string value) => Guid.TryParse(value, out var id)
            ? id.ToString().ToUpperInvariant()
            : throw new ArgumentException($"The value of {name} must be a guid, but it is '{value}'.");
    }
}
