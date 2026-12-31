# [Memo]

Skips the render of a component when its new props equal the old ones.

```csharp
[Memo]
Node Chart(string title, int height) => …;
```

## Example

[!code-csharp[](../examples/Components/Memo.csxm)]

## Good to know

- **Props are compared with C# equality.** Records and immutable values from state work. A lambda or a new list is different each time: see [UseCallback](../hooks/usecallback.md) and [UseMemo](../hooks/usememo.md).
- **The component still renders** when its own state or a context that it uses changes.
- **DevTools says where it would help:** press Alt+Shift+D in the running app.

## See also

- <xref:Fibra.MemoAttribute>
