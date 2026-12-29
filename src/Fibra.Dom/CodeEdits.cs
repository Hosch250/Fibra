namespace Fibra;

/// <summary>What hot reload has changed since the last render.</summary>
internal sealed class CodeEdits
{
    private readonly HashSet<Type> _components = [];
    /// <summary>Whether code outside of components changed. Any component can use it, so then all of them count as edited.</summary>
    private bool _isEverywhere;

    /// <param name="types">Those with changed code. Null when that isn't known.</param>
    public void Add(Type[]? types)
    {
        _isEverywhere |= types is null;
        foreach (var type in types ?? [])
        {
            // C# makes some classes for itself, such as for collection expressions.
            if (type.Name.StartsWith('<') && !type.IsNested) continue;
            if (ComponentAround(type) is { } component) _components.Add(component);
            else _isEverywhere = true;
        }
    }

    /// <summary>The component that the type is or belongs to: the code of a lambda is in a class of its own inside of it.</summary>
    private static Type? ComponentAround(Type type)
    {
        for (var outer = type; outer is not null; outer = outer.DeclaringType)
            if (outer.IsDefined(typeof(ComponentAttribute), inherit: false)) return outer;
        return null;
    }

    /// <summary>
    /// Prepares the mounted components for a render with the new code. Those with other hooks than before are replaced by
    /// new ones. Edited ones run their effects again and compute their memoized values again, because no deps tell that the code changed.
    /// Boundaries that show an error try again, with the state that their content had.
    /// </summary>
    public void Apply(Fiber parent)
    {
        for (var fiber = parent.Child; fiber is not null; fiber = fiber.Sibling)
        {
            if (fiber.Kind == FiberKind.Component)
            {
                fiber.IsOutdated |= fiber.HookSignature != ((ComponentElement)fiber.Pending!).HookSignature;
                if (IsEdited((Type)fiber.Type!)) ForgetDeps(fiber);
            }
            if (fiber.Boundary is { Error: not null } boundary)
            {
                ChildReconciler.RemoveAll(fiber);
                if (boundary.Failed is { } failed) Restore(fiber, failed);
                (boundary.Error, boundary.ShowsFallback, boundary.Failed) = (null, false, null);
            }
            Apply(fiber);
        }
    }

    /// <summary>Puts back the content that an error removed.</summary>
    /// <param name="child">Its first child.</param>
    public static void Restore(Fiber parent, Fiber child)
    {
        // Without a commit since the error, as below a Suspense that waits, it's still on the page. Then it starts over.
        for (var next = child; next is not null; next = next.Sibling)
            if (next.IsMounted) return;
        parent.Child = child;
        for (var next = child; next is not null; next = next.Sibling) next.Revive();
    }

    /// <remarks>
    /// Not JsComponent: it has no code of the app, and running its effects again would mount its module again, without what the user has typed.
    /// </remarks>
    private bool IsEdited(Type component) =>
        (_isEverywhere && component != typeof(JsComponent)) || _components.Contains(component.IsGenericType ? component.GetGenericTypeDefinition() : component);

    private static void ForgetDeps(Fiber component)
    {
        foreach (var cell in component.Cells?.OfType<IHasDeps>() ?? []) cell.ForgetDeps();
    }
}
