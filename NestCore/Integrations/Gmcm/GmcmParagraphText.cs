using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Mikew.NestCore.Integrations.Gmcm;

/// <summary>Only forward validated supported style tags; malformed markup becomes literal text.</summary>
internal static class GmcmParagraphText
{
    private const int MaxText = 16_384;
    private static readonly HashSet<string> ColorNames = typeof(Microsoft.Xna.Framework.Color)
        .GetMembers(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
        .Where(member => member is System.Reflection.PropertyInfo or System.Reflection.FieldInfo)
        .Select(member => member.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
    private static string Bound(string value) => value.Length <= MaxText ? value : value[..MaxText] + "…";

    public static string Format(string? value, bool styled, bool providerSupportsStyle)
    {
        var text = Bound(value ?? "");
        if (!styled) return text;
        try
        {
            using var reader = XmlReader.Create(new StringReader("<root>" + text + "</root>"),
                new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 65_536 });
            var root = XElement.Load(reader, LoadOptions.PreserveWhitespace);
            var result = new StringBuilder();
            foreach (var node in root.Nodes()) Append(node, result, providerSupportsStyle);
            return result.ToString();
        }
        catch (XmlException)
        {
            return providerSupportsStyle ? Escape(text.Replace('\r', ' ').Replace('\n', ' ')) : text;
        }
    }

    private static string Escape(string value)
    {
        var clean = new StringBuilder();
        foreach (var rune in value.EnumerateRunes())
            clean.Append(rune.Value is 9 or 10 or 13 || rune.Value is >= 32 and <= 0xfffd
                || rune.Value >= 0x10000 ? rune.ToString() : "�");
        return clean.ToString().Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }

    private static void Append(XNode node, StringBuilder result, bool styled, int depth = 0)
    {
        if (node is XText text)
        {
            result.Append(styled ? Escape(text.Value.Replace('\r', ' ').Replace('\n', ' ')) : text.Value);
            return;
        }
        if (node is not XElement element) return;
        if (depth >= 64)
        {
            foreach (var child in element.DescendantNodes().OfType<XText>()) Append(child, result, styled, depth);
            return;
        }
        var tag = element.Name.Namespace == XNamespace.None ? element.Name.LocalName : "";
        if (tag == "br")
        {
            result.Append(styled ? " " : "\n");
            return;
        }
        string? opening = null;
        if (styled && tag == "b") opening = "<b>";
        if (styled && tag == "color")
        {
            var name = (string?)element.Attribute("name");
            if (name is not null && name.Length <= 32 && ColorNames.Contains(name) && name.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z'))
                opening = $"<color name=\"{name}\">";
            else
            {
                var attributes = new[] { "r", "g", "b" };
                if (attributes.Any(a => element.Attribute(a) is not null))
                    opening = "<color " + string.Join(" ", attributes.Select(a =>
                        $"{a}=\"{(byte.TryParse((string?)element.Attribute(a), out var v) ? v : 0)}\"")) + ">";
            }
        }
        if (opening is not null) result.Append(opening);
        foreach (var child in element.Nodes()) Append(child, result, styled, depth + 1);
        if (opening is not null) result.Append("</").Append(tag).Append('>');
    }

    /// <summary>Wrap text for a measured column, including very long words and explicit line breaks.</summary>
    public static string Wrap(string text, int width, Func<string, float> measure)
    {
        width = Math.Max(1, width);
        var lines = new List<string>();
        foreach (var paragraph in Bound(text).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = "";
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (measure(candidate) <= width) { line = candidate; continue; }
                if (line.Length > 0) { lines.Add(line); line = ""; }
                foreach (var rune in word.EnumerateRunes())
                {
                    var next = line + rune;
                    if (line.Length > 0 && measure(next) > width) { lines.Add(line); line = ""; }
                    line += rune;
                }
            }
            lines.Add(line);
        }
        return string.Join("\n", lines.Count > 256 ? lines.Take(255).Append("…") : lines);
    }
}
