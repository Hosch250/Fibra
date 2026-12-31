# UseRef

Holds an element of the page, or any other value that isn't shown. Changing it doesn't render the component again.

```csharp
var input = UseRef<HtmlInputElement>();
```

## Example

[!code-csharp[](../examples/Hooks/UseRef.csxm)]

## Good to know

- **`Current` is `null`** until the element is on the page, and again after it's gone. Read it in event handlers and effects, not while rendering.
- **For a list of elements,** pass a function: `ref={row => { rows[id] = row; return () => rows.Remove(id); }}`.
- **To pass a ref to your own component,** give it a parameter `Ref<HtmlInputElement>? @ref`. Callers write `ref={input}`.
- **What is shown** belongs in [UseState](usestate.md).

## See also

- [UseRef](xref:Fibra.State.UseRef*) in the API
- <xref:Fibra.Ref`1>
