namespace Fibra;

/// <summary>
/// Ends a command whose JsComponent has left the page. App code sees a cancellation. The renderer doesn't report it,
/// because leaving a page isn't an error. It does report other cancellations, such as an HTTP request that timed out.
/// </summary>
internal sealed class ComponentGoneException() : OperationCanceledException("The JsComponent isn't on the page anymore.");
