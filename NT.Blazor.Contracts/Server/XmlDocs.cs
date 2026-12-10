using Microsoft.CodeAnalysis.Text;
using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace NT.Blazor.Contracts.Generator;

/// <summary>
///     Reads XML doc comments, either from source symbols or from a referenced project's documentation file.
/// </summary>
internal static class XmlDocs {
    private const char _paragraphBreak = '\u0001';

    private static readonly Regex _paragraphs = new($@" ?{_paragraphBreak}[ {_paragraphBreak}]*");
    private static readonly Regex _whitespace = new(@"\s+");

    /// <summary>
    ///     Parses one member's docs ( <c>&lt;member&gt;&lt;summary&gt;...</c>); null when there are none or they're malformed.
    /// </summary>
    public static XElement? Load(string? xml) {
        if (string.IsNullOrWhiteSpace(xml)) {
            return null;
        }

        try {
            return XElement.Parse(xml);
        }
        catch (XmlException) {
            return null;
        }
    }

    /// <summary>
    ///     The method entries of a compiler-generated documentation file ( <c>&lt;doc&gt;&lt;members&gt;...</c>).
    /// </summary>
    public static EquatableArray<DocMember> ReadMembers(SourceText? text) {
        if (text is null) {
            return EquatableArray<DocMember>.Empty;
        }

        try {
            var members = XDocument.Parse(text.ToString()).Root is { Name.LocalName: "doc" } root
                ? root.Element("members")?.Elements("member")
                    .Select(m => new DocMember((string?)m.Attribute("name") ?? "", m.ToString(SaveOptions.DisableFormatting)))
                    .Where(m => m.Id.StartsWith("M:", StringComparison.Ordinal))
                    .ToArray()
                : null;
            return new EquatableArray<DocMember>(members ?? []);
        }
        catch (XmlException) {
            return EquatableArray<DocMember>.Empty;
        }
    }

    /// <summary>
    ///     Plain text for OpenAPI: references become their short names, <c>&lt;para&gt;</c> becomes a blank line, and all other whitespace collapses to single spaces. Null when empty.
    /// </summary>
    public static string? Text(XElement? element) {
        if (element is null) {
            return null;
        }

        var builder = new StringBuilder();
        foreach (var node in element.Nodes()) {
            Append(builder, node);
        }

        var text = _paragraphs.Replace(_whitespace.Replace(builder.ToString(), " "), "\n\n").Trim(' ', '\n', _paragraphBreak);
        return text.Length == 0 ? null : text;
    }

    private static void Append(StringBuilder builder, XNode node) {
        if (node is XText text) {
            builder.Append(text.Value);
            return;
        }
        if (node is not XElement element) {
            return;
        }

        switch (element.Name.LocalName) {
            case "para":
                builder.Append(_paragraphBreak);
                foreach (var child in element.Nodes()) {
                    Append(builder, child);
                }

                builder.Append(_paragraphBreak);
                return;

            case "see" or "seealso" when !element.Nodes().Any():
                builder.Append(ShortName((string?)element.Attribute("cref")) ?? (string?)element.Attribute("langword") ?? (string?)element.Attribute("href"));
                return;

            case "paramref" or "typeparamref":
                builder.Append((string?)element.Attribute("name"));
                return;

            default:
                foreach (var child in element.Nodes()) {
                    Append(builder, child);
                }

                return;
        }
    }

    /// <summary>
    ///     <c>M:Ns.Type.Method(System.Int32)</c> → <c>Method</c>, <c>T:Ns.List`1</c> → <c>List</c>.
    /// </summary>
    private static string? ShortName(string? cref) {
        if (cref is null) {
            return null;
        }

        var name = cref.Length > 2 && cref[1] == ':' ? cref.Substring(2) : cref;
        var parameters = name.IndexOf('(');
        if (parameters >= 0) {
            name = name.Substring(0, parameters);
        }

        name = name.Substring(name.LastIndexOf('.') + 1);
        var arity = name.IndexOf('`');
        return arity >= 0 ? name.Substring(0, arity) : name;
    }
}