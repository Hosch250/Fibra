using Fibra.Browser;

namespace Fibra.Testing.Pages;

/// <summary>What handlers may do with the data of a drag.</summary>
internal enum DataAccess
{
    /// <summary>Only see its types. Browsers don't show a page what's dragged over it.</summary>
    None,
    /// <summary>In "drop".</summary>
    Read,
    /// <summary>In "dragstart".</summary>
    Write,
}

/// <summary>event.dataTransfer. All events of a drag share it.</summary>
internal sealed class PageDataTransfer(IReadOnlyList<PageBlob> files) : PageObject("dataTransfer")
{
    private const string None = "none", Any = "uninitialized";

    private readonly OrderedDictionary<string, string> _data = [];
    private string _allowed = Any;

    /// <summary>What the handlers of the current event may do. After the event, nothing.</summary>
    public DataAccess Access { get; set; }
    /// <summary>What a drop would do now, such as "move". Null when it isn't possible.</summary>
    public string? Effect => IsAllowed(_effect) ? _effect : null;
    private string _effect = None;

    /// <summary>What the browser suggests before each "dragenter" and "dragover".</summary>
    public void SuggestEffect() => _effect = _allowed switch
    {
        "move" or "link" or None => _allowed,
        "linkMove" => "link",
        _ => "copy",
    };

    /// <summary>For "dragend", which says what became of it.</summary>
    public void End(string? effect) => _effect = effect ?? None;

    private bool IsAllowed(string effect) => effect != None
        && (_allowed is Any or "all" || _allowed.Contains(effect, StringComparison.OrdinalIgnoreCase));

    public override object? Get(string property) => property switch
    {
        "dropEffect" => _effect,
        "effectAllowed" => _allowed,
        "types" => new PageList(files.Count > 0 ? _data.Keys.Append("Files") : _data.Keys),
        "files" => new PageList(Access == DataAccess.Read ? files : []),
        _ => base.Get(property),
    };

    public override void Set(string property, object? value)
    {
        if (property == "dropEffect") _effect = Js.String(value);
        else if (property != "effectAllowed") base.Set(property, value);
        else if (Access == DataAccess.Write) _allowed = Js.String(value);
    }

    protected override object? Invoke(string method, object?[] arguments)
    {
        var format = FormatOf(arguments.FirstOrDefault() as string);
        switch (method)
        {
            case "getData": return Access == DataAccess.None ? "" : _data.GetValueOrDefault(format, "");
            case "setData":
                if (Access == DataAccess.Write) _data[format] = Js.String(arguments[1]);
                return null;
            case "clearData":
                if (Access != DataAccess.Write) return null;
                if (format == "") _data.Clear();
                else _data.Remove(format);
                return null;
            case "setDragImage": return null;
            default: return base.Invoke(method, arguments);
        }
    }

    /// <summary>The short names are from old browsers.</summary>
    private static string FormatOf(string? name) => name?.ToLowerInvariant() switch
    {
        null => "",
        "text" => "text/plain",
        "url" => "text/uri-list",
        var format => format,
    };
}
