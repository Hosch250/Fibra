namespace Fibra.Browser;

/// <summary>The browser's window. The rest is generated.</summary>
public static partial class Window
{
    /// <summary>Shows a message, and blocks the page until the user closes it.</summary>
    public static void Alert(string message) => Handle.Call("alert", message);

    /// <summary>Runs an action later. Returns the action that cancels it: a cleanup to return from UseEffect.</summary>
    public static Action SetTimeout(Action callback, double milliseconds) => Js.Runtime.Schedule("setTimeout", callback, milliseconds);

    /// <summary>Runs an action repeatedly. Returns the action that stops it.</summary>
    public static Action SetInterval(Action callback, double milliseconds) => Js.Runtime.Schedule("setInterval", callback, milliseconds);

    /// <summary>Runs an action before the next paint. Returns the action that cancels it.</summary>
    public static Action RequestAnimationFrame(Action callback) => RequestAnimationFrame(_ => callback());

    /// <summary>
    /// Gives the action the time of the frame in milliseconds, on the clock of Performance.Now(). It's the same for
    /// everything that runs in one frame.
    /// </summary>
    /// <inheritdoc cref="RequestAnimationFrame(Action)"/>
    public static Action RequestAnimationFrame(Action<double> callback) => Js.Runtime.RequestFrame(callback);

    /// <summary>Adds an event listener. Returns the action that removes it.</summary>
    public static Action Listen(string eventType, Action<IJsObject> listener, ListenOptions? options = null) =>
        Js.Runtime.Listen(Js.Runtime.Global("window"), eventType, listener, options ?? ListenOptions.None);

    /// <summary>Gives the listener a typed event, as in Listen("keydown", (KeyboardEvent e) => …).</summary>
    /// <inheritdoc cref="Listen(string, Action{IJsObject}, ListenOptions?)"/>
    public static Action Listen<E>(string eventType, Action<E> listener, ListenOptions? options = null) where E : IEvent<E> =>
        Listen(eventType, native => listener(E.Read(native)), options);
}

/// <summary>The page's document. The rest is generated.</summary>
public static partial class Document
{
    /// <summary>Adds an event listener. Returns the action that removes it.</summary>
    public static Action Listen(string eventType, Action<IJsObject> listener, ListenOptions? options = null) =>
        Js.Runtime.Listen(Js.Runtime.Global("document"), eventType, listener, options ?? ListenOptions.None);

    /// <summary>Gives the listener a typed event, as in Listen("keydown", (KeyboardEvent e) => …).</summary>
    /// <inheritdoc cref="Listen(string, Action{IJsObject}, ListenOptions?)"/>
    public static Action Listen<E>(string eventType, Action<E> listener, ListenOptions? options = null) where E : IEvent<E> =>
        Listen(eventType, native => listener(E.Read(native)), options);

    /// <summary>The first element in the page that matches a CSS selector, or null.</summary>
    public static DomElement? QuerySelector(string selectors) => Js.NullableWrap<DomElement>(Handle.Call("querySelector", selectors));
    /// <summary>All elements in the page that match a CSS selector.</summary>
    public static IReadOnlyList<DomElement> QuerySelectorAll(string selectors) => Js.List<DomElement>(Handle.Call("querySelectorAll", selectors));
}

/// <summary>An element of the page, whether HTML or SVG. The rest is generated.</summary>
public partial class DomElement
{
    /// <summary>The first element inside this one that matches a CSS selector, or null.</summary>
    public DomElement? QuerySelector(string selectors) => Js.NullableWrap<DomElement>(Handle.Call("querySelector", selectors));
    /// <summary>All elements inside this one that match a CSS selector.</summary>
    public IReadOnlyList<DomElement> QuerySelectorAll(string selectors) => Js.List<DomElement>(Handle.Call("querySelectorAll", selectors));

    /// <summary>Scrolls until the element is at a place in the visible part.</summary>
    /// <param name="block">Where it should be from top to bottom: "start", "center", "end", or "nearest" to scroll as little as possible.</param>
    /// <param name="inline">The same from left to right.</param>
    /// <param name="behavior">"smooth", "instant", or "auto" for what the CSS says.</param>
    public void ScrollIntoView(string block, string inline = "nearest", string behavior = "auto") =>
        Handle.Call("scrollIntoView", Js.Object(("block", block), ("inline", inline), ("behavior", behavior)));
}

public sealed partial class DomTokenList
{
    /// <summary>Adds classes that aren't there yet.</summary>
    public void Add(params string[] tokens) => Handle.Call("add", tokens);
    /// <summary>Removes classes.</summary>
    public void Remove(params string[] tokens) => Handle.Call("remove", tokens);
}
