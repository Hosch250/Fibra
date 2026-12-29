using System.Diagnostics;

namespace Fibra;

/// <summary>Runs components, and gives their hooks the cells of the component that is rendering.</summary>
internal sealed class HookDispatcher : IDispatcher
{
    private const int MaxRepeats = 25;

    private Fiber? _component;
    private int _index;

    /// <param name="isSuspended">Whether the component waits for its data, and returned nothing.</param>
    public Node? Render(Fiber fiber, ComponentElement element, out bool isSuspended)
    {
        var (outer, outerIndex, previous) = (_component, _index, Dispatcher.Current);
        (_component, Dispatcher.Current) = (fiber, this);
        try
        {
            // A component may set its own state while it renders. It then renders again at once.
            for (var i = 0; i < MaxRepeats; i++)
            {
                var result = RenderOnce(fiber, element, out isSuspended);
                if (!fiber.IsDirty) return result;
            }
            throw new InvalidOperationException($"{element.ComponentType.Name} sets its state on every render, which never ends.");
        }
        finally { (_component, _index, Dispatcher.Current) = (outer, outerIndex, previous); }
    }

    // Debuggers would stop at every UseTask, because the exception goes from the app's code to this one.
    [DebuggerDisableUserUnhandledExceptions]
    private Node? RenderOnce(Fiber fiber, ComponentElement element, out bool isSuspended)
    {
        fiber.IsDirty = false;
        fiber.ContextsRead = null;
        _index = 0;
        if (HotReload.IsSupported) fiber.HookSignature ??= element.HookSignature;
        try
        {
            var result = element.Render();
            fiber.Cells ??= [];
            if (_index != fiber.Cells.Count) throw new ChangedHooksException(fiber);
            isSuspended = false;
            fiber.HasAllHooks = true;
            return result;
        }
        catch (SuspendedException)
        {
            isSuspended = true;
            return null;
        }
    }

    public bool IsRendering(Fiber fiber) => _component == fiber;

    T IDispatcher.UseCell<T>(Func<IComponentInstance, T> create)
    {
        var component = _component!;
        var cells = component.Cells ??= [];
        if (_index == cells.Count && !component.HasAllHooks) cells.Add(create(component));
        if (_index >= cells.Count || cells[_index++] is not T cell) throw new ChangedHooksException(component);
        return cell;
    }

    T IDispatcher.ReadContext<T>(Type context, Func<T> defaultValue)
    {
        (_component!.ContextsRead ??= []).Add(context);
        for (var fiber = _component.Parent; fiber is not null; fiber = fiber.Parent)
        {
            // Forms provide their state without an element for it.
            if (context == typeof(FormState) && fiber is { Kind: FiberKind.Host, Tag: "form" }) return (T)(object)(fiber.Form ??= new());
            if (fiber.Kind == FiberKind.Context && (Type)fiber.Type! == context) return ((ContextElement<T>)fiber.Pending!).Value;
        }
        return defaultValue();
    }

    string IDispatcher.NewId() => Root.NewId();
}

internal sealed class ChangedHooksException(Fiber component) : InvalidOperationException(
    $"{((Type)component.Type!).Name} called other hooks than on its previous render. Hooks must be called in the same order on every render.")
{
    public Fiber Component => component;
}
