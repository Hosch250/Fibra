# Router and Link

Pages for an app, from the package `Fibra.Router`. There is no table of routes: a C# `switch` chooses the page.

## Example

[!code-csharp[](../examples/Components/Router.csxm)]

## Good to know

- **Put one `<Router>` around the whole app.**
- **`<Link to>`** is an ordinary `<a>` that doesn't load the app again. It takes `replace`, `keepScroll` and the attributes of `<a>`.
- **The link to the current page** gets `aria-current="page"`, which CSS can use.
- **Give each page an `<h1>` in `<main>`.** It gets the focus when the page changes, so that screen readers read it.
- **`index.html` needs `<base href="/">`,** and the server must answer unknown addresses with `index.html`.

## See also

- [UseAddress](../hooks/useaddress.md), [UseNavigation](../hooks/usenavigation.md), [UseBlocker](../hooks/useblocker.md)
- <xref:Fibra.Address>
- [Pages and links](../obj/guide/pages-and-links.md) in the guide
