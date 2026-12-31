# UseBlocker

Asks before the user leaves a page with unsaved changes.

```csharp
var blocked = Routing.UseBlocker(when: hasChanges);
```

## Example

[!code-csharp[](../examples/Hooks/UseBlocker.csxm)]

## Good to know

- **It holds** links, `To` and the back button. For closing the tab and links to other sites, the browser asks.
- **After saving,** go on with `navigation.To("/orders", force: true)`, because the state only changes with the next render.
- **Changing only the query or the hash** isn't leaving. For other cases, pass `leaves`.

## See also

- [UseBlocker](xref:Fibra.Routing.UseBlocker*) in the API
- <xref:Fibra.BlockedNavigation>
