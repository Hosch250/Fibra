# UseOptimistic

Shows a change before the server confirms it. When the async action is done, the real value shows again, so a failure needs no undo.

```csharp
var (shown, show) = UseOptimistic(value);
```

## Example

[!code-csharp[](../examples/Hooks/UseOptimistic.csxm)]

## Good to know

- **Only call `show` in an async action:** a form's action, the action of [UseActionState](useactionstate.md), or `startTransition.Async(…)`.
- **Set the real state** at the end of the action.
- **To add to a value** instead of replacing it: `UseOptimistic<ImmutableList<Note>, Note>(notes, (all, note) => all.Add(note))`.
- **For data in a `Query`,** use its `UpdateAsync` instead: see [UseTask](usetask.md).

## See also

- [UseOptimistic](xref:Fibra.State.UseOptimistic*) in the API
