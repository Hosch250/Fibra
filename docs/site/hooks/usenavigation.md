# UseNavigation

Goes to another page from code, such as after saving a form.

```csharp
var navigation = Routing.UseNavigation();
```

## Example

[!code-csharp[](../examples/Hooks/UseNavigation.csxm)]

## Good to know

- **Call `To` in an event handler or an effect,** not while rendering.
- **Use a [`<Link>`](../components/router.md)** where the user clicks. It also opens in a new tab.
- **`replace: true`** skips the current page in the history, and `keepScroll: true` stays where the user has scrolled to.
- **`To` only goes to addresses of the app,** so an address from a user can't lead to another site.

## See also

- [UseNavigation](xref:Fibra.Routing.UseNavigation*) in the API
- <xref:Fibra.Navigation>
