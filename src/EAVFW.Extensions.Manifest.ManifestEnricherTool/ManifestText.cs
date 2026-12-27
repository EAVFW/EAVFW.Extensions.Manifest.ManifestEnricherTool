using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool
{
    /// <summary>
    /// Changes a manifest without touching the rest of what somebody wrote.
    /// </summary>
    public static class ManifestText
    {
        /// <summary>Changes the version in the file. Comments, line endings and the encoding stay as they are.</summary>
        public static void SetVersion(string path, string version)
        {
            var (text, encoding) = Read(path);
            File.WriteAllText(path, ReplaceVersion(text, version), encoding);
        }

        /// <summary>Writes new JSON in the file, with the line endings and the encoding it has.</summary>
        public static void Overwrite(string path, string json)
        {
            var (text, encoding) = Read(path);
            var newLine = text.Contains("\r\n") ? "\r\n" : "\n";
            File.WriteAllText(path, json.ReplaceLineEndings(newLine), encoding);
        }

        public static bool HasComments(string text)
        {
            using var reader = new JsonTextReader(new StringReader(text));

            while (reader.Read())
            {
                if (reader.TokenType == JsonToken.Comment)
                    return true;
            }

            return false;
        }

        public static string ReplaceVersion(string text, string version)
        {
            using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };

            while (reader.Read())
            {
                if (reader.Depth != 1 || reader.TokenType != JsonToken.PropertyName || (string)reader.Value != "version")
                    continue;

                do reader.Read();
                while (reader.TokenType == JsonToken.Comment);

                if (reader.TokenType != JsonToken.String)
                    break;

                // The reader stands right after the quote that ends the value.
                var end = FindLine(text, reader.LineNumber) + reader.LinePosition - 1;
                var start = text.LastIndexOf(text[end], end - 1) + 1;
                return string.Concat(text.AsSpan(0, start), version, text.AsSpan(end));
            }

            throw new InvalidDataException("The manifest has no version. Write one at the top, such as \"version\": \"1.0.0\".");
        }

        private static int FindLine(string text, int number)
        {
            var start = 0;

            for (var line = 1; line < number; line++)
            {
                start = text.AsSpan(start).IndexOfAny('\r', '\n') + start;
                start += text.AsSpan(start).StartsWith("\r\n") ? 2 : 1;
            }

            return start;
        }

        private static (string Text, Encoding Encoding) Read(string path)
        {
            using var reader = new StreamReader(path, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                detectEncodingFromByteOrderMarks: true);

            return (reader.ReadToEnd(), reader.CurrentEncoding);
        }
    }
}
