# UseCallback

Keeps a function until its deps change. A lambda is a new object in each render, so without this it counts as a changed prop.

```csharp
var pick = UseCallback((string name) => setPicked(name), Deps.Once);
```

## Example

[!code-csharp[](../examples/Hooks/UseCallback.csxm)]

## Good to know

- **It only helps** when the function goes to a component with `[Memo]`, or is in the deps of a hook.
- **DevTools shows** which components rendered because of a new function: press Alt+Shift+D in the running app.

## See also

- [UseCallback](xref:Fibra.State.UseCallback*) in the API
- [`[Memo]`](../components/memo.md)
- [UseMemo](usememo.md), for other values
