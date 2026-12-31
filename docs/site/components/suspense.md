# Suspense

Shows a fallback while something inside loads: data from [UseTask](../hooks/usetask.md), or the code of a [`[Lazy]`](lazy.md) component.

```csharp
<Suspense fallback={<p>Loading…</p>}>…</Suspense>
```

## Example

[!code-csharp[](../examples/Components/Suspense.csxm)]

## Good to know

- **It must be above** the component that loads. A component can't catch its own loading.
- **Everything inside waits together.** Use several for parts that may appear one by one.
- **To keep the old content** while new content loads, change the state in a [transition](../hooks/usetransition.md).
- **It doesn't catch errors.** Put an [`<ErrorBoundary>`](errorboundary.md) around it.

## See also

- <xref:Fibra.Suspense>
