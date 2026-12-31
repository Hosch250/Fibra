# Portal

Renders its children into another element of the page, such as the body.

```csharp
<Portal target={Document.Body}>…</Portal>
```

## Example

[!code-csharp[](../examples/Components/Portal.csxm)]

## Good to know

- **Events and contexts** still work as if the children were where the portal is.
- **For dropdown menus,** the browser's `popover` attribute is better: see [samples/Menu](https://github.com/Hosch250/Fibra/tree/main/samples/Menu).
- **For modal dialogs,** use `<dialog>` and its `ShowModal()`: see [samples/Routes](https://github.com/Hosch250/Fibra/tree/main/samples/Routes).

## See also

- <xref:Fibra.Portal>
