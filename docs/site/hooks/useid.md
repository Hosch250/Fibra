# UseId

An id that is unique on the page. With it, a component can connect a label with its input, and still be used several times.

```csharp
var id = UseId();
```

## Example

[!code-csharp[](../examples/Hooks/UseId.csxm)]

## Good to know

- **It stays the same** for as long as the component is on the page.
- **It's not for the `key` of a list.** Keys come from the data.

## See also

- [UseId](xref:Fibra.State.UseId*) in the API
