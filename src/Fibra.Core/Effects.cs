using System.Collections;
using System.Runtime.CompilerServices;

namespace Fibra;

/// <summary>The values an effect or a memoized value depends on: [id, filter]. Compared with Equals.</summary>
[CollectionBuilder(typeof(Deps), nameof(Create))]
public readonly struct Deps : IEnumerable<object?>
{
    private readonly object?[]? _values;

    private Deps(object?[] values) => _values = values;

    /// <summary>Changes on every render, like leaving out React's deps array.</summary>
    public static Deps None => default;
    /// <summary>Never changes, like React's [].</summary>
    public static Deps Once { get; } = new([]);

    /// <summary>What a list such as [id, name] lowers to.</summary>
    public static Deps Create(ReadOnlySpan<object?> values) => new(values.ToArray());

    internal bool IsNone => _values is null;
    internal bool IsSameAs(Deps other) =>
        _values is not null && other._values is not null && _values.SequenceEqual(other._values);

    /// <summary>Goes through the values.</summary>
    public IEnumerator<object?> GetEnumerator() => ((IEnumerable<object?>)(_values ?? [])).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>What a hook keeps for as long as its deps stay the same.</summary>
internal interface IHasDeps
{
    /// <summary>Makes the next render count as one with new deps, because hot reload has changed the code.</summary>
    void ForgetDeps();
}

/// <summary>An effect of one component. The hooks schedule it during rendering, and the renderer runs it after the commit.</summary>
public sealed class EffectCell(IComponentInstance component) : IHasDeps
{
    private readonly Journaled<(Deps Deps, bool IsScheduledOnce, Func<Action?>? Next)> _state = new(default);
    private Action? _cleanup;

    /// <summary>Layout effects run before the browser paints, the others after.</summary>
    public bool IsLayout { get; init; }
    /// <summary>Whether the effect has to run after this render.</summary>
    public bool IsPending => _state.State.Next is not null;
    internal IComponentInstance Component => component;

    internal void Schedule(Func<Action?> effect, Deps deps)
    {
        var state = _state.State;
        if (state.IsScheduledOnce && deps.IsSameAs(state.Deps)) return;
        _state.Edit() = (deps, true, effect);
    }

    void IHasDeps.ForgetDeps() => _state.Edit().Deps = Deps.None;

    /// <summary>Runs the effect, and keeps its cleanup.</summary>
    public void Run()
    {
        var effect = _state.State.Next;
        _state.Edit().Next = null;
        _cleanup = effect?.Invoke();
    }

    /// <summary>Runs the cleanup of the last run, if there is one.</summary>
    public void CleanUp()
    {
        var cleanup = _cleanup;
        _cleanup = null;
        cleanup?.Invoke();
    }
}

public static partial class State
{
    /// <summary>Runs an effect after the browser painted. It returns its cleanup, or null.</summary>
    public static void UseEffect(Func<Action?> effect, Deps deps) => UseEffectCell(false, _ => effect, deps);

    /// <inheritdoc cref="UseEffect(Func{Action}, Deps)"/>
    public static void UseEffect(Action effect, Deps deps) => UseEffectCell(false, _ => WithoutCleanup(effect), deps);

    /// <summary>An async effect. Its exceptions go to the nearest ErrorBoundary, unless the effect was cancelled.</summary>
    public static void UseEffect(Func<Task> effect, Deps deps) => UseEffectCell(false, c => Async(c, _ => effect()), deps);

    /// <summary>An async effect whose token is cancelled when the deps change or the component unmounts.</summary>
    public static void UseEffect(Func<CancellationToken, Task> effect, Deps deps) => UseEffectCell(false, c => Async(c, effect), deps);

    /// <summary>Like UseEffect, but runs before the browser paints.</summary>
    public static void UseLayoutEffect(Func<Action?> effect, Deps deps) => UseEffectCell(true, _ => effect, deps);

    /// <inheritdoc cref="UseLayoutEffect(Func{Action}, Deps)"/>
    public static void UseLayoutEffect(Action effect, Deps deps) => UseEffectCell(true, _ => WithoutCleanup(effect), deps);

    /// <inheritdoc cref="UseLayoutEffect(Func{Action}, Deps)"/>
    public static void UseLayoutEffect(Func<Task> effect, Deps deps) => UseEffectCell(true, c => Async(c, _ => effect()), deps);

    /// <inheritdoc cref="UseLayoutEffect(Func{Action}, Deps)"/>
    public static void UseLayoutEffect(Func<CancellationToken, Task> effect, Deps deps) => UseEffectCell(true, c => Async(c, effect), deps);

    private static void UseEffectCell(bool isLayout, Func<IComponentInstance, Func<Action?>> effect, Deps deps)
    {
        var cell = Dispatcher.Required.UseCell(component => new EffectCell(component) { IsLayout = isLayout });
        cell.Schedule(effect(cell.Component), deps);
    }

    private static Func<Action?> WithoutCleanup(Action effect) => () => { effect(); return null; };

    private static Func<Action?> Async(IComponentInstance component, Func<CancellationToken, Task> effect) => () =>
    {
        var cancellation = new CancellationTokenSource();
        Run(component, effect, cancellation.Token);
        return cancellation.Cancel;
    };

    private static async void Run(IComponentInstance component, Func<CancellationToken, Task> effect, CancellationToken token)
    {
        try { await effect(token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        // Some libraries throw errors of their own when they're cancelled. What's on the page now has nothing to do with them.
        catch (Exception error) when (token.IsCancellationRequested) { component.ReportUnhandled(error); }
        catch (Exception error) { component.ReportError(error); }
    }
}
