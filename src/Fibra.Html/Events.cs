using Fibra.Browser;

namespace Fibra;

/// <summary>
/// What handlers receive (spec 5.3). The values are copied from the browser's event, so they stay valid after an await.
/// Target is the live element.
/// </summary>
public class Event : IEvent<Event>
{
    private readonly IJsObject? _native;

    /// <summary>An event without a browser, for tests.</summary>
    public Event() { }

    internal Event(IJsObject native) => _native = native;

    static Event IEvent<Event>.Read(IJsObject native) => new(native);

    /// <summary>Such as "click".</summary>
    public string Type { get => field ??= Js.String(_native?.Get("type")); internal set; }
    /// <summary>The element that the event happened on.</summary>
    public DomElement? Target => field ??= Js.NullableWrap<DomElement>(_native?.Get("target"));
    /// <summary>The element whose handler is running. It's only set while the handler runs, up to the first await.</summary>
    public DomElement? CurrentTarget { get; internal set; }
    /// <summary>Whether a handler has called PreventDefault.</summary>
    public bool IsDefaultPrevented { get; private set; }
    /// <summary>Whether a handler has called StopPropagation.</summary>
    public bool IsPropagationStopped { get; private set; }

    /// <summary>The browser's own event, for what the bindings don't cover.</summary>
    public IJsObject Native => _native ?? throw new InvalidOperationException("This event didn't come from a browser.");

    /// <summary>Stops what the browser would do next, such as following a link. Call it before the first await.</summary>
    public void PreventDefault()
    {
        IsDefaultPrevented = true;
        _native?.Call("preventDefault");
    }

    /// <summary>Keeps the event from the elements above. Call it before the first await.</summary>
    public void StopPropagation()
    {
        IsPropagationStopped = true;
        _native?.Call("stopPropagation");
    }
}

/// <summary>
/// An event handler of any supported shape (spec 5.3). C# converts typed delegates to it, but not lambdas or method
/// groups; those go through <see cref="HandlerOverloads{E}"/>.
/// </summary>
public readonly union Handler<E>(Action?, Action<E>?, Func<Task>?, Func<E, Task>?);

/// <summary>Lets overload resolution pick a lambda's shape. An async lambda binds to a Task overload, never to async void.</summary>
/// <remarks>The task can be null, so that "() => editor.Current?.Call("bold")" works.</remarks>
public sealed class HandlerOverloads<E> where E : Event
{
    internal static readonly HandlerOverloads<E> Instance = new();

    private HandlerOverloads() { }

    /// <summary>A handler without the event.</summary>
    public Handler<E>? Of(Action? handler) => handler;
    /// <summary>A handler that gets the event.</summary>
    public Handler<E>? Of(Action<E>? handler) => handler;
    /// <summary>An async handler without the event.</summary>
    public Handler<E>? Of(Func<Task?>? handler) => handler!;
    /// <summary>An async handler that gets the event.</summary>
    public Handler<E>? Of(Func<E, Task?>? handler) => handler!;
    /// <summary>A handler that was converted before, such as a prop.</summary>
    public Handler<E>? Of(Handler<E>? handler) => handler;
}

/// <summary>A handler as the renderer needs it: how to read its event, and how to run it. An async one returns its task.</summary>
internal sealed record EventBinding(Type EventType, Func<IJsObject, Event> Read, Func<Event, Task?> Invoke)
{
    /// <summary>Null when there's no handler.</summary>
    public static EventBinding? Create<E>(Handler<E>? handler) where E : Event, IEvent<E>
    {
        return handler?.Value switch
        {
            Action run => WithoutEvent(_ => { run(); return null; }),
            Func<Task> run => WithoutEvent(_ => run()),
            Action<E> run => WithEvent(e => { run((E)e); return null; }),
            Func<E, Task> run => WithEvent(e => run((E)e)),
            _ => null,
        };

        static EventBinding WithEvent(Func<Event, Task?> invoke) => new(typeof(E), native => E.Read(native), invoke);
        // Each value that's read is a call to JavaScript. A plain event reads nothing until it's asked.
        static EventBinding WithoutEvent(Func<Event, Task?> invoke) => new(typeof(Event), native => new Event(native), invoke);
    }
}
