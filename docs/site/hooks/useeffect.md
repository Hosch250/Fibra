# UseEffect

Runs code after a render is on the page, such as a timer, a listener or a log. It can return a cleanup, which runs before the effect runs again and when the component goes away.

```csharp
UseEffect(() => { … }, [id]);
```

## Example

[!code-csharp[](../examples/Hooks/UseEffect.csxm)]

## Async effects

An `async` effect gets a token. It's cancelled when the deps change or the component goes away.

[!code-csharp[](../examples/Hooks/UseEffectAsync.csxm)]

## Good to know

- **The deps** list each prop and local that the effect uses. It runs again when one of them has changed. An analyzer checks the list. Setters and refs can be left out.
- **`Deps.Once`** or `[]` runs it only after the first render. **`Deps.None`** runs it after every render.
- **`Window.SetInterval`, `Window.SetTimeout` and `Window.Listen`** return the action that stops them, so an effect can return it as it is.
- **Don't load data in an effect.** [UseTask](usetask.md) does it with less code, and works with `<Suspense>`.

## See also

- [UseEffect](xref:Fibra.State.UseEffect*) in the API
- [UseLayoutEffect](uselayouteffect.md), to measure before the browser paints
- [UseEffectEvent](useeffectevent.md), to read the latest state without running again
