using Fibra.Browser;

namespace Fibra;

/// <summary>What to do when a module calls host.send(name, data).</summary>
public sealed class JsEvent
{
    private readonly Action<JsonFormat> _check;
    private readonly Func<JsonFormat, JsMessage, Task?> _run;

    private JsEvent(string name, Action<JsonFormat> check, Func<JsonFormat, JsMessage, Task?> run) => (Name, _check, _run) = (name, check, run);

    /// <summary>Such as "change", in the case that the module uses.</summary>
    public string Name { get; }

    /// <summary>For an event whose data doesn't matter.</summary>
    public static JsEvent On(string name, Action handler) => new(name, _ => { }, (_, _) => { handler(); return null; });

    /// <inheritdoc cref="On(string, Action)"/>
    public static JsEvent On(string name, Func<Task?> handler) => new(name, _ => { }, (_, _) => handler());

    /// <summary>Gives the handler the event's data: On("change", (EditorChange change) => …).</summary>
    public static JsEvent On<T>(string name, Action<T> handler) =>
        new(name, format => format.Check(typeof(T)), (format, data) => { handler(format.Read<T>(data)); return null; });

    /// <inheritdoc cref="On{T}(string, Action{T})"/>
    public static JsEvent On<T>(string name, Func<T, Task?> handler) =>
        new(name, format => format.Check(typeof(T)), (format, data) => handler(format.Read<T>(data)));

    internal void Check(JsonFormat format) => _check(format);

    /// <summary>An exception goes where those of other event handlers go. JavaScript can't do anything about it.</summary>
    internal async void Run(JsonFormat format, JsMessage data, Action<Exception> reportError)
    {
        try { if (_run(format, data) is { } task) await task; }
        catch (Exception error) { reportError(error); }
    }
}
