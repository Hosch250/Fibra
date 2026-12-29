namespace Fibra.Browser;

/// <summary>A part of the page, from one place to another. The rest is generated.</summary>
public sealed partial class DomRange
{
    /// <summary>The text in the range, without markup.</summary>
    public string Text => Js.String(Handle.Call("toString"));
}

public sealed partial class Selection
{
    /// <summary>The text that is selected, without markup.</summary>
    public string Text => Js.String(Handle.Call("toString"));
}
