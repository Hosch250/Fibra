# ErrorBoundary

Shows a fallback in the place of its children after one of them threw. The rest of the page stays.

```csharp
<ErrorBoundary fallback={(error, reset) => …} onError={…}>…</ErrorBoundary>
```

## Example

[!code-csharp[](../examples/Components/ErrorBoundary.csxm)]

## Good to know

- **It catches** exceptions from rendering, effects, async transitions and form actions, and from data or code that couldn't be loaded.
- **It doesn't catch** those from event handlers, as in React. They go to the browser's console, and the page stays.
- **`reset`** renders the children again.
- **`onError`** runs once for each exception, for logging.
- **Don't show `error.Message` to users** in a real app. It's for developers.

## See also

- <xref:Fibra.ErrorBoundary>
- [Suspense](suspense.md)
