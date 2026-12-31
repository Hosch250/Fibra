# [Lazy]

Downloads the code of a component when it's first needed, and not with the app.

```csharp
[Lazy]
public Node HelpText() => …;
```

## Example

[!code-csharp[](../../../samples/Lazy/Help/HelpText.csxm)]

[!code-csharp[](../examples/Components/Lazy.csxm)]

## Good to know

- **The component must be `public`, and in a library project** that the app refers to. The project's packages and styles load with it.
- **It needs a [`<Suspense>`](suspense.md)** above it, and an [`<ErrorBoundary>`](errorboundary.md) for when the download fails.
- **`Preload`** starts the download early, as here when the pointer reaches the button.

## See also

- <xref:Fibra.LazyAttribute>
- [Load pages on demand](../obj/guide/load-pages-on-demand.md) in the guide
