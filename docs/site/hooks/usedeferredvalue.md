# UseDeferredValue

A copy of a value that may lag behind. Give it to a slow part of the page, so that the rest doesn't wait for that part.

```csharp
var search = UseDeferredValue(text);
```

## Example

[!code-csharp[](../examples/Hooks/UseDeferredValue.csxm)]

## Good to know

- **The slow part needs [`[Memo]`](../components/memo.md).** Otherwise it renders with each change of the first value anyway.
- **To show that it lags behind,** compare the two: `search == text ? "" : "Searching…"`.

## See also

- [UseDeferredValue](xref:Fibra.State.UseDeferredValue*) in the API
- [UseTransition](usetransition.md), when you set the state yourself
