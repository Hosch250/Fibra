using System.Runtime.CompilerServices;
using Fibra.Browser;

namespace Fibra;

/// <summary>Runs the "commands" of a JsComponent's module. Its ref holds one while the component is on the page.</summary>
public sealed class JsCommands
{
    private readonly JsMount _mount;
    private readonly JsonFormat _format;

    internal JsCommands(JsMount mount, JsonFormat format) => (_mount, _format) = (mount, format);

    /// <summary>Runs a command. While the module is still loading, the command waits for it. When the component
    /// leaves the page, a waiting command is cancelled, and so is a later one.</summary>
    public Task Call(string command, params object?[] arguments) => Send(command, arguments);

    /// <inheritdoc cref="Call(string, object?[])"/>
    /// <remarks>Without this overload, a string[] would be the list of arguments, and null would be no list.</remarks>
    [OverloadResolutionPriority(1)]
    public Task Call(string command, object? argument) => Send(command, [argument]);

    /// <summary>Runs a command and returns its result. If that's a promise, this waits for it.</summary>
    public Task<T> Call<T>(string command, params object?[] arguments) => Request<T>(command, arguments);

    /// <inheritdoc cref="Call{T}(string, object?[])"/>
    [OverloadResolutionPriority(1)]
    public Task<T> Call<T>(string command, object? argument) => Request<T>(command, [argument]);

    private async Task<T> Request<T>(string command, object?[] arguments)
    {
        _format.Check(typeof(T));
        return _format.Read<T>(await Send(command, arguments));
    }

    private async Task<JsMessage> Send(string command, object?[] arguments)
    {
        // Written first, because the caller can change what it passed while this waits.
        var message = _format.WriteAll(arguments);
        return await _mount.CallAsync(command, message);
    }
}
