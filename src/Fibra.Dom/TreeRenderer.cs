using System.Runtime.ExceptionServices;

namespace Fibra;

/// <summary>
/// The render phase: runs the components that need it and updates the fibers. It doesn't touch the DOM, and only leaves
/// flags for the <see cref="Committer"/>.
/// </summary>
internal sealed class TreeRenderer(Root root, Fiber tree)
{
    private readonly HookDispatcher _hooks = new();
    private bool _renderAll, _isReload;
    /// <summary>The fiber to visit next. Null when everything is rendered.</summary>
    private Fiber? _next;

    /// <summary>Whether content that the page shows would have to make way for a Suspense's fallback.</summary>
    public bool WouldHideContent { get; private set; }

    /// <summary>The fibers rendered since the start, if something needs to know.</summary>
    public HashSet<object>? Changed { get; private set; }

    /// <param name="all">Renders every fiber, even unchanged ones.</param>
    /// <param name="isReload">Whether hot reload has just changed the code. Then all must be true too.</param>
    /// <param name="keepChanged">Whether to fill <see cref="Changed"/>.</param>
    public void Start(bool all, bool isReload = false, bool keepChanged = false)
    {
        Changed = keepChanged ? [] : null;
        (_renderAll, _isReload, _next, WouldHideContent) = (all, isReload, tree, false);
    }

    /// <summary>Renders until it's done or has to stop, and then returns whether it's done.</summary>
    /// <param name="mustStop">Asked after each fiber.</param>
    public bool Run(Func<bool>? mustStop = null)
    {
        while (_next is not null)
        {
            // Around the loop and not in it, because entering a try takes time too.
            try
            {
                while (_next is { } fiber)
                {
                    _next = Render(fiber);
                    if (mustStop is not null && _next is not null && mustStop()) return false;
                }
            }
            // A custom hook has changed inside, which the component's signature doesn't tell. A new component takes the place of
            // the mounted one, so this happens only once for each.
            catch (ChangedHooksException changed) when (HotReload.IsSupported && _isReload && changed.Component.HasAllHooks)
            {
                changed.Component.IsOutdated = true;
                _next = tree;
            }
            catch (Exception error) { _next = ShowFallback(_next!, error); }
        }
        return true;
    }

    public bool IsRendering(Fiber fiber) => _hooks.IsRendering(fiber);

    /// <summary>Renders one fiber, and returns the next one: a child, or else what comes after it.</summary>
    private Fiber? Render(Fiber fiber)
    {
        var mustRender = _renderAll || fiber.IsDirty;
        var isChanged = mustRender || !ReferenceEquals(fiber.Pending, fiber.Rendered);
        if (!isChanged && !fiber.HasDirtyDescendant) return After(LastUnchanged(fiber));
        // Cleared first, because a component below can still ask for another render.
        fiber.IsDirty = fiber.HasDirtyDescendant = false;
        if (isChanged) RenderSelf(fiber, mustRender);
        return ChildOrAfter(fiber);
    }

    /// <summary>
    /// Skips the unchanged siblings that follow an unchanged fiber, and returns the last one. In a long list with one
    /// change, that's faster than visiting each.
    /// </summary>
    private static Fiber LastUnchanged(Fiber fiber)
    {
        // What follows a Suspense's content is its fallback, which isn't an ordinary sibling.
        if (fiber.Kind == FiberKind.SuspenseContent) return fiber;
        var hasWork = false;
        for (; fiber.Sibling is { NeedsRender: false } next; fiber = next) hasWork |= fiber.HasWork;
        if (hasWork) fiber.Parent!.HasWorkBelow = true;
        return fiber;
    }

    private Fiber? ChildOrAfter(Fiber fiber)
    {
        if (fiber.Child is { } child) return child;
        fiber.Rendered = fiber.Pending;
        return After(fiber);
    }

    /// <summary>The next sibling, of the fiber or of an ancestor. Finishes the ancestors on the way.</summary>
    private Fiber? After(Fiber fiber)
    {
        while (fiber != tree)
        {
            var parent = fiber.Parent!;
            // Content that Suspense held back still has work from earlier renders.
            if (fiber.HasWork && !parent.HasWorkBelow) parent.HasWorkBelow = true;
            var next = fiber.Kind == FiberKind.SuspenseContent ? FallbackOf(parent, fiber) : fiber.Sibling;
            if (next is not null) return next;
            parent.Rendered = parent.Pending;
            fiber = parent;
        }
        return null;
    }

    /// <summary>Continues with the fallback of the nearest boundary that isn't showing it already.</summary>
    private Fiber? ShowFallback(Fiber failed, Exception error)
    {
        for (var fiber = failed; fiber is not null; fiber = fiber.Parent)
        {
            if (fiber is not { Kind: FiberKind.ErrorBoundary, Boundary: { Error: null } state }) continue;
            state.Error = error;
            root.NotifyBoundary(fiber, error);
            Changed?.Add(fiber);
            // An error in the fallback itself goes to the next boundary.
            try { RenderErrorBoundary(fiber); }
            catch (Exception second) { error = second; continue; }
            return ChildOrAfter(fiber);
        }
        ExceptionDispatchInfo.Throw(error);
        return null;
    }

    private void RenderSelf(Fiber fiber, bool mustRender)
    {
        Changed?.Add(fiber);
        switch (fiber.Kind)
        {
            case FiberKind.Component:
                RenderComponent(fiber, (ComponentElement)fiber.Pending!, mustRender);
                break;
            case FiberKind.Host:
                fiber.NeedsUpdate = true;
                var element = (IntrinsicElement)fiber.Pending!;
                var hasOwnHtml = element.Props is Html.ElementProps { InnerHtmlValue: not null };
                ChildReconciler.Reconcile(fiber, hasOwnHtml ? [] : element.Children);
                break;
            case FiberKind.Text:
                fiber.NeedsUpdate |= !Equals(fiber.Pending, fiber.Rendered);
                break;
            case FiberKind.Root or FiberKind.Fragment or FiberKind.SuspenseContent:
                ChildReconciler.Reconcile(fiber, (IReadOnlyList<Node?>)fiber.Pending!);
                break;
            case FiberKind.Context:
                RenderContext(fiber, (ContextElement)fiber.Pending!);
                break;
            case FiberKind.Portal:
                ChildReconciler.Reconcile(fiber, [.. ((Portal)fiber.Pending!).Children]);
                break;
            case FiberKind.Lazy:
                RenderLazy(fiber, (LazyElement)fiber.Pending!);
                break;
            case FiberKind.ErrorBoundary:
                RenderErrorBoundary(fiber);
                break;
            case FiberKind.Suspense:
                RenderSuspense(fiber, (Suspense)fiber.Pending!);
                break;
        }
    }

    private void RenderComponent(Fiber fiber, ComponentElement element, bool mustRender)
    {
        if (!mustRender && element.IsMemo && fiber.Rendered is ComponentElement last && element.HasSameProps(last)) return;
        var start = DevTools.IsSupported ? root.Inspector?.StartTimer() ?? 0 : 0;
        var content = _hooks.Render(fiber, element, out var isSuspended);
        fiber.NeedsUpdate |= fiber.HasPendingEffects;
        if (DevTools.IsSupported) root.Inspector?.Rendered(fiber, element, isOwn: mustRender && !_renderAll, isForAll: _renderAll, start);
        if (isSuspended)
        {
            var suspense = SuspenseOf(fiber);
            if (suspense == root.Suspense) root.WarnAboutMissingSuspense("UseTask", "data");
            fiber.IsSuspended = true;
            suspense.Wait(fiber);
            return;
        }
        if (fiber.IsSuspended) SuspenseOf(fiber).Continue(fiber);
        fiber.IsSuspended = false;
        ChildReconciler.Reconcile(fiber, [content]);
    }

    private static void RenderContext(Fiber fiber, ContextElement element)
    {
        if (fiber.Rendered is ContextElement last && !element.HasSameValue(last)) MarkReaders(fiber, element.Context);
        ChildReconciler.Reconcile(fiber, [.. element.Children]);
    }

    /// <summary>Makes the components that read a context render again, even below [Memo] components.</summary>
    private static bool MarkReaders(Fiber parent, Type context)
    {
        var found = false;
        for (var child = parent.Child; child is not null; child = child.Sibling)
        {
            if (child.ContextsRead?.Contains(context) == true) found = child.IsDirty = true;
            // Below another provider of the same context, that one's value counts.
            if (child.Kind == FiberKind.Context && (Type)child.Type! == context) continue;
            if (!MarkReaders(child, context)) continue;
            found = child.HasDirtyDescendant = true;
        }
        return found;
    }

    private static void RenderErrorBoundary(Fiber fiber)
    {
        var element = (ErrorBoundary)fiber.Pending!;
        var state = fiber.Boundary ??= new();
        if (state.Error is null) RenderBoundaryContent(fiber, state, [.. element.Children], isFallback: false);
        else RenderBoundaryContent(fiber, state, [element.Fallback(state.Error, () => Reset(fiber, state))], isFallback: true);
    }

    private static void RenderBoundaryContent(Fiber fiber, BoundaryState state, IReadOnlyList<Node?> content, bool isFallback)
    {
        // Also after a failed render, which can leave the children half updated.
        if (state.ShowsFallback != isFallback)
        {
            if (HotReload.IsSupported) state.Failed = isFallback ? fiber.Child : null;
            ChildReconciler.RemoveAll(fiber);
        }
        state.ShowsFallback = isFallback;
        ChildReconciler.Reconcile(fiber, content);
    }

    private static void Reset(Fiber fiber, BoundaryState state)
    {
        if (state.Error is null) return;
        state.Error = null;
        fiber.RequestUpdate();
    }

    private void RenderSuspense(Fiber fiber, Suspense element)
    {
        fiber.Suspense ??= new();
        var content = fiber.Child ??= new(root, FiberKind.SuspenseContent, null, null, fiber) { NeedsPlacement = true };
        // While waiting, the content still renders in full, so that all of its components start to load.
        if (!ReferenceEquals(element, fiber.Rendered)) content.Pending = element.Children.ToArray();
    }

    /// <summary>What a Suspense renders after its content: the fallback if the content waits, or else nothing.</summary>
    private Fiber? FallbackOf(Fiber fiber, Fiber content)
    {
        var state = fiber.Suspense!;
        // The commit decides what to show from the state, so it always has to look.
        fiber.HasWorkBelow = true;
        if (state.IsWaiting != state.IsHidden) Changed?.Add(fiber);
        if (!state.IsWaiting)
        {
            if (content.Sibling is { } old) ChildReconciler.Remove(fiber, old);
            content.Sibling = null;
            return null;
        }
        WouldHideContent |= fiber.IsMounted && content.IsMounted && !state.IsHidden;
        var element = (Suspense)fiber.Pending!;
        var fallback = content.Sibling ??= new(root, FiberKind.Fragment, null, null, fiber) { NeedsPlacement = true, Index = 1 };
        if (fallback.Pending is null || !ReferenceEquals(element, fiber.Rendered)) fallback.Pending = new Node?[] { element.Fallback };
        return fallback;
    }

    private void RenderLazy(Fiber fiber, LazyElement element)
    {
        var suspense = SuspenseOf(fiber);
        if (suspense == root.Suspense) root.WarnAboutMissingSuspense("[Lazy]", "code");
        var isFirst = fiber.Loading is null;
        var loading = fiber.Loading ??= root.Load(element.Assembly);
        if (loading.IsCompleted)
        {
            suspense.Continue(fiber);
            loading.GetAwaiter().GetResult(); // throws when loading failed
            ChildReconciler.Reconcile(fiber, [element.CreateElement()]);
            return;
        }
        suspense.Wait(fiber);
        Journal.Current?.Lane.Missing.Add(loading);
        if (isFirst) UpdateWhenDone(fiber, loading);
    }

    private static async void UpdateWhenDone(Fiber fiber, Task loading)
    {
        try { await loading; }
        catch { /* Rendering the fiber again throws it where a boundary can catch it. */ }
        fiber.RequestUpdate();
        // The fiber is gone when a transition had created it and then waited.
        fiber.Root.ContinueTransitions(loading);
    }

    /// <summary>The nearest Suspense that has the fiber in its content, not in its fallback.</summary>
    private SuspenseState SuspenseOf(Fiber fiber)
    {
        for (var parent = fiber.Parent; parent is not null; parent = parent.Parent)
            if (parent.Kind == FiberKind.SuspenseContent) return parent.Parent!.Suspense!;
        return root.Suspense;
    }
}
