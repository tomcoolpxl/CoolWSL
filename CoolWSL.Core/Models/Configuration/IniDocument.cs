using System.Text;

namespace CoolWSL.Core.Models.Configuration;

public abstract class IniNode
{
    public int LineNumber { get; init; }
}

public sealed class IniBlankLine : IniNode
{
}

public sealed class IniComment : IniNode
{
    public required string Raw { get; init; }
}

public sealed class IniSection : IniNode
{
    public required string Name { get; init; }
    public required string RawHeader { get; init; }
    public IReadOnlyList<IniNode> Body { get; init; } = Array.Empty<IniNode>();

    public IniEntry? Entry(string key)
    {
        return Body.OfType<IniEntry>().FirstOrDefault(e => string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase));
    }

    public IniSection WithEntry(IniEntry entry)
    {
        var newBody = new List<IniNode>(Body);

        var index = newBody.FindIndex(n => n is IniEntry e && string.Equals(e.Key, entry.Key, StringComparison.OrdinalIgnoreCase));
        if (index >= 0)
        {
            var existing = (IniEntry)newBody[index];
            if (entry.InlineComment == null && existing.InlineComment != null)
            {
                entry = new IniEntry
                {
                    LineNumber = entry.LineNumber,
                    Key = entry.Key,
                    RawKey = entry.RawKey,
                    Value = entry.Value,
                    OriginalValue = entry.OriginalValue,
                    RawLine = entry.RawLine,
                    IsKnown = entry.IsKnown,
                    InlineComment = existing.InlineComment
                };
            }

            newBody[index] = entry;
        }
        else
        {
            int insertIndex = newBody.Count;
            while (insertIndex > 0 && newBody[insertIndex - 1] is IniBlankLine)
            {
                insertIndex--;
            }
            
            if (insertIndex > 0 && newBody[insertIndex - 1] is IniComment)
            {
                newBody.Insert(insertIndex, new IniBlankLine());
                insertIndex++;
            }
            
            newBody.Insert(insertIndex, entry);
        }

        return new IniSection
        {
            LineNumber = LineNumber,
            Name = Name,
            RawHeader = RawHeader,
            Body = newBody
        };
    }

    public IniSection WithoutEntry(string key)
    {
        var newBody = Body.Where(n => !(n is IniEntry e && string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase))).ToList();
        return new IniSection
        {
            LineNumber = LineNumber,
            Name = Name,
            RawHeader = RawHeader,
            Body = newBody
        };
    }
}

public sealed class IniEntry : IniNode
{
    public required string Key { get; init; }
    public required string RawKey { get; init; }
    public required string Value { get; init; }
    public required string OriginalValue { get; init; }
    public string? RawLine { get; init; }
    public string? InlineComment { get; init; }
    public bool IsKnown { get; set; }

    /// <summary>
    /// True for a new or changed entry: its <see cref="Value"/> is the literal value, which serialization quotes and escapes.
    /// Otherwise <see cref="Value"/> is the raw text from the file and <see cref="RawLine"/> is written back unchanged.
    /// </summary>
    internal bool IsEdited => string.IsNullOrEmpty(RawLine) || !string.Equals(Value, OriginalValue, StringComparison.Ordinal);

    public string EffectiveValue => IsEdited || !IniParser.TryReadValue(Value, out var value, out _, out _, out _) ? Value : value;
}

public sealed class IniMalformedLine : IniNode
{
    public required string Raw { get; init; }
    public required string Reason { get; init; }
}

public sealed class IniDocument
{
    public IReadOnlyList<IniNode> Nodes { get; }
    
    public IReadOnlyList<IniSection> Sections => Nodes.OfType<IniSection>().ToList();

    public IniDocument(IReadOnlyList<IniNode> nodes)
    {
        Nodes = nodes;
    }

    public IniSection? Section(string name)
    {
        return Sections.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Looks a key up the way WSL reads the file: a repeated [section] adds its keys to the same section,
    /// so this returns the first occurrence of the key across all sections with that name.
    /// </summary>
    public IniEntry? Entry(string sectionName, string key)
    {
        return Sections
            .Where(s => string.Equals(s.Name, sectionName, StringComparison.OrdinalIgnoreCase))
            .Select(s => s.Entry(key))
            .FirstOrDefault(e => e != null);
    }

    /// <summary>
    /// Sets a key: the occurrence <see cref="Entry(string, string)"/> finds is changed where it stands;
    /// a new key goes to the first section with that name, which is added when there is none.
    /// </summary>
    public IniDocument WithEntry(string sectionName, IniEntry entry)
    {
        var sectionIndexes = Nodes
            .Select((node, index) => (node, index))
            .Where(x => x.node is IniSection s && string.Equals(s.Name, sectionName, StringComparison.OrdinalIgnoreCase))
            .Select(x => x.index)
            .ToList();

        if (sectionIndexes.Count == 0)
        {
            return WithSection(new IniSection { Name = sectionName, RawHeader = $"[{sectionName}]" }.WithEntry(entry));
        }

        var targetIndex = sectionIndexes.FirstOrDefault(i => ((IniSection)Nodes[i]).Entry(entry.Key) != null, sectionIndexes[0]);
        var newNodes = new List<IniNode>(Nodes);
        newNodes[targetIndex] = ((IniSection)newNodes[targetIndex]).WithEntry(entry);
        return new IniDocument(newNodes);
    }

    /// <summary>
    /// Removes a key from every section with that name, so no later occurrence takes its place.
    /// </summary>
    public IniDocument WithoutEntry(string sectionName, string key)
    {
        return new IniDocument(Nodes
            .Select(node => node is IniSection s && string.Equals(s.Name, sectionName, StringComparison.OrdinalIgnoreCase)
                ? s.WithoutEntry(key)
                : node)
            .ToList());
    }

    public IniDocument WithSection(IniSection section)
    {
        var newNodes = new List<IniNode>(Nodes);
        var existingIndex = newNodes.FindIndex(n => n is IniSection s && string.Equals(s.Name, section.Name, StringComparison.OrdinalIgnoreCase));
        
        if (existingIndex >= 0)
        {
            newNodes[existingIndex] = section;
        }
        else
        {
            if (newNodes.Count > 0 && !(newNodes[^1] is IniBlankLine))
            {
                newNodes.Add(new IniBlankLine());
            }
            
            newNodes.Add(section);
        }

        return new IniDocument(newNodes);
    }

    public string Serialize()
    {
        var sb = new StringBuilder();
        foreach (var node in Nodes)
        {
            SerializeNode(sb, node);
        }
        return sb.ToString();
    }

    private void SerializeNode(StringBuilder sb, IniNode node)
    {
        switch (node)
        {
            case IniBlankLine:
                sb.Append('\n');
                break;
            case IniComment comment:
                sb.Append(comment.Raw).Append('\n');
                break;
            case IniMalformedLine malformed:
                sb.Append(malformed.Raw).Append('\n');
                break;
            case IniSection section:
                sb.Append(section.RawHeader).Append('\n');
                foreach (var child in section.Body)
                {
                    SerializeNode(sb, child);
                }
                break;
            case IniEntry entry:
                if (entry.IsEdited)
                {
                    sb.Append($"{entry.RawKey}={FormatValue(entry.Value)}{entry.InlineComment}\n");
                }
                else
                {
                    sb.Append(entry.RawLine).Append('\n');
                }
                break;
        }
    }

    private static string FormatValue(string value)
    {
        if (value.Contains(", ", StringComparison.Ordinal) ||
            value.IndexOfAny(new[] { '#', '"', '\\' }) >= 0 ||
            (value.Length > 0 && (char.IsWhiteSpace(value[0]) || char.IsWhiteSpace(value[^1]))))
        {
            return $"\"{value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";
        }

        return value;
    }
}
