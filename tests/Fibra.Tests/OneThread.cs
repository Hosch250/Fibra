namespace Fibra.Tests;

/// <summary>
/// Goes on after an await on the thread that finished the task, as in the browser, which has only one. .NET would
/// otherwise use others when several components wait for the same code.
/// </summary>
internal sealed class OneThread : SynchronizationContext
{
    /// <summary>For all tests of a class: call it in the constructor.</summary>
    public static void Use() => SetSynchronizationContext(new OneThread());

    public override void Post(SendOrPostCallback callback, object? state) => callback(state);
}
