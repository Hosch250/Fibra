using System.Runtime.CompilerServices;

namespace Fibra.Testing;

public sealed partial class TestScreen
{
    /// <summary>
    /// Replaces what a query loads, on this screen only. Call it before Render. Later, it's for the next load, such as
    /// after Invalidate.
    /// </summary>
    /// <param name="query">Such as Data.Orders.</param>
    /// <param name="load">Gets the key, and returns the data. To test an error, it can throw.</param>
    public TestScreen Stub<TKey, T>(Query<TKey, T> query, Func<TKey, T> load) where TKey : notnull =>
        Stub(query, (key, _) => Task.FromResult(load(key)));

    /// <summary>For data that takes time, such as from a TaskCompletionSource that the test completes.</summary>
    /// <inheritdoc cref="Stub{TKey, T}(Query{TKey, T}, Func{TKey, T})"/>
    [OverloadResolutionPriority(1)] // A function that only throws fits both.
    public TestScreen Stub<TKey, T>(Query<TKey, T> query, Func<TKey, Task<T>> load) where TKey : notnull =>
        Stub(query, (key, _) => load(key));

    /// <summary>For a test that looks at when the load is cancelled.</summary>
    /// <inheritdoc cref="Stub{TKey, T}(Query{TKey, T}, Func{TKey, T})"/>
    public TestScreen Stub<TKey, T>(Query<TKey, T> query, Func<TKey, CancellationToken, Task<T>> load) where TKey : notnull
    {
        Page.Queries.Stubs[query] = load;
        return this;
    }

    /// <summary>
    /// Replaces the data of a query without a key, on this screen only. Call it before Render. Later, it's for the next
    /// load, such as after Invalidate.
    /// </summary>
    /// <param name="query">Such as Data.CurrentUser.</param>
    /// <param name="data">What it loads instead.</param>
    [OverloadResolutionPriority(1)] // Null fits all of them.
    public TestScreen Stub<T>(Query<T> query, T data) => Stub(query, _ => Task.FromResult(data));

    /// <summary>For data that takes time, or an error.</summary>
    /// <param name="query">Such as Data.CurrentUser.</param>
    /// <param name="load">Loads the data instead.</param>
    /// <inheritdoc cref="Stub{T}(Query{T}, T)"/>
    public TestScreen Stub<T>(Query<T> query, Func<Task<T>> load) => Stub(query, _ => load());

    /// <summary>For a test that looks at when the load is cancelled.</summary>
    /// <inheritdoc cref="Stub{T}(Query{T}, Func{Task{T}})"/>
    public TestScreen Stub<T>(Query<T> query, Func<CancellationToken, Task<T>> load) => Stub(query.Inner, (_, cancel) => load(cancel));
}
