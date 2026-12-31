# UseTransition

Marks a change of state as not urgent. The old page stays usable while the new one renders or loads.

```csharp
var (isPending, startTransition) = UseTransition();
```

## Example

[!code-csharp[](../examples/Hooks/UseTransition.csxm)]

## Good to know

- **`isPending`** is true until the new page is there.
- **With data or code that loads,** a transition keeps the old content instead of the fallback of [`<Suspense>`](../components/suspense.md).
- **For `async` code,** use `startTransition.Async(async () => { … })`. It's pending until the function is done.
- **Never put the text of an input in a transition.** The box would lag behind the keys. Use [UseDeferredValue](usedeferredvalue.md) for what depends on it.

## See also

- [UseTransition](xref:Fibra.State.UseTransition*) in the API
- [UseDeferredValue](usedeferredvalue.md)
- [UseTask](usetask.md)
