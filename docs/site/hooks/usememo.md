# UseMemo

Keeps the result of a calculation until its deps change.

```csharp
var result = UseMemo(() => Calculate(input), [input]);
```

## Example

[!code-csharp[](../examples/Hooks/UseMemo.csxm)]

## Good to know

- **Only use it for what takes long,** or for an object that has to stay the same, such as the value of a [context](context.md) or a prop of a [`[Memo]`](../components/memo.md) component.
- **The function must be pure:** it returns a value, and changes nothing outside.

## See also

- [UseMemo](xref:Fibra.State.UseMemo*) in the API
- [UseCallback](usecallback.md), for functions
