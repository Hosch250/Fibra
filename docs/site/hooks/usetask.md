# UseTask

Loads data in the component that shows it. The code after it runs once the data is there. Until then, the nearest `<Suspense>` above shows its fallback.

```csharp
var orders = UseTask(cancel => Api.GetOrdersAsync(id, cancel), [id]);
```

## Example

[!code-csharp[](../examples/Hooks/UseTask.csxm)]

`Api.GetOrdersAsync` stands for your own code that asks the server, such as with an `HttpClient`.

## Share data between components

Describe the data once with a `Query`, in a static field. Components with the same key get it from one request. `UpdateAsync` shows a change at once in all of them, saves it, and loads the data again.

[!code-csharp[](../examples/Hooks/Query.csxm)]

## Good to know

- **The `<Suspense>` and the `<ErrorBoundary>`** must be above the component that calls it.
- **Pass the token on.** It's cancelled when the deps change or the component goes away.
- **Two calls in one component** load one after the other. For both at once, use `Task.WhenAll` in one call, or read several queries in one function.
- **To load again,** call `Data.Orders.Invalidate(id)` for a query. Otherwise, add a counter to the deps, and count it up in a transition.
- **Never put an object that is new in each render in the deps,** such as a list.

## See also

- [UseTask](xref:Fibra.State.UseTask*) in the API
- <xref:Fibra.Query`2>, <xref:Fibra.Query`1>
- [Load data](../obj/guide/load-data.md) in the guide, with all the details of `Query`
