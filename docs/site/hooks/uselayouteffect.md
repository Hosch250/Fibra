# UseLayoutEffect

Like [UseEffect](useeffect.md), but it runs before the browser paints. Use it to measure elements, so that the user never sees the page without the result.

```csharp
UseLayoutEffect(() => { … }, [title]);
```

## Example

[!code-csharp[](../examples/Hooks/UseLayoutEffect.csxm)]

## Good to know

- **The page waits for it,** so keep it short, and use `UseEffect` for everything else.
- **Refs are set** when it runs.
- **Setting state in it** renders again before the browser paints.

## See also

- [UseLayoutEffect](xref:Fibra.State.UseLayoutEffect*) in the API
- [UseRef](useref.md), to get an element
