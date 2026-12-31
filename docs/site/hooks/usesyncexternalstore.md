# UseSyncExternalStore

Follows a value that lives outside of the components, such as the size of the window.

```csharp
var value = UseSyncExternalStore(subscribe, getSnapshot);
```

## Example

[!code-csharp[](../examples/Hooks/UseSyncExternalStore.csxm)]

## Good to know

- **The first function** gets an action to call after each change, and returns the action that unsubscribes. If it's the same function in each render, such as a static method, Fibra doesn't subscribe again.
- **The second** returns the value now. It must return an equal value as long as nothing has changed.
- **For data from a server,** use a `Query`: see [UseTask](usetask.md).

## See also

- [UseSyncExternalStore](xref:Fibra.State.UseSyncExternalStore*) in the API
