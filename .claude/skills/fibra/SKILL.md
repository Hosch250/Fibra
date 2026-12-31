---
name: fibra
description: Write, change, review or test Fibra components, which are React-style components in C#, written in CSX markup in .csxm files. Use for any work on .csxm files, .module.css files next to them, Fibra.Testing tests, Fibra.Router pages, or hooks and contexts for Fibra. Fibra looks like React and is easily confused with Blazor or Razor, but differs from both.
---

# Writing Fibra components

Fibra is React-style components in C#. The syntax is called CSX: C# with JSX-like markup, in `.csxm` files. Think React with hooks, not Blazor: there's no `@code`, `StateHasChanged`, `EventCallback` or `@onclick`. Everything outside the markup is ordinary C# 15 on .NET 11.

This page has what differs from React. For details, read the matching section of `SPEC.md` in the [Fibra repo](https://github.com/Hosch250/Fibra) (search for its heading; don't read all of it), or copy from `samples/`.

## A component

```csharp
// Counter.csxm
/// <summary>Counts clicks.</summary>
Node Counter(string title, int start = 0, string? hint = null, Action<int>? onChange = null, Children children = default) {
  var (count, setCount) = UseState(start);

  void Add() {
    setCount(count + 1);
    onChange?.Invoke(count + 1);
  }

  return (
    <section>
      <h2>{title}</h2>
      {hint is null ? null : <p>{hint}</p>}
      <button onClick={Add} disabled={count >= 10}>Clicked {count} times</button>
      {children}
    </section>
  );
}

Node CounterPage() => <Counter title="Clicks" start={2}>Up to <b>10</b></Counter>;
```

- A component is a **top-level function that returns `Node`**, with an uppercase name. Its parameters are its props, in camelCase.
- A prop is optional if it's nullable or has a default. `Children children` without `= default` is required.
- Top-level functions that return anything else are errors. Put helpers and custom hooks in a static class, and records in the same file or a `.cs` file.
- Components are `internal` unless marked `public`. The namespace is the project's root namespace plus the folder.
- `Fibra`, `Fibra.Browser` and the hooks are global usings.
- A component can't have the name of a type in the same namespace (CSX0304). If there's a record `Tile`, call the component `TileView`.
- Classes that another source generator fills in, such as a `JsonSerializerContext` or a `[GeneratedRegex]`, go in `.cs` files, because generators don't see each other's output. Contexts (below) work in both.
- Markup only works in `.csxm` files. In `.cs` files, such as `Program.cs`, a tag is a call: `Fibra.Dom.CreateRoot("#app").Render(App.Create(title: "Todos"));`. If the app isn't in the global namespace, `Program.cs` needs a `using` for it.

## A new project

After `dotnet new install Fibra.Templates`, `dotnet new fibra -n Shop` makes an app, and `dotnet new fibra-lib` a library. For tests, next to the app's folder: `dotnet new fibra-test -n Shop.Tests`, then `dotnet add Shop.Tests reference Shop`. `Shop.Tests` can use the app's internal components; another name needs an `InternalsVisibleTo` in `Shop.csproj`.

To serve the app from an ASP.NET Core server, as `samples/Notes` does:

- The server's project refers to the app's project, and calls `app.MapStaticAssets()` and `app.MapFallbackToFile("index.html")`.
- If it sends a content security policy, `script-src` needs `'wasm-unsafe-eval'`.

## Differences from React

| React | Fibra |
|---|---|
| `{ok && <X/>}` | `{ok ? <X/> : null}` |
| `{flag}` renders nothing | a `bool` child is a compile error; so are `DateTime`, `Guid` and enums: use `.ToString(…)` |
| `` `item ${id}` `` | `$"item {id}"` |
| `style={{ color: "red" }}` | `style={new() { color = "red", marginTop = 8 }}` |
| `items.map(i => <li key={i.id}>)` | `items.Select(i => <li key={i.Id}>…</li>)` |
| `useEffect(f)`, `useEffect(f, [])` | `UseEffect(f, Deps.None)`, `UseEffect(f, Deps.Once)` |
| `useRef(null)` | `UseRef<HtmlInputElement>()`, then `input.Current?.Focus()` |
| `<Card {...a} size={1} {...b}/>` | the same, where `a` and `b` are `Card.Props`. Later ones win |
| `{...rest}` | a parameter `[Rest] Html.ButtonProps? rest`, then `<button {...rest}/>` |
| `ref={el => …}` | the same on HTML elements; it can return a cleanup. For lists: `ref={row => { rows[id] = row; return () => rows.Remove(id); }}` |
| `ref` prop | a parameter `Ref<HtmlInputElement>? @ref`; callers write `ref={r}` |
| `useImperativeHandle` | doesn't exist, see Handles |
| `style={{ "--w": "40px" }}` | `style={new() { ["--w"] = "40px" }}`. Numbers get no `px` there |
| `dangerouslySetInnerHTML={{ __html: x }}` | `dangerouslySetInnerHTML={new() { __html = x }}`. It gives warning CSX0202 each time. Only turn that off if no user wrote the HTML |
| `use(promise)`, `useQuery`, `useSWR` | `UseTask(cancel => …, [id])` inside `<Suspense>`. For data that components share or that loads again after a save, a `Query`, see Effects and async |
| `React.memo(X)` | `[Memo]` on the component |
| `React.lazy` | `[Lazy] public Node X()` in a separate project, inside `<Suspense>`. What only that project needs, packages and CSS included, loads with it. A layout goes around the `<Suspense>`, so that it stays while a page loads. Shared code goes in a third project, as `public` components. The setting `FibraExperimentalSplitting` does it without separate projects, but it's experimental: only use it if the user asks (guide, "Load pages on demand") |
| `createContext`, `useContext` | a class, see below |
| React Router | `Fibra.Router`, see Pages |
| `createPortal` | `<Portal target={Document.Body}>`. Not for dropdown menus (`popover`, copy `samples/Menu`) or modals (`<dialog>` with `ShowModal()`, as in `samples/Routes`) |
| error boundary class | `<ErrorBoundary fallback={(error, reset) => <p>{error.Message}</p>}>` |
| `import styles from` | generated constants, see Styles |

Attributes have React's names (`className`, `htmlFor`, `onClick`), and wrong ones are compile errors.

**What can be a child:** elements, text, `char`, numbers, `Children`, lists of elements or nodes, and `null` for nothing. A list of strings can't. `children.Any()` says whether there are any: `{children.Any() ? children : "Feedback"}`.

## State

- **Never change state in place.** Equality is C# equality, so use records and `ImmutableList<T>` or `ImmutableArray<T>`, not `List<T>` or arrays (CSX1301).
- `UseState` and `UseReducer` take an optional `IEqualityComparer<T>` as the last argument, for example to skip renders when a new list has the same content. It doesn't make `List<T>` safe: a comparer of the content never sees a change in place. If state must be changed in place, pass `StateComparer.AlwaysChanged<List<int>>()`, which also turns off CSX1301. Deps and `[Memo]` still don't see such a change.
- **The updater form** `setCount(c => c + 1)` works only on a name from `var (count, setCount) = UseState(…)` in a `.csxm` file. Everywhere else (`.cs` files, a setter that came in as a prop) write `setCount.Update(c => c + 1)`.
- Use the updater after an `await`, in timers, and when setting twice in a row (CSX1303). It can't be `async`.
- Give the type when the first value doesn't: `UseState<string?>(null)`, `UseState<ImmutableList<Order>>([])`.
- `UseReducer<TState, TAction>(reduce, initial)`: records make good actions.
- **A setter as a prop** of type `Action<T>` is `onPick={setTab}`, if it comes from `UseState` in the same component. Everywhere else, such as in a longer expression or in a `.cs` file, write `setTab.Invoke`. If the types differ, write a lambda: `onPick={tab => setTab(tab)}` for a `Setter<int?>` and an `Action<int>`.

## Slow updates

- `var (isPending, startTransition) = UseTransition();` and `startTransition(() => setFilter(x))`: the old page stays usable while the new one renders. Transitions finish separately, unless they set the same state or come from the same `UseTransition`. A transition to `[Lazy]` content or new `UseTask` data keeps the old content instead of the `<Suspense>` fallback.
- An async one is `startTransition.Async(async () => { … })`. Passing an `async` function to `startTransition` itself is error CSX1304. State set after an `await` still belongs to the transition.
- `var shown = UseDeferredValue(text);` lags behind `text`. Pass it to the slow part, and mark that component `[Memo]`, or it renders with every key anyway.
- Never put the text of an `<input>` in a transition: the box would lag.
- Components can render more than once before anything shows, so rendering must not change anything outside, refs included.

## Effects and async

```csharp
// Order.cs
using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace MyApp;

public sealed record Order(int Id, string Name);

[JsonSerializable(typeof(ImmutableList<Order>))]
internal sealed partial class OrderJson : JsonSerializerContext;
```

```csharp
// OrderList.csxm
using System.Collections.Immutable;
using System.Net.Http.Json;

Node OrderPage(HttpClient http, int customerId) => (
  <ErrorBoundary fallback={(_, reset) => <p role="alert">The orders couldn't be loaded. <button onClick={reset}>Try again</button></p>}>
    <Suspense fallback={<p>Loading…</p>}><OrderList http={http} customerId={customerId}/></Suspense>
  </ErrorBoundary>
);

Node OrderList(HttpClient http, int customerId) {
  var orders = UseTask(cancel => http.GetFromJsonAsync($"api/orders/{customerId}", OrderJson.Default.ImmutableListOrder, cancel), [http, customerId]) ?? [];
  return <ul>{orders.Select(order => <li key={order.Id}>{order.Name}</li>)}</ul>;
}
```

- **Load data with `UseTask`** (since 0.3) and pass its token on: it's cancelled when the deps change or the component goes away. The code after it runs once the data is there. Until then the nearest `<Suspense>` above the component shows its fallback, and exceptions go to the `<ErrorBoundary>`. Neither can be in the component that calls it.
- To keep the old data while new data loads, change the state in the deps with `startTransition(() => setId(x))`. To load again, add a counter to the deps and count it up in a transition.
- Two `UseTask` calls in one component load one after the other. For both at once, use one call with `Task.WhenAll`. Never put an object that is new on each render in the deps, such as a list: it's an error after ten loads.
- **Data that several components need, or that changes after a save** (after 0.3): describe it once in a static field, `public static readonly Query<int, Order[]> Orders = new((id, cancel) => …);`, and read it with `UseTask(Data.Orders, id)`. Components with the same key share one request. `Data.Orders.Invalidate(id)` after a save loads again and keeps the old data until then; without an argument, it's for all keys. `Data.Orders.Preload(id)` loads early. `Query.Clear()` forgets all data, for logging out. For several values, the key is a tuple or a record. `Query<User>` has no key: `UseTask(Data.CurrentUser)`. For several queries in one component, use one call, or they load one after the other: `UseTask(async (data, cancel) => { var orders = data.Get(Data.Orders, id); var user = data.Get(Data.CurrentUser); return (await orders, await user); }, [id])`, with every `Get` before the first `await`. Never create a `Query` in a component.
- **To save a change to data in a `Query`** (after 0.4): `await Data.Orders.UpdateAsync(id, orders => [.. orders, order], () => Api.SaveAsync(order));` shows it at once in all components, saves, and loads again. Without a key, leave out `id`. The first function returns new data and doesn't change the old. The second must throw when the server refuses (`response.EnsureSuccessStatusCode()`): the change then goes away by itself, so only catch the exception to tell the user. Don't add `UseOptimistic` or `Invalidate`.
- If the component must change the data afterwards, keep it in state: an async effect, `UseEffect(async cancel => { … setOrders(await …); }, [customerId])`, or an action.
- For JSON, use a source-generated `JsonSerializerContext` as above, because publishing trims away what reflection needs. It must be in a `.cs` file.
- An effect with a cleanup returns an `Action`, or `null` for none. `Window.SetInterval`, `Window.SetTimeout` and `Window.Listen` return the action that stops them: `UseEffect(() => Window.SetInterval(Tick, 1000), Deps.Once)`. Type the parameter to get a typed event: `Window.Listen("keydown", (KeyboardEvent e) => …)`. Options go last: `new() { Capture = true }`.
- `Window.Listen` and `element.Listen` need `new() { Passive = false }` if the handler calls `PreventDefault` on a touch or wheel event. Browsers ignore the call otherwise.
- A `ResizeObserver` stops with `Dispose`: `var observer = new ResizeObserver(_ => …); observer.Observe(element); return observer.Dispose;`.
- `UseRef<HtmlDivElement>().Current` can be `null`, and so can `UseRef("a").Current`: C# can't tell that it has a first value.
- Elements have `ScrollIntoView(block: "nearest")`, `ScrollTo(x, y)` and `Dataset["zoom"]`, for `data-zoom`.
- For a value outside of the components: `UseSyncExternalStore(onChange => Window.Listen("resize", _ => onChange()), () => Window.InnerWidth)`. The first function subscribes and returns the action that unsubscribes. The second must return an equal value as long as nothing changed.
- For browser APIs without a binding: `Js.New("Intl.NumberFormat", "de", Js.Object(("style", "percent"))).Call("format", 0.5)`, or `Handle.Call(…)` on any browser object.
- For a JavaScript library with content on the page: `<JsComponent module="./map.js" json={MapJson.Default} props={new MapProps(city)} events={[JsEvent.On("click", (MapClick at) => …)]} ref={map}/>`, with `var map = UseRef<JsCommands>();` and `map.Current?.Call("zoomIn")`. The module exports `mount(element, props, host)`, which returns `{ update(props), unmount(), commands }` and calls `host.send("click", data)`. Records go through JSON, so list them in a `JsonSerializerContext` in a `.cs` file. In tests: `screen.StubModule("./map.js")`, before rendering. `docs/guide.md` in the Fibra repo has the whole example, and how to bundle npm packages.
- JavaScript's `Range` is `DomRange`. Copy several formats with `Window.Navigator.Clipboard.Write(ClipboardItem.Create(Blob.Create(html, "text/html"), Blob.Create(text)))`. Tests have a working clipboard.
- List every captured prop and local in the deps (CSX1003). Setters and refs can be left out.
- If an effect must read the latest value of something without starting again when it changes, put that part in an effect event and leave it out of the deps: `var onTick = UseEffectEvent(() => setTotal(t => t + step));`, then `UseEffect(() => Window.SetInterval(onTick, 1000), []);`. Lambdas with parameters need their types, and there can be two at most: `UseEffectEvent((string text) => …)`.
- Hooks go at the top level of a component or another hook, before any early `return` (CSX1001, CSX1002).

## Events and forms

- Handlers are `() => …`, `e => …`, a method, or an `async` version of these. `e` is typed: `e.Target.Value`, `e.Target.Checked`, `e.Key`, `e.PreventDefault()`.
- Declare handlers on your own components as `Action`, `Action<T>` or `Func<Task>`.
- `<form action={Save}>` takes a function, with `FormData` as an optional parameter: `async Task Save(FormData data)`, `data.Get("name")`, `data.GetFile("photo")`.
- For what the server answered, use `UseActionState`. Write the types out: `var (error, send, isPending) = UseActionState<string?, FormData>(async (last, data) => await Save(data), null);`, then `<form action={send}>`.
- A component inside a form, such as a shared button, knows whether it's being sent: `UseFormStatus().IsPending`. It doesn't see a form that it returns itself.
- To show a change before the server confirms it: `var (shown, show) = UseOptimistic<ImmutableList<Note>, Note>(notes, (all, note) => all.Add(note));`. Call `show(note)` only in an async form action, in `UseActionState`'s action or in `startTransition.Async(…)`, and set the real state at the end of it. After a failure there's nothing to undo. For data in a `Query`, use its `UpdateAsync` instead (Effects and async).

## Custom hooks

```csharp
// Toggles.csxm
public static class Toggles {
  public static (bool isOn, Action toggle) UseToggle(bool initial = false) {
    var (isOn, setIsOn) = UseState(initial);
    return (isOn, UseCallback(() => setIsOn.Update(on => !on), Deps.Once));
  }
}

Node Details(string summary, Children children) {
  var (isOpen, toggle) = Toggles.UseToggle();
  return (
    <div>
      <button aria-expanded={isOpen} onClick={toggle}>{summary}</button>
      {isOpen ? children : null}
    </div>
  );
}
```

The name must start with `Use`, in `.cs` files too, or its hooks are errors (CSX1002). A hook can return handlers and attributes for an element, which the caller spreads: `<div {...Presses.UsePress(Open)}>`. For SVG elements, they're `Html.SvgProps`.

```csharp
// Presses.cs
public static class Presses {
  public static Html.HtmlProps UsePress(Action onPress) => new() {
    onPointerDown = Html.onPointerDown.Of(e => { if (e.Button == 0) onPress(); }),
    ["aria-label"] = "Open",
  };
}
```

## Handles

To let a parent call something in a child, as with `useImperativeHandle`, the parent passes a ref, and the child fills it in a layout effect:

```csharp
// Map.csxm
public sealed record MapHandle(Action Reset);

Node Map(Ref<MapHandle>? handle = null) {
  var (zoom, setZoom) = UseState(1);

  UseLayoutEffect(() => {
    if (handle is null) return null;
    handle.Current = new(() => setZoom(1));
    return () => handle.Current = null;
  }, [handle]);

  return <button onClick={() => setZoom(zoom + 1)}>Zoom {zoom}</button>;
}

Node MapPage() {
  var map = UseRef<MapHandle>();
  return <><Map handle={map}/><button onClick={() => map.Current?.Reset()}>Reset</button></>;
}
```

## Contexts

```csharp
// Theme.csxm
public sealed record Theme(string Name);

public sealed partial class ThemeContext : Context<Theme> {
  public static Theme Default => new("light");
}

Node Toolbar() {
  var theme = ThemeContext.Use();
  return <p>The theme is {theme.Name}</p>;
}

Node ThemedPage() => <ThemeContext value={new Theme("dark")}><Toolbar/></ThemeContext>;
```

For shared state that changes, put the state in a provider component and give the context a record with the data and the functions that change it, wrapped in `UseMemo`. For data from a server, use a `Query` instead, which needs no context: `samples/Notes` is a complete example.

## Pages

With the package `Fibra.Router`, put `<Router>` around the app and choose the page with a `switch`. There's no route table, `<Route>`, `<Outlet>` or `useParams`.

```csharp
Node App() => <Router><nav><Link to="/orders">Orders</Link></nav><CurrentPage/></Router>;

Node CurrentPage() => Routing.UseAddress().Segments switch {
  [] => <HomePage/>,
  ["orders"] => <OrdersPage/>,
  ["orders", var id] => <OrderPage id={id}/>,
  _ => <NotFoundPage/>
};
```

- For an `int` or `Guid` prop, write `["orders", { AsInt: int id }]` or `["orders", { AsGuid: Guid id }]`. Other text doesn't match and goes on to the next arm. `["orders", int id]` doesn't compile, because segments are strings.
- A layout that pages share is a component with `Children children`: `["orders", var id] => <OrdersLayout><OrderPage key={id} id={id}/></OrdersLayout>`. It keeps its state while the pages in it change. The `key` gives each order its own state.
- `Routing.UseAddress()` has `Path`, `Segments`, `Query["page"]`, `Hash` and `WithQuery("page", "2")`. Its `Hash` has no `#`, but `Window.Location.Hash` does. Escape text that you put into a path: `$"/tags/{Uri.EscapeDataString(tag)}"`.
- `var navigation = Routing.UseNavigation();`, then `navigation.To("/orders", replace: true)` in a handler or an effect, not while rendering. For a page's own back button: `if (navigation.CanGoBack) navigation.Back(); else navigation.To("/orders");`.
- Unsaved changes: `var blocked = Routing.UseBlocker(hasChanges);`, then `{blocked is null ? null : <div role="alertdialog">… <button onClick={blocked.Proceed}>Leave</button> <button onClick={blocked.Stay}>Stay</button></div>}`. It covers links, `To`, the back button and closing the tab. Changing only the query or hash isn't leaving; for other cases, add `leaves: to => to.Segments is not ["orders", ..]`. After saving, use `navigation.To("/orders", force: true)`, because the state only changes with the next render. `samples/Routes` has a modal dialog for it.
- The router focuses the `<h1>` in `<main>` of each new page, for screen readers, so give pages both and don't write that yourself. To focus something else, such as a text box, do it in a layout effect of the page.
- `index.html` needs `<base href="/">`, and the server must answer unknown addresses with `index.html`.
- In a test: `var screen = new TestScreen(); Window.Location.Href = "/orders/5"; screen.Render(<App/>);`

## Lists

Each element in a list needs a `key` from its item, not its index. The analyzer (CSX1201) finds most missing ones. It doesn't look into a method that builds the element, as in `orders.Select(ToRow)`, so check those yourself.

## Styles

`Card.module.css` next to `Card.csxm` gives the constants `CardStyles.Card` and `CardStyles.IsOpen` for `.Card` and `.is-open`. There's no import. Join classes with a string: `className={isOpen ? $"{CardStyles.Card} {CardStyles.IsOpen}" : CardStyles.Card}`. `@keyframes fade-in` in that file gets a unique name too. `animation: fade-in 1s` in the same file finds it, and C# uses `CardStyles.Keyframes.FadeIn`. A custom property (`--enter: fade-in 1s`) doesn't find it. `:global(name)` keeps a name as it is. `composes: a b;`, also `from "./Other.module.css"` or `from global`, puts other classes into a class. Its constant then has several names, so only use it as a `className`. `index.html` needs one `<link rel="stylesheet" href="{project name}.styles.css">`. `url(img/a.png)` in any of these files is `wwwroot/img/a.png`: it counts from `wwwroot`, not from the CSS file, and has no `/` at the start.

Other `.css` files are bundled too, unchanged, in the order of their paths. If one must come after another, put numbers in the names: `01-base.css`. Styles of a `[Lazy]` project come after the app's, once it loads, and then stay. So two rules that set the same property on an element belong in one project.

## Markup details

- After a cast, wrap markup in parentheses: `(Node)(<p/>)` (CSX0009).
- Several elements in a row need a fragment, also in `return ( … )`: `<>…</>` (CSX0010).
- A comment between tags is `{/* … */}`.
- Lines of text are trimmed and joined as in JSX. Write `{" "}` for a space at a line's end.
- Names that are C# keywords need no `@` in markup: `<input checked/>`, `<label htmlFor="a">`.

## Check your work

1. `dotnet build` reports errors at their place in the `.csxm` file. Fix warnings too: they're mostly real bugs, such as missing deps.
2. Write tests with `Fibra.Testing`, in a `.csxm` file of an xUnit project (`dotnet new fibra-test`). They run the real renderer without a browser:

```csharp
// CounterTests.csxm
public class CounterTests {
  [Fact]
  public void CountsClicks() {
    var changes = new List<int>();
    var screen = Render(<Counter title="Clicks" onChange={changes.Add}/>);
    screen.GetByRole("button").Click();
    Assert.Equal("Clicked 1 times", screen.GetByRole("button").Text);
    Assert.Equal([1], changes);
    Assert.Empty(screen.Warnings);
  }
}
```

- Prefer `GetByRole("button", "Save")`, `GetByLabelText` and `GetByText`. `QueryBy…` returns null when there's nothing, and `await screen.FindBy…` waits for something that comes later.
- Actions: `Click`, `Type("Milk\n")`, `Clear`, `Press("Escape")`, `Select`, `Upload`, `DragTo(target)` (for elements with `draggable`), `DropFiles`.
- `screen.Warnings` has the renderer's warnings, such as missing or duplicate keys. Printing `screen` shows the HTML.
- Replace what a `Query` loads, on one screen, before `Render` (after 0.4): `new TestScreen().Stub(Data.CurrentUser, user).Stub(Data.Orders, id => [new Order(id, "Tea")])`. The function can also return a task, or throw to test an error. Calling it again is for the next load, such as after `Invalidate`. `.StubSave(Data.Orders)` replaces the save of `UpdateAsync`, and keeps what was saved in the stubbed data. Pass a function that throws, or returns a task, to test an error or the page during the save.
- Replace a server with an `HttpMessageHandler`, as `samples/Notes/Tests/FakeServer.cs` does.
- To see why a component renders too often, press Alt+Shift+D in the running app (not in Release builds): DevTools shows what changed, and whether `[Memo]` would help. Its Record button lists each update with the components that rendered and their times, and Reload and record starts with the first render of the page. Simple state and props can be changed there. The link under a component's name opens its file in the editor.
- Layout and CSS files aren't simulated. For those, run the app with `dotnet watch` and look at it in a browser: it shows saved changes without a restart, and components keep their state unless their hooks change. Tests that run in a browser should use a Release build (`-c Release`), because a Debug build is much slower.
