# UseAddress

The address of the page that is shown, from the package `Fibra.Router`. The component renders again when it changes.

```csharp
var address = Routing.UseAddress();
```

## Example

[!code-csharp[](../examples/Hooks/UseAddress.csxm)]

## Good to know

- **`Segments`** has the parts of the path, for a `switch` that chooses the page: see [Router and Link](../components/router.md).
- **`Query["page"]`** is `null` when the address doesn't have it.
- **It needs a `<Router>`** around the app.

## See also

- [UseAddress](xref:Fibra.Routing.UseAddress*) in the API
- <xref:Fibra.Address>
