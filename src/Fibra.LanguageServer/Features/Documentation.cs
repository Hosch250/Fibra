using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Fibra.LanguageServer.Features;

/// <summary>Reads XML comments, and writes them as Markdown.</summary>
internal static class Documentation
{
    public static string? SummaryOf(ISymbol symbol) => TextOf(Read(symbol)?.Element("summary"));

    /// <param name="symbol">What has the comment.</param>
    public static string? ParameterOf(ISymbol symbol, string name) =>
        TextOf(Read(symbol)?.Elements("param").FirstOrDefault(p => p.Attribute("name")?.Value == name));

    private static XElement? Read(ISymbol symbol)
    {
        if (symbol.GetDocumentationCommentXml() is not { Length: > 0 } xml) return null;
        try { return XElement.Parse(xml); }
        catch (System.Xml.XmlException) { return null; }
    }

    private static string? TextOf(XElement? element)
    {
        if (element is null) return null;
        // Its line breaks are those of the source.
        var text = string.Join(" ", PlainText(element).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text == "" ? null : Markdown.Escape(text);
    }

    private static string PlainText(XElement element) => string.Concat(element.Nodes().Select(node => node switch
    {
        XText text => text.Value,
        XElement { IsEmpty: true } reference => NameIn(reference),
        XElement nested => PlainText(nested) + (nested.Name.LocalName is "para" ? " " : ""),
        _ => "",
    }));

    /// <summary>What &lt;see cref="M:System.String.Trim(System.Char)"/&gt; and the like refer to, as "Trim".</summary>
    private static string NameIn(XElement reference)
    {
        if (reference.Attribute("cref")?.Value is not { } cref) return (reference.Attribute("langword") ?? reference.Attribute("name"))?.Value ?? " ";
        var name = cref.Split('(')[0].Split('`')[0];
        return name[(name.LastIndexOfAny(['.', ':']) + 1)..];
    }
}
