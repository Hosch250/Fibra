using System.Text;
using Fibra.Browser;

namespace Fibra.Testing.Pages;

/// <summary>navigator.clipboard. Each test screen has its own, which never asks for permission.</summary>
internal sealed class PageClipboard() : PageObject("navigator.clipboard")
{
    private const string PlainText = "text/plain";
    private IJsObject _items = new PageList([]);

    protected override object? Invoke(string method, object?[] arguments)
    {
        switch (method)
        {
            case "read": return _items;
            case "write": _items = (IJsObject)arguments[0]!; return null;
            case "readText":
                var texts = Js.Items(_items).Cast<PageClipboardItem>().Select(item => item.Find(PlainText)).OfType<PageBlob>();
                return string.Concat(texts.Select(blob => Encoding.UTF8.GetString(blob.Content)));
            case "writeText":
                var text = new PageBlob(Encoding.UTF8.GetBytes(Js.String(arguments[0])), PlainText);
                _items = new PageList([new PageClipboardItem(new("object") { [PlainText] = text })]);
                return null;
            default: return base.Invoke(method, arguments);
        }
    }
}

/// <param name="formats">A blob for each type.</param>
internal sealed class PageClipboardItem(PageObject formats) : PageObject("ClipboardItem")
{
    public PageBlob? Find(string type) => formats.Get(type) as PageBlob;

    public override object? Get(string property) => property == "types" ? new PageList(formats.Properties.Keys) : base.Get(property);

    protected override object? Invoke(string method, object?[] arguments)
    {
        if (method != "getType") return base.Invoke(method, arguments);
        var type = Js.String(arguments[0]);
        return Find(type) ?? throw new InvalidOperationException($"The clipboard item has no {type}.");
    }
}
