using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace Fibra.Testing.Pages;

/// <summary>Reads HTML from dangerouslySetInnerHTML as a browser does. Scripts in it don't run there either.</summary>
internal static partial class HtmlReader
{
    private const string Svg = "http://www.w3.org/2000/svg";

    /// <param name="parent">Where it goes. A table reads the same HTML in another way than a div.</param>
    public static List<PageNode> Read(string html, PageNode parent)
    {
        var document = new HtmlParser().ParseDocument("");
        var context = parent.IsSvg ? document.CreateElement(Svg, parent.Tag) : document.CreateElement(parent.Tag);
        context.InnerHtml = html;
        return Convert(context);
    }

    private static List<PageNode> Convert(IElement parent) => [.. parent.ChildNodes.Select(Convert).OfType<PageNode>()];

    /// <summary>Null for comments.</summary>
    private static PageNode? Convert(INode node) => node switch
    {
        IText text => new("") { Text = text.Data },
        IElement element => Convert(element, new(element.LocalName) { IsSvg = element.NamespaceUri == Svg }),
        _ => null,
    };

    private static PageNode Convert(IElement element, PageNode node)
    {
        foreach (var attribute in element.Attributes) SetAttribute(node, attribute.Name, attribute.Value);
        if (node.Tag == "textarea") node.SetDefaultValue(element.TextContent, shows: true);
        else foreach (var child in Convert(element)) node.Insert(child, null);
        return node;
    }

    private static void SetAttribute(PageNode node, string name, string value)
    {
        if (name == "style")
        {
            foreach (Match style in Style().Matches(value)) node.SetStyle(StyleName(style.Groups["name"].Value), style.Groups["value"].Value.Trim());
        }
        else if (name == "checked" && node.Tag == "input") node.SetDefaultChecked(true, shows: true);
        else if (name == "selected" && node.Tag == "option") node.IsDefaultSelected = true;
        else node.Attributes[name] = value;
    }

    /// <summary>Only variables have upper and lower case.</summary>
    private static string StyleName(string name) => name.StartsWith("--", StringComparison.Ordinal) ? name : name.ToLowerInvariant();

    /// <summary>A value can have a ";" in quotes or brackets, such as in the address of an image.</summary>
    [GeneratedRegex("""(?<name>[\w-]+)\s*:(?<value>(?:"[^"]*"|'[^']*'|\([^)]*\)|[^;"'(])+)""")]
    private static partial Regex Style();
}
