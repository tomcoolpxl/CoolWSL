using System.Text;
using System.Text.RegularExpressions;

namespace CoolWSL.Core.Models.Configuration;

public static class IniParser
{
    // WSL reads a letter right after '[', then letters and digits, and ']' right after the name.
    private static readonly Regex SectionRegex = new(@"^\s*\[([a-zA-Z][a-zA-Z0-9]*)\]\s*(?:#.*)?$", RegexOptions.Compiled);
    private static readonly Regex EntryRegex = new(@"^([^=]+?)=(.*)$", RegexOptions.Compiled);

    public static IniDocument Parse(string content)
    {
        var lines = content.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
        var nodes = new List<IniNode>();
        List<IniNode>? currentSectionBody = null;
        IniSection? currentSection = null;

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];

            if (i == lines.Length - 1 && line == "")
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                var blank = new IniBlankLine { LineNumber = i + 1 };
                if (currentSectionBody != null) currentSectionBody.Add(blank);
                else nodes.Add(blank);
                continue;
            }

            char firstChar = line.TrimStart()[0];
            if (firstChar == '#')
            {
                var comment = new IniComment { LineNumber = i + 1, Raw = line };
                if (currentSectionBody != null) currentSectionBody.Add(comment);
                else nodes.Add(comment);
                continue;
            }

            if (firstChar == ';')
            {
                var semicolon = new IniMalformedLine { LineNumber = i + 1, Raw = line, Reason = "WSL does not treat ';' as a comment and will reject this line" };
                if (currentSectionBody != null) currentSectionBody.Add(semicolon);
                else nodes.Add(semicolon);
                continue;
            }

            var sectionMatch = SectionRegex.Match(line);
            if (sectionMatch.Success)
            {
                if (currentSection != null)
                {
                    nodes.Add(new IniSection
                    {
                        LineNumber = currentSection.LineNumber,
                        Name = currentSection.Name,
                        RawHeader = currentSection.RawHeader,
                        Body = currentSectionBody!
                    });
                }

                currentSectionBody = new List<IniNode>();
                currentSection = new IniSection
                {
                    LineNumber = i + 1,
                    Name = sectionMatch.Groups[1].Value.ToLowerInvariant(),
                    RawHeader = line,
                    Body = currentSectionBody
                };
                continue;
            }

            if (firstChar == '[')
            {
                // WSL skips such a line, so the settings below it belong to the section above it.
                var header = new IniMalformedLine { LineNumber = i + 1, Raw = line, Reason = "WSL only accepts a section header such as [boot], with letters and digits and no spaces inside the brackets" };
                if (currentSectionBody != null) currentSectionBody.Add(header);
                else nodes.Add(header);
                continue;
            }

            var entryMatch = EntryRegex.Match(line);
            if (entryMatch.Success)
            {
                int lineNumber = i + 1;
                string rawKey = entryMatch.Groups[1].Value;
                string rawValue = entryMatch.Groups[2].Value;
                string? error;
                int commentIndex;
                bool continues;

                while (!TryReadValue(rawValue, out _, out commentIndex, out continues, out error) || continues)
                {
                    if (error != null || i + 1 >= lines.Length || (i + 1 == lines.Length - 1 && lines[i + 1] == ""))
                    {
                        break;
                    }

                    i++;
                    line += "\n" + lines[i];
                    rawValue += "\n" + lines[i];
                }

                if (error != null)
                {
                    var invalid = new IniMalformedLine { LineNumber = lineNumber, Raw = line, Reason = error };
                    if (currentSectionBody != null) currentSectionBody.Add(invalid);
                    else nodes.Add(invalid);
                    continue;
                }

                string valuePart = commentIndex >= 0 ? rawValue[..commentIndex] : rawValue;
                string value = valuePart.Trim();

                var entry = new IniEntry
                {
                    LineNumber = lineNumber,
                    Key = rawKey.Trim().ToLowerInvariant(),
                    RawKey = rawKey,
                    Value = value,
                    OriginalValue = value,
                    RawLine = line,
                    InlineComment = commentIndex >= 0 ? valuePart[valuePart.TrimEnd().Length..] + rawValue[commentIndex..] : null
                };

                if (currentSectionBody != null) currentSectionBody.Add(entry);
                else nodes.Add(new IniMalformedLine { LineNumber = lineNumber, Raw = line, Reason = "Entry outside of section" });
                continue;
            }

            var malformed = new IniMalformedLine { LineNumber = i + 1, Raw = line, Reason = "Expected key=value or [section]" };
            if (currentSectionBody != null) currentSectionBody.Add(malformed);
            else nodes.Add(malformed);
        }

        if (currentSection != null)
        {
            nodes.Add(new IniSection
            {
                LineNumber = currentSection.LineNumber,
                Name = currentSection.Name,
                RawHeader = currentSection.RawHeader,
                Body = currentSectionBody!
            });
        }

        return new IniDocument(nodes);
    }

    /// <summary>True for a section header that WSL accepts, such as [boot].</summary>
    public static bool IsSectionHeader(string line) => SectionRegex.IsMatch(line);

    /// <summary>Reads a boolean the way WSL does: true, false, 1 or 0. Returns null for a value WSL rejects.</summary>
    public static bool? ParseBoolean(string? value)
        => value?.ToLowerInvariant() switch
        {
            "true" or "1" => true,
            "false" or "0" => false,
            _ => null,
        };

    /// <summary>
    /// Reads the text after '=' the way WSL's config parser does: double quotes toggle quoting and are removed,
    /// the escapes \\ \" \b \n \t and backslash-newline continuation are decoded, an unquoted '#' starts an
    /// inline comment, and unquoted trailing spaces are dropped.
    /// </summary>
    /// <param name="text">The raw text after '='.</param>
    /// <param name="value">The value WSL reads.</param>
    /// <param name="commentIndex">Index in <paramref name="text"/> of the '#' that starts an inline comment, or -1.</param>
    /// <param name="continues">True when the text ends with a backslash, so the value continues on the next line.</param>
    /// <param name="error">Why WSL rejects the line, or null.</param>
    public static bool TryReadValue(string text, out string value, out int commentIndex, out bool continues, out string? error)
    {
        var builder = new StringBuilder(text.Length);
        var length = 0;
        var inQuote = false;
        var index = 0;
        commentIndex = -1;
        continues = false;
        error = null;

        while (index < text.Length && text[index] is ' ' or '\t')
        {
            index++;
        }

        for (; index < text.Length; index++)
        {
            var character = text[index];
            if (character == '"')
            {
                inQuote = !inQuote;
                length = builder.Length;
                continue;
            }

            if (character == '\\')
            {
                if (index + 1 >= text.Length)
                {
                    continues = true;
                    break;
                }

                index++;
                switch (text[index])
                {
                    case '\\':
                    case '"':
                        builder.Append(text[index]);
                        break;
                    case 'b':
                        builder.Append('\b');
                        break;
                    case 'n':
                        builder.Append('\n');
                        break;
                    case 't':
                        builder.Append('\t');
                        break;
                    case '\n':
                        break;
                    default:
                        error = $"Invalid escape sequence '\\{text[index]}'";
                        value = string.Empty;
                        return false;
                }

                length = builder.Length;
                continue;
            }

            if (character == '#' && !inQuote)
            {
                commentIndex = index;
                break;
            }

            builder.Append(character);
            if (inQuote || character is not (' ' or '\t'))
            {
                length = builder.Length;
            }
        }

        if (inQuote && !continues)
        {
            error = "Missing closing '\"'";
            value = string.Empty;
            return false;
        }

        value = builder.ToString(0, length);
        return true;
    }
}
