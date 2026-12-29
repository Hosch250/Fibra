using Fibra.Browser;

namespace Fibra;

/// <summary>Runs the "commands" of a JsComponent's module. Its ref holds one while the component is on the page.</summary>
public sealed class JsCommands
{
    private readonly JsMount _mount;
    private readonly JsonFormat _format;

    internal JsCommands(JsMount mount, JsonFormat format) => (_mount, _format) = (mount, format);

    /// <summary>Runs a command. While the module is still loading, the command waits for it.</summary>
    public Task Call(string command, params object?[] arguments) => Send(command, arguments);

    /// <summary>Runs a command and returns its result. If that's a promise, this waits for it.</summary>
    public async Task<T> Call<T>(string command, params object?[] arguments)
    {
        _format.Check(typeof(T));
        return _format.Read<T>(await Send(command, arguments));
    }

    private async Task<JsMessage> Send(string command, object?[] arguments)
    {
        // Written first, because the caller can change what it passed while this waits.
        var message = _format.WriteAll(arguments);
        return await (await _mount.Component).CallAsync(command, message);
    }
}
