namespace Fibra.Browser;

/// <summary>The rest is generated.</summary>
public sealed partial class Clipboard
{
    /// <summary>Replaces what the clipboard has. Browsers only allow it right after a click or a key.</summary>
    public Task Write(params IEnumerable<ClipboardItem> items) => Handle.CallAsync("write", Js.Array(items));
}

/// <summary>One thing on the clipboard, in one or more formats, such as formatted text and the same as plain text.</summary>
public sealed partial class ClipboardItem
{
    /// <summary>
    /// The formats come from the types of the blobs, which must differ. All browsers know "text/plain", "text/html" and
    /// "image/png".
    /// </summary>
    public static ClipboardItem Create(params IEnumerable<Blob> formats) =>
        new(Js.New("ClipboardItem", Js.Object([.. formats.Select(blob => (blob.Type, (object?)blob))])));

    /// <summary>The content in one of the Types. Throws when it isn't there in that format.</summary>
    public async Task<Blob> GetBlob(string type) => Js.Wrap<Blob>(await Handle.CallAsync("getType", type));
}
