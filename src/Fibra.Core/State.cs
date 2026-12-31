using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Fibra;

/// <summary>Changes a state and renders again. Update() works with the latest value.</summary>
public delegate void Setter<T>(T value);

/// <summary>
/// One piece of hook state. Setters are delegates bound to their cell, which is how Update finds it. While a transition
/// that sets it is pending there are two values: one without what it set, for all other renders, and one with all updates
/// in order.
/// </summary>
public sealed class StateCell<T> : IInspectable, ISettable
{
    private readonly IComponentInstance _component;
    private readonly Action _finish;
    private readonly Journaled<(IEqualityComparer<T>? Value, bool _)> _comparer = new(default);
    private Setter<T>? _setter;
    private T _urgent;
    private T _latest;
    /// <summary>The transitions that set the state and aren't on the page yet.</summary>
    private TransitionLane? _lane;

    /// <summary>Keeps the first value.</summary>
    public StateCell(T initial, IComponentInstance component)
    {
        _component = component;
        _finish = Finish;
        _urgent = _latest = initial;
    }

    /// <summary>What the current render has to show.</summary>
    public T Value => _lane is not null && Journal.Current is { } journal && journal.Lane == _lane.Actual ? _latest : _urgent;
    /// <summary>What UseState returns. It's the same object in each render.</summary>
    public Setter<T> Setter => _setter ??= Set;
    /// <summary>The one from the latest render. Null for C# equality.</summary>
    internal IEqualityComparer<T>? Comparer
    {
        get => _comparer.State.Value;
        set { if (value != Comparer) _comparer.Edit().Value = value; }
    }

    /// <summary>Changes the value.</summary>
    public void Set(T value) => Update(_ => value);

    internal void Update(Func<T, T> updater)
    {
        if (_component.BeginUpdate() is { } lane) UpdateInTransition(updater, lane);
        else UpdateNow(updater);
    }

    private void UpdateNow(Func<T, T> updater)
    {
        var next = updater(_urgent);
        // One object with changes in it must not get them twice.
        var latest = _lane is null || IsSameObject(_urgent, _latest) ? next : updater(_latest);
        var (isChanged, isLatestChanged) = (IsChange(_urgent, next), _lane is not null && IsChange(_latest, latest));
        if (isChanged) _urgent = next;
        if (isLatestChanged || (isChanged && _lane is null)) _latest = latest;

        if (isLatestChanged) _component.RequestTransition(_lane!.Actual, _finish);
        if (isChanged) _component.RequestUpdate();
    }

    private void UpdateInTransition(Func<T, T> updater, TransitionLane lane)
    {
        var next = updater(_latest);
        var isChanged = IsChange(_latest, next);
        // Also without a change, because this transition counts on what the other one set.
        var joinsAnother = _lane is not null && _lane.Actual != lane;
        if (!isChanged && !joinsAnother) return;
        if (isChanged) _latest = next;
        _lane = _lane?.Join(lane) ?? lane;
        _component.RequestTransition(_lane, _finish);
    }

    /// <summary>The transition is on the page, so there's one value again.</summary>
    private void Finish()
    {
        _urgent = _latest;
        _lane = null;
    }

    string IInspectable.Hook => nameof(State.UseState);
    object? IInspectable.Shown => Value;
    Type ISettable.Type => typeof(T);
    void ISettable.Set(object? value) => Set((T)value!);

    private bool IsChange(T old, T next) => !(Comparer ?? EqualityComparer<T>.Default).Equals(old, next);
    private static bool IsSameObject(T first, T second) => !typeof(T).IsValueType && ReferenceEquals(first, second);
}

/// <summary>State that changes only through a reducer.</summary>
internal sealed class ReducerCell<TState, TAction> : IInspectable
{
    private readonly StateCell<TState> _state;
    private readonly Journaled<(Func<TState, TAction, TState> Value, bool _)> _reducer = new(((state, _) => state, false));

    public ReducerCell(TState initial, IComponentInstance component)
    {
        _state = new(initial, component);
        Dispatch = action => _state.Update(state => Reducer(state, action));
    }

    public TState State => _state.Value;
    public IEqualityComparer<TState>? Comparer { set => _state.Comparer = value; }
    /// <summary>The one from the latest render.</summary>
    public Func<TState, TAction, TState> Reducer { get => _reducer.State.Value; set => _reducer.Edit().Value = value; }
    public Action<TAction> Dispatch { get; }

    // Not nameof(State.UseReducer): "State" is the property here.
    public string Hook => "UseReducer";
    public object? Shown => State;
}

/// <summary>A type without values, so that only a literal null converts to it.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class NullLiteral
{
    private NullLiteral() { }
}

/// <summary>The hooks (spec 4.1).</summary>
public static partial class State
{
    /// <summary>A value that the component keeps between renders, and a function that changes it and renders again.</summary>
    /// <param name="initial">The value on the first render.</param>
    /// <param name="comparer">Decides whether a new value is a change, which renders the component. Without one, C# equality does.</param>
    public static (T value, Setter<T> set) UseState<T>(T initial, IEqualityComparer<T>? comparer = null) => UseState(() => initial, comparer);

    /// <summary>State whose first value is only computed on the first render.</summary>
    /// <param name="comparer">Decides whether a new value is a change, which renders the component. Without one, C# equality does.</param>
    public static (T value, Setter<T> set) UseState<T>(Func<T> initial, IEqualityComparer<T>? comparer = null)
    {
        var cell = Dispatcher.Required.UseCell(component => new StateCell<T>(initial(), component));
        cell.Comparer = comparer;
        return (cell.Value, cell.Setter);
    }

    /// <summary>For UseState&lt;string?&gt;(null), which would be ambiguous between the other two.</summary>
    [EditorBrowsable(EditorBrowsableState.Never), OverloadResolutionPriority(1)]
    public static (T value, Setter<T> set) UseState<T>(NullLiteral? initial, IEqualityComparer<T>? comparer = null) => UseState<T>(() => default!, comparer);

    /// <summary>State that changes only through one function, the reducer, which gets the state and what happened.</summary>
    /// <param name="reducer">Returns the next state. It must not change the old one.</param>
    /// <param name="initial">The state on the first render.</param>
    /// <param name="comparer">Decides whether a new state is a change, which renders the component. Without one, C# equality does.</param>
    public static (TState state, Action<TAction> dispatch) UseReducer<TState, TAction>(
        Func<TState, TAction, TState> reducer, TState initial, IEqualityComparer<TState>? comparer = null)
    {
        var cell = Dispatcher.Required.UseCell(component => new ReducerCell<TState, TAction>(initial, component));
        cell.Reducer = reducer;
        cell.Comparer = comparer;
        return (cell.State, cell.Dispatch);
    }
}

/// <summary>What setters can do besides being called.</summary>
public static class SetterExtensions
{
    /// <summary>Sets the state from its latest value.</summary>
    public static void Update<T>(this Setter<T> setter, Func<T, T> updater)
    {
        if (setter.Target is not StateCell<T> cell)
            throw new InvalidOperationException("Update only works on a setter returned by UseState.");
        cell.Update(updater);
    }
}
