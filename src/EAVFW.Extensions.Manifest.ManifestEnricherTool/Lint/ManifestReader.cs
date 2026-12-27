using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>
/// Reads a manifest file as the generation does, with comments, and remembers where everything is written.
/// </summary>
public sealed partial class ManifestReader
{
    private readonly string _file;
    private readonly string[] _lines;
    private readonly List<LintFinding> _findings = [];

    private ManifestReader(string file, string text)
    {
        _file = file;
        _lines = EndOfLine().Split(text);
    }

    public static (ManifestNode Root, IReadOnlyList<LintFinding> Findings) Read(string file) =>
        Parse(file, File.ReadAllText(file));

    /// <returns>No root when the text cannot be read. The findings then say why.</returns>
    public static (ManifestNode Root, IReadOnlyList<LintFinding> Findings) Parse(string file, string text)
    {
        var reader = new ManifestReader(file, text);
        return (reader.ReadAll(text), reader._findings);
    }

    private ManifestNode ReadAll(string text)
    {
        using var json = new JsonTextReader(new StringReader(text))
        {
            DateParseHandling = DateParseHandling.None,
            FloatParseHandling = FloatParseHandling.Decimal,
        };

        try
        {
            if (!Next(json))
                return Break(1, 1, "the file is empty");

            var root = ReadNode(json, null, "");
            if (!root.IsObject)
                return Break(1, 1, "a manifest is an object");

            // More text after the end is a mistake, and reading on finds it.
            Next(json);
            return root;
        }
        catch (JsonReaderException exception)
        {
            return Break(exception.LineNumber, exception.LinePosition, Clean(exception.Message));
        }
    }

    private ManifestNode Break(int line, int column, string reason)
    {
        _findings.Clear();
        _findings.Add(new LintFinding(BrokenJson.RuleCode, LintSeverity.Error,
            new SourcePosition(_file, Math.Max(line, 1), Math.Max(column, 1)), "",
            $"the file cannot be read as JSON: {reason}. Nothing else is checked until it can.",
            "Look at this place and just before it, for a comma, a quote or a bracket that is missing or left over."));
        return null;
    }

    private static string Clean(string message)
    {
        message = PlaceInMessage().Replace(message, "").Trim().TrimEnd('.');
        return message.Length == 0 ? "something is missing" : char.ToLowerInvariant(message[0]) + message[1..];
    }

    [GeneratedRegex(@"\s*Path '.*?',? line \d+, position \d+\.?\s*$", RegexOptions.Singleline)]
    private static partial Regex PlaceInMessage();

    /// <summary>The same ends of lines as the JSON reader counts.</summary>
    [GeneratedRegex(@"\r\n|\r|\n")]
    private static partial Regex EndOfLine();

    private static bool Next(JsonTextReader json)
    {
        while (json.Read())
        {
            if (json.TokenType != JsonToken.Comment)
                return true;
        }

        return false;
    }

    private static void Expect(JsonTextReader json)
    {
        if (!Next(json))
            throw new JsonReaderException("the file ends too early", json.Path, json.LineNumber, json.LinePosition, null);
    }

    private ManifestNode ReadNode(JsonTextReader json, SourcePosition name, string path)
    {
        switch (json.TokenType)
        {
            case JsonToken.StartObject:
                var node = new ManifestNode { Kind = ManifestNodeKind.Object, Position = name ?? Here(json, 1) };
                for (Expect(json); json.TokenType != JsonToken.EndObject; Expect(json))
                {
                    var key = (string)json.Value;
                    var position = FindText(json);
                    var place = path.Length == 0 ? key : $"{path}/{key}";
                    Expect(json);
                    var member = new ManifestMember(key, ReadNode(json, position, place), position);

                    // The last one counts, as in the generation.
                    var earlier = node.Members.FindIndex(other => other.Name == key);
                    if (earlier < 0)
                    {
                        node.Members.Add(member);
                        continue;
                    }

                    _findings.Add(KeyWrittenTwice.Describe(position, place, key, node.Members[earlier].Position));
                    node.Members[earlier] = member;
                }

                return node;

            case JsonToken.StartArray:
                var list = new ManifestNode { Kind = ManifestNodeKind.List, Position = name ?? Here(json, 1) };
                for (Expect(json); json.TokenType != JsonToken.EndArray; Expect(json))
                    list.Items.Add(ReadNode(json, null, path));

                return list;

            case JsonToken.String:
                return new ManifestNode { Value = json.Value, Position = FindText(json) };

            default:
                return new ManifestNode { Value = json.Value, Position = Here(json, json.Value == null ? 4 : FindLength(json)) };
        }
    }

    /// <summary>The reader stands behind what it has read.</summary>
    private SourcePosition Here(JsonTextReader json, int length) =>
        new(_file, json.LineNumber, Math.Max(1, json.LinePosition - length + 1));

    private int FindLength(JsonTextReader json)
    {
        var (line, end) = LineUpTo(json);
        var start = end;
        while (start > 0 && (char.IsLetterOrDigit(line[start - 1]) || line[start - 1] is '.' or '-' or '+'))
            start--;
        return Math.Max(end - start, 1);
    }

    /// <summary>Goes back from the reader to the quote the text begins with.</summary>
    private SourcePosition FindText(JsonTextReader json)
    {
        var (line, read) = LineUpTo(json);
        var end = read == 0 ? -1 : line.LastIndexOfAny(['"', '\''], read - 1);
        for (var start = end - 1; start >= 0; start--)
        {
            if (line[start] == line[end] && !IsEscaped(line, start))
                return new SourcePosition(_file, json.LineNumber, start + 1);
        }

        return new SourcePosition(_file, json.LineNumber, 1);
    }

    private static bool IsEscaped(string line, int index)
    {
        var start = index;
        while (start > 0 && line[start - 1] == '\\')
            start--;
        return (index - start) % 2 == 1;
    }

    /// <summary>The line and how much of it is read. It is not cut, as a whole manifest may stand in one line.</summary>
    private (string Line, int Read) LineUpTo(JsonTextReader json)
    {
        var line = _lines[Math.Clamp(json.LineNumber - 1, 0, _lines.Length - 1)];
        return (line, Math.Clamp(json.LinePosition, 0, line.Length));
    }
}
