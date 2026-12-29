namespace Fibra.Browser;

/// <summary>What a module's "mount" returned. The renderer implements it.</summary>
public interface IJsComponent
{
    /// <summary>Calls its "update", if it has one.</summary>
    void Update(JsMessage props);

    /// <summary>Runs one of its "commands". The message is an array with the arguments. The answer has the command's result.</summary>
    Task<JsMessage> CallAsync(string command, JsMessage arguments);

    /// <summary>Calls its "unmount", if it has one.</summary>
    void Unmount();
}
