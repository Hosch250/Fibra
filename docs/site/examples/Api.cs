using System.Collections.Immutable;

namespace Examples;

public sealed record Order(int Id, string Name);

/// <summary>Stands for the calls to a server.</summary>
public static class Api
{
    private static ImmutableDictionary<int, ImmutableArray<Order>> _saved = [];

    public static Task<ImmutableArray<Order>> GetOrdersAsync(int customerId, CancellationToken cancel) =>
        cancel.IsCancellationRequested ? Task.FromCanceled<ImmutableArray<Order>>(cancel) : Task.FromResult(OrdersOf(customerId));

    public static Task SaveOrderAsync(int customerId, Order order)
    {
        _saved = _saved.SetItem(customerId, OrdersOf(customerId).Add(order));
        return Task.CompletedTask;
    }

    public static Task<string> SignUpAsync(string? name) =>
        Task.FromResult(name == "admin" ? "That name is taken." : $"Welcome, {name}!");

    public static Task SaveLikeAsync() => Task.CompletedTask;

    private static ImmutableArray<Order> OrdersOf(int customerId) => _saved.GetValueOrDefault(customerId, [new(1, "Tea"), new(2, "Coffee")]);
}
