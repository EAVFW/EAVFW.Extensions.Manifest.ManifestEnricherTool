using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace EAVFW.Extensions.Manifest.ManifestEnricherTool.Lint;

/// <summary>
/// Reads the expressions the browser works out, such as <c>@equal(formvalue('stage'), 3)</c>, by the same rules as it does.
/// </summary>
public sealed partial class BrowserExpression
{
    /// <summary>The functions that are there without anybody adding them. Capital and small letters count.</summary>
    public static readonly string[] BuiltIn =
    [
        "formvalue", "record", "year",
        "if", "and", "or", "not", "bool", "equal", "equals", "greater", "greaterOrEquals", "less", "lessOrEquals",
        "add", "sub", "mul", "div", "mod", "int", "float", "min", "max", "rand",
        "concat", "toLower", "toUpper", "trim", "string", "startsWith", "endsWith", "indexOf", "lastIndexOf", "replace", "split",
        "substring", "formatNumber", "guid",
        "length", "empty", "contains", "first", "last", "skip", "take", "join", "union", "intersection", "array", "createArray", "range",
        "base64", "base64ToString", "base64ToBinary", "binary", "dataUri", "dataUriToBinary", "btoa",
    ];

    private readonly string _text;
    private readonly List<string> _functions = [];
    private int _position;

    private BrowserExpression(string text) => _text = text;

    [GeneratedRegex(@"^@[a-z][a-z0-9]*\(", RegexOptions.IgnoreCase)]
    private static partial Regex Whole();

    [GeneratedRegex(@"(^|[^@])(@@)*@\{")]
    private static partial Regex Within();

    [GeneratedRegex(@"\G[a-z][a-z0-9]*", RegexOptions.IgnoreCase)]
    private static partial Regex FunctionName();

    [GeneratedRegex(@"\G(?:'(?:[^']|'')*'|[-+]?\d+(\.\d+)?|(true|false|null)\b(?!\())")]
    private static partial Regex Literal();

    [GeneratedRegex(@"\G[^\[\]{}()@,.?\s]+")]
    private static partial Regex Member();

    [GeneratedRegex(@"\G\s+")]
    private static partial Regex Space();

    public static bool IsExpression(string text) => text != null && (Whole().IsMatch(text) || Within().IsMatch(text));

    /// <returns>The functions it calls, or null when it cannot be read.</returns>
    public static IReadOnlyList<string> ReadFunctions(string text)
    {
        var expression = new BrowserExpression(text);
        return (Whole().IsMatch(text) ? expression.ReadWhole() : expression.ReadText()) ? expression._functions : null;
    }

    private bool ReadWhole() => Skip("@") && ReadCall() && _position == _text.Length;

    private bool ReadText()
    {
        while (_position < _text.Length)
        {
            if (Skip("@{"))
            {
                if (!ReadCall() || !Skip("}"))
                    return false;
            }
            else if (!Skip("@@"))
            {
                _position++;
            }
        }

        return true;
    }

    private bool ReadCall()
    {
        var name = Read(FunctionName());
        if (name == null || !Skip("("))
            return false;

        _functions.Add(name);
        Read(Space());
        for (var isFirst = true; !Skip(")"); isFirst = false)
        {
            if (!isFirst && !Skip(",") || !ReadArgument())
                return false;
        }

        return ReadMembers();
    }

    private bool ReadArgument()
    {
        Read(Space());
        var isRead = Read(Literal()) != null || ReadCall();
        Read(Space());
        return isRead;
    }

    private bool ReadMembers()
    {
        while (true)
        {
            if (_position + 1 < _text.Length && _text[_position] == '?' && (_text[_position + 1] is '.' or '['))
                _position++;

            if (Skip("."))
            {
                if (Read(Member()) == null)
                    return false;
            }
            else if (!Skip("["))
            {
                return true;
            }
            else if (!ReadArgument() || !Skip("]"))
            {
                return false;
            }
        }
    }

    private bool Skip(string expected)
    {
        if (string.CompareOrdinal(_text, _position, expected, 0, expected.Length) != 0)
            return false;

        _position += expected.Length;
        return true;
    }

    private string Read(Regex pattern)
    {
        var found = pattern.Match(_text, _position);
        if (!found.Success)
            return null;

        _position += found.Length;
        return found.Value;
    }
}
