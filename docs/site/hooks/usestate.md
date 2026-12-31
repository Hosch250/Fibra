# UseState

A value that the component remembers between renders. Setting it renders the component again.

```csharp
var (count, setCount) = UseState(0);
```

## Example

[!code-csharp[](../examples/Hooks/UseState.csxm)]

## Good to know

- **Never change state in place.** Set a new value: use records, `ImmutableList<T>` or `ImmutableArray<T>`, and not `List<T>` or arrays. Fibra compares with C# equality, so an equal value doesn't render again.
- **Use a function to change the latest value,** `setCount(c => c + 1)`, after an `await`, in timers, and when setting twice in a row. In `.cs` files and for a setter that came in as a prop, write `setCount.Update(c => c + 1)`.
- **Name the type** when the first value doesn't tell it: `UseState<string?>(null)`.
- **An expensive first value** goes in a function, which only runs on the first render: `UseState(() => LoadDraft())`.
- **To decide yourself what counts as a change,** pass an `IEqualityComparer<T>` as the last argument.

## See also

- [UseState](xref:Fibra.State.UseState*) in the API
- [UseReducer](usereducer.md), when the state changes in several ways
