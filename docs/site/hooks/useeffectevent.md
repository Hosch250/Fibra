# UseEffectEvent

A function for effects that always sees the latest props and state. The effect that calls it doesn't start again when they change.

```csharp
var onTick = UseEffectEvent(() => setTotal(t => t + step));
```

## Example

[!code-csharp[](../examples/Hooks/UseEffectEvent.csxm)]

## Good to know

- **Leave the function out of the deps,** as in the example.
- **Only call it from effects** and from what they start, such as a timer or a listener. Not while rendering.
- **Lambdas with parameters need their types,** and there can be two at most: `UseEffectEvent((string text) => …)`.

## See also

- [UseEffectEvent](xref:Fibra.State.UseEffectEvent*) in the API
- [UseEffect](useeffect.md)
