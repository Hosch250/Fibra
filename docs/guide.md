# Fibra guide

The practical side of Fibra. [The readme](../README.md) introduces it, and [the spec](../SPEC.md) has the full design.

## Samples

Requires the .NET 11 SDK. The `wasm-tools` workload isn't needed.

```
dotnet run --project samples/Counter
```

Each sample teaches one thing. This is a good order to read them in:

| Project to run | Teaches |
|---|---|
| `samples/Counter` | a component with state |
| `samples/Events` | the shapes of an event handler |
| `samples/Forms` | functions as a form's actions |
| `samples/Hooks` | each hook, in a small demo |
| `samples/Browser` | listeners, elements, measuring and animation, and functions as a ref |
| `samples/Menu` | a dropdown menu with a popover, which the browser places, shows on top and closes |
| `samples/Todo/App` | an app of several components, with a reducer, styles and [tests](../samples/Todo/Tests) |
| `samples/Routes` | pages, links, a shared layout, state in the address, and asking before leaving a page |
| `samples/Lazy/App` | code that is downloaded when it's needed, and what to show until then |
| `samples/Editor` | [a JavaScript library](#use-a-javascript-library) from npm, ProseMirror, with a toolbar in Fibra |
| `samples/Notes/Server` | loading and saving data that components share, and an ASP.NET Core server, with [tests](../samples/Notes/Tests) that stand in for it |
| `samples/Packages/Shop` | a component library, `Acme.Ui`, that an app gets from a NuGet package |

For `Notes`, open the address that the server prints. Run the tests with `dotnet test samples/Todo/Tests` and `dotnet test samples/Notes/Tests`.

`Editor` needs Node, and isn't in `Fibra.slnx` for that reason.

`Packages` uses the Fibra packages instead of this repo's projects, so it isn't in `Fibra.slnx`. Pack first, and again after each change to Fibra or `Acme.Ui`:

```
dotnet build samples/Packages/pack.proj
dotnet run --project samples/Packages/Shop
```

## Browsers

Each change to Fibra is tested in Chromium (the base of Chrome and Edge), Firefox and WebKit (the engine of Safari). Safari itself isn't tested. A few things differ between them, also without Fibra:

- **Safari doesn't focus a button when it's clicked.** If something gives the focus back later, such as a menu that closes, focus the button in its `onClick`. `samples/Menu` does.
- **Safari only lets a page use the clipboard right after a click.** Do one thing with it per click.
- **An element that the app removes while it's being dragged gets no `dragend`,** in any browser. If a drop moves it to another list, clean up in `onDrop`.

## Hot reload

Run an app with `dotnet watch` instead of `dotnet run`, and each change that you save to a `.csxm`, `.cs` or `.css` file shows on the page at once:

```
dotnet watch --project samples/Counter
```

- Components keep their state. One whose hooks you change starts over, and so does one where you change the first value of a `UseState`.
- Edited components run their effects again, also those with `Deps.Once`.
- After an exception, correct the code and save. The page comes back with the state it had. An `<ErrorBoundary>` keeps the rest of the page in place until then.
- Some changes make `dotnet watch` build again and load the page again, such as renaming a component, or other props for a component in a library project. Press Ctrl+R in the terminal to do that yourself, for example after a change to `Program.cs`.

In **VS Code** with [the extension](#edit-in-vs-code), F5 does the same, and breakpoints work too. That needs Edge or Chrome. While a `.cs` file is open, F5 needs a `.vscode/launch.json`, which a new app has. In an older app, open a `.csxm` file first.

In **Visual Studio**, F5 does the same, and breakpoints work too. That needs Edge or Chrome, which you can choose next to the start button. In Firefox, start with Ctrl+F5 instead: hot reload works, but breakpoints don't. After an edit, choose Hot Reload (Alt+F10). The menu next to that button can turn it on for each save.

In **Rider** with [the plugin](#edit-in-rider), Debug does the same, and breakpoints work too. After an edit, choose "Apply changes" at the top of the editor. If Rider opens the run configuration instead of starting the app, choose Edge or Chrome there. Run works the same way, without breakpoints. Rider sometimes misses an edit, although it says "Applied". The next edit brings both. To see each save without "Apply changes", add a configuration of the type `dotnet-watch` under Run > Edit Configurations, and choose the project there.

Fibra apps download two of Blazor's packages, because Visual Studio and Rider look for them before they change running code. Nothing of them is in the published app.

For Visual Studio and Rider, a new app from the template is ready. In an older app, add `Properties/launchSettings.json`, with a port of your own:

```json
{
  "profiles": {
    "MyShop": {
      "commandName": "Project",
      "launchBrowser": true,
      "applicationUrl": "http://localhost:5117",
      "inspectUri": "{wsProtocol}://{url.hostname}:{url.port}/_framework/debug/ws-proxy?browser={browserInspectUri}",
      "environmentVariables": { "ASPNETCORE_ENVIRONMENT": "Development" }
    }
  }
}
```


### Breakpoints when your own server serves the app

An app that calls its own ASP.NET Core server, such as `samples/Notes`, has to run from that server. For breakpoints in the app's code, the server needs .NET's debugging proxy, which `dotnet run` on the app alone brings by itself. Add the package `Microsoft.AspNetCore.Components.WebAssembly.Server` to the server, and this to its `Program.cs`, before `UseHttpsRedirection`:

```csharp
if (app.Environment.IsDevelopment()) {
#pragma warning disable ASPDEPR011 // Fibra's debugging still needs it
  app.UseWebAssemblyDebugging();
#pragma warning restore ASPDEPR011
}
```

In VS Code, set `project` in `.vscode/launch.json` to the server's project:

```json
{ "type": "fibra", "request": "launch", "name": "My app", "project": "${workspaceFolder}/Server/Server.csproj" }
```

**This won't work on .NET 12.** Microsoft made `UseWebAssemblyDebugging` obsolete in .NET 11, because Visual Studio and VS Code start Blazor's debugger themselves. In .NET 12 it still compiles but does nothing, so breakpoints stop working without an error.

## DevTools

While you develop, press Alt+Shift+D in the app, or click "Fibra DevTools" in the corner. A panel shows the components on the page, how often each has rendered, and for the selected one:

- its props, hooks and contexts, with their values;
- why it rendered last, such as "State search changed", with the old and the new value;
- whether `[Memo]` would have skipped that render.

You can change state from `UseState` and props there, if they're text, numbers, `bool` or enums: type a value and press Enter. Escape takes back what you typed. A changed prop lasts until the component above renders again, because that sets it too.

The link under its name, such as `OrderRow.csxm:12`, opens its code in the editor that you started the app from. To use another one, choose it from the list at the top of the panel. Visual Studio can't be opened from a page, so there a click copies the path of the file. Rider's links need a build of the solution, as Rider makes. Without one, a click copies the path too.

**Pick in page** goes the other way: click something in the app, and its component is selected. That click doesn't reach the app. Escape ends it.

**Record** lists each update of the page under **Renders**, until you press it again: what asked for it, such as "Click in \<OrderRow>", and which components rendered, why, and how long their code took. Renders that `[Memo]` would have skipped have a hollow bar. Click a component to see it in the tree. A Debug build is much slower than a published app, so compare the times with each other. To see the first render of the page too, press **Reload and record**.

**Highlight renders** flashes each component on the page when it renders, while the panel is open.

There's nothing to install, and published apps don't have it. To turn it off, add `<FibraDevTools>false</FibraDevTools>` to a `<PropertyGroup>` in the project.

## Styles

Put `Card.module.css` next to `Card.csxm`, and its class names become constants: `.is-open` is `CardStyles.IsOpen`. Renaming the constant also renames the class. The names in the bundle are unique, so components can't clash. `index.html` loads the styles of the app and its libraries with one link, named after the app's project:

```html
<link rel="stylesheet" href="TodoSample.styles.css">
```

The names of `@keyframes` are unique too, and `animation` in the same file finds them:

```css
/* Spinner.module.css */
.spinner { animation: spin 1s linear infinite; }
@keyframes spin { to { rotate: 360deg; } }
```

In C#, that animation is `SpinnerStyles.Keyframes.Spin`:

```csharp
<div style={new() { animation = $"{SpinnerStyles.Keyframes.Spin} {seconds}s linear infinite" }}/>
```

To share an animation between components, put its `@keyframes` in an ordinary `.css` file, where names stay as they are. A name in a custom property, such as `--enter: spin 1s`, isn't changed either, so it doesn't find the animation of a `.module.css` file.

**`composes`** makes a class of others, so that the markup only needs one:

```css
/* Button.module.css */
.button { padding: 8px; }
.primary { composes: button; composes: shadow from "./Effects.module.css"; background: navy; }
```

`className={ButtonStyles.Primary}` now sets all three classes. `from global` takes a class of an ordinary `.css` file. The rule has to be for a class and nothing else, so `.primary:hover` can't have it. If two of the classes set the same property, the rule that comes later wins. In one file, that's the order you see. Files are in alphabetical order, so with `from`, don't count on it.

**Images and fonts** go into `wwwroot`, and `url(…)` counts from there, not from the CSS file. This is `wwwroot/img/paper.png`, in an app and in a library:

```css
.card { background: url(img/paper.png); }
```

Leave out the `/` at the start, or it breaks when the app is served from a folder, such as `example.com/shop/`. When the file is missing, the build and the editor warn (CSX0403).

See [the spec](../SPEC.md#512-styles-css-files-next-to-components) for global styles and the details.

## Pages and links

`Fibra.Router` is a package of its own. Apps from the template have it; add it to others with `dotnet add package Fibra.Router`. The address chooses the page, with a C# `switch`:

```csharp
Node App() => (
  <Router>
    <nav><Link to="/">Home</Link> <Link to="/orders">Orders</Link></nav>
    <CurrentPage/>
  </Router>
);

Node CurrentPage() => Routing.UseAddress().Segments switch {
  [] => <HomePage/>,
  ["orders"] => <OrdersPage/>,
  ["orders", var id] => <OrderPage id={id}/>,
  _ => <NotFoundPage/>
};
```

- **Numbers and Guids:** `["orders", { AsInt: int id }] => <OrderPage id={id}/>` gives the page an `int`, and only matches when that part is a whole number. `{ AsGuid: Guid id }` does the same for a `Guid`. Anything else goes on to the next line of the `switch`.
- **There's no `Outlet`.** The page appears where `<CurrentPage/>` is. For a layout that several pages share, write a component with `children`, such as `["orders"] => <OrdersLayout><OrdersPage/></OrdersLayout>`. It keeps its state while its pages change.
- `address.Query["page"]` reads `?page=2`, and `<Link to={address.WithQuery("page", "3")}>` changes it.
- `Routing.UseNavigation().To("/orders")` goes somewhere from code. For a page's own back button, `CanGoBack` says whether `Back()` stays in the app.
- **Unsaved changes:** `var blocked = Routing.UseBlocker(hasChanges);` holds the page. When the user wants to leave, `blocked` isn't `null` anymore: ask them, and call `blocked.Proceed()` or `blocked.Stay()`. After saving, go on with `navigation.To("/orders", force: true)`. `samples/Routes` does this with a dialog.
- **Screen readers:** a new page's `<h1>` gets the focus, so that they read it. Put the page into `<main>`, and give each one an `<h1>`.
- `index.html` needs `<base href="/">`, or the app's folder, such as `<base href="/shop/">`. On your server, answer unknown addresses with `index.html`; in ASP.NET Core that's `app.MapFallbackToFile("index.html")`.

See [the spec](../SPEC.md#513-routing-fibrarouter) for the details.

## Load data

`UseTask` loads data in the component that shows it. The code after it runs once the data is there:

```csharp
Node Orders(int customerId) {
  var orders = UseTask(cancel => Api.GetOrdersAsync(customerId, cancel), [customerId]);
  return <ul>{orders.Select(order => <li key={order.Id}>{order.Name}</li>)}</ul>;
}

// around it
<ErrorBoundary fallback={(error, reset) => <button onClick={reset}>Try again</button>}>
  <Suspense fallback={<p>Loading…</p>}><Orders customerId={id}/></Suspense>
</ErrorBoundary>
```

- **Keep the old data while new data loads:** change the state in a transition. Otherwise the fallback shows again each time.

  ```csharp
  var (isPending, startTransition) = UseTransition();
  <button onClick={() => startTransition(() => setId(next))}>Next customer</button>
  ```

- **Load again,** such as after a change: add a counter to the deps, and count it up in a transition.
- **Load two things at once** with `Task.WhenAll` in one `UseTask`. Two calls in one component load one after the other.
- **Each component loads for itself.** If several need the same data, [share it](#share-loaded-data).

To load after something the user does, such as saving, use a form action or `startTransition.Async` instead. [The Hooks sample](../samples/Hooks/Loading.csxm) has a small example, with a slow server.

### Share loaded data

When several components need the same data, or it should load again after a save, describe it once with a `Query`. It gets the function that loads the data for a key:

```csharp
// Data.cs
public static class Data
{
    public static readonly Query<int, Order[]> Orders = new((customerId, cancel) => Api.GetOrdersAsync(customerId, cancel));
    public static readonly Query<User> CurrentUser = new(cancel => Api.GetUserAsync(cancel)); // without a key
}
```

Components read it with `UseTask`, also inside a `<Suspense>` and an `<ErrorBoundary>`:

```csharp
var orders = UseTask(Data.Orders, customerId); // without a key: UseTask(Data.CurrentUser)
```

Two of these in one component load one after the other. To load several at once, read them in one function:

```csharp
var (orders, user) = UseTask(async (data, cancel) => {
  var orders = data.Get(Data.Orders, customerId);
  var user = data.Get(Data.CurrentUser);
  return (await orders, await user);
}, [customerId]);
```

- **Call `Get` for all of them before the first `await`.** `return (await data.Get(…), await data.Get(…))` loads one after the other.
- **When one of them changes,** the function runs again. What hasn't changed isn't loaded again, but other requests in the function are.
- **The key of one can come from another:** `await` the first, and pass what you need from it to the next `Get`.

This applies to all queries:

- **One request for all:** components with the same key share the data.
- **To save a change,** use [`UpdateAsync`](#save-a-change), which shows it at once.
- **When the data has changed in another way,** call `Data.Orders.Invalidate(customerId)`, or `Data.Orders.Invalidate()` for all customers. Components that show the data load it again, and keep the old data until the new is there.
- **Load early** with `Data.Orders.Preload(customerId)`, such as when the pointer moves over a link: `<Link to={address} onMouseEnter={() => Data.Orders.Preload(id)}>`.
- **Going back to a page** shows its data at once, and loads it again in the background if it's older than ten seconds. Data that nothing shows is kept for five minutes. Change that with `new(…) { KeepFor = TimeSpan.FromMinutes(1) }`.
- **For several values,** use a tuple or a record as the key: `Query<(int Customer, int Page), Order[]>`, and `UseTask(Data.Orders, (customerId, page))`.
- **After logging out,** call `Query.Clear()`. It forgets the data of all queries, so that the next user doesn't see it.
- **If the first load fails,** the `<ErrorBoundary>` shows its fallback, and only its `reset` loads again. `Invalidate` doesn't.
- **If loading again fails,** the old data stays, and the error goes to the console.
- **In tests,** each `TestScreen` has its own data, and can [replace what a query loads](#replace-loaded-data-in-a-test). Call `Invalidate`, `Preload` and `UpdateAsync` inside `screen.Act(…)`.

### Save a change

`UpdateAsync` shows a change at once, in all components that use the data. Then it saves, and loads the data again:

```csharp
async Task Add(Order order) {
  try {
    await Data.Orders.UpdateAsync(customerId,
      orders => [.. orders, order],        // on the page at once
      () => Api.SaveOrderAsync(order));    // then saved
  } catch (HttpRequestException) {
    setError("The order couldn't be saved.");
  }
}
```

- **Without a key,** leave out the first argument: `Data.CurrentUser.UpdateAsync(user => user with { Name = name }, () => …)`.
- **The save has to throw when it fails.** `HttpClient` only does that for a refused request if you call `response.EnsureSuccessStatusCode()`. The change then goes away by itself, and you tell the user.
- **Return new data** from the first function, as with state. Don't change the old.
- **The `await` ends with the save.** The data loads again after that, and the change stays on the page until then.

[The Notes sample](../samples/Notes/App/Data.cs) does this. For data that isn't in a query, use `UseOptimistic`.

## Load pages on demand

An app downloads all its code before it shows anything. To load part of it later, put that part in a library project, and mark the components that the app uses from it with `[Lazy]` and `public`:

```csharp
// Reports/ReportsPage.csxm
[Lazy]
public Node ReportsPage(int year) => <h1>Reports for {year}</h1>;

// in the app
<Suspense fallback={<p>Loading…</p>}><ReportsPage year={2026}/></Suspense>
```

In the app's own project, `[Lazy]` has no effect, and you get a warning, except with [an experimental setting](#experimental-let-publishing-split-the-app). The library's packages and styles load with it, unless the app uses them too. [samples/Lazy](../samples/Lazy) also shows what to do when the download fails, and how to start it early.

- **Start with the biggest part.** Publish the app and compare the sizes of the `.wasm.br` files in `wwwroot/_framework`. Small pages aren't worth a project.
- **Keep pages that share a lot of code in one project.** Otherwise, what they share needs another project.
- **Code that both sides use** goes in a third project, which both refer to. Its components must be `public`. The types of a lazy component's props belong there too.
- **An error stays when the page changes.** An `<ErrorBoundary>` around all the pages remains in place from one to the next, so a page that couldn't be loaded hides the one after it. Give the boundary a `key` for each page, or let its fallback call `reset` when the address changes.
- **Moving styles to another project changes their order.** A library's styles come before the app's, and those of a lazy library come last. If two rules set the same property on an element, keep them in the same project.

### Experimental: let publishing split the app

With this in the app's project file, `[Lazy]` also works on components in the app itself, without a library project:

```xml
<FibraExperimentalSplitting>true</FibraExperimentalSplitting>
```

Publishing then moves the code of each `[Lazy]` component, and the packages that only it needs, out of the first download. `dotnet run` doesn't split anything, so test the published app too.

It's experimental: it may change, and a new .NET SDK can break it. All the app's styles still load at the start, and so do all types in a `JsonSerializerContext` that the whole app uses. A library project can do better on both. It needs trimming, which is on by default, and doesn't work with AOT.

## Experimental: compile ahead of time (AOT)

The browser runs much of an app's C# through an interpreter. .NET can also compile it to WebAssembly when you publish. Install the tools once with `dotnet workload install wasm-tools`, and add this to the app's project file:

```xml
<RunAOTCompilation>true</RunAOTCompilation>
```

**Not every app runs with it.** The compiler in .NET 11 has bugs that show only in the browser, and the build gives no warning. Of the four samples we tried, `Todo` and `Routes` start, but `Lazy` and `Hooks` don't. So try every part of the published app, and do it again after each change of the .NET SDK.

In [the benchmark](../benchmarks/README.md), it does this:

| | Without AOT | With AOT |
|---|---|---|
| Create 1,000 rows | 26.9 ms | 16.4 ms |
| Create 10,000 rows | 209 ms | 110 ms |
| Type into one of 200 fields | 4.6 ms | 1.8 ms |
| Start, without a network | 183 ms | 209 ms |
| Download, compressed | 1.77 MB | 2.70 MB |

- **It fits** apps that people keep open and that update a lot at once. For most others, the smaller download matters more.
- **`[Lazy]` helps less,** because the compiled code of lazy libraries is in the first download too.
- **Publishing takes longer.** `dotnet run` and hot reload don't use AOT.

## Use a JavaScript library

`<JsComponent>` gives an element to a JavaScript module, such as an editor, a map or a chart. Fibra never touches what's inside:

```js
// wwwroot/map.js
export function mount(element, props, host) {
  const map = createMap(element, props.place);
  map.onclick = e => host.send("click", { x: e.x, y: e.y });
  return {
    update(props) { map.show(props.place); },
    unmount() { map.destroy(); },
    commands: { zoomIn() { map.zoom++; }, getZoom: () => map.zoom },
  };
}
```

```csharp
// CityMap.csxm
Node CityMap(string city) {
  var map = UseRef<JsCommands>();
  return (
    <>
      <button onClick={() => map.Current?.Call("zoomIn")}>Zoom in</button>
      <JsComponent module="./map.js" json={MapJson.Default} props={new MapProps(city)}
                   events={[JsEvent.On("click", (MapClick at) => Console.WriteLine(at.X))]} ref={map} className="map"/>
    </>
  );
}
```

```csharp
// MapTypes.cs
record MapProps(string Place);
record MapClick(double X, double Y);

[JsonSerializable(typeof(MapProps))]
[JsonSerializable(typeof(MapClick))]
partial class MapJson : JsonSerializerContext;
```

- **Values** are copied as JSON, with names in camel case. `byte[]` is a `Uint8Array` in JavaScript. Functions can't be passed: use events and commands. Text, numbers and `byte[]` need no `json`. The context must be in a `.cs` file.
- **A command can return something,** also a promise: `var zoom = await map.Current!.Call<double>("getZoom");`.
- **Props that come from the module's own events can be behind** what the user has typed since. In `update`, don't replace the text of an editor with them.
- **React components work too:** call `createRoot(element).render(…)` in `mount` and `update`, and `root.unmount()` in `unmount`. This suits a few complex ones, such as a data grid. Each is a React app of its own, and Fibra components can't go inside.

**Packages from npm** need a bundler, because browsers can't load them by name. This makes `wwwroot/dist/map.js` of `Scripts/map.js` when the app is built. `Scripts` has the `package.json` with the packages and `esbuild`, and its `build` script is `esbuild map.js --bundle --format=esm --minify --outdir=../wwwroot/dist`:

```xml
<Target Name="BundleScripts" BeforeTargets="AssignTargetPaths;ResolveProjectStaticWebAssets" DependsOnTargets="BuildScripts">
  <ItemGroup>
    <Content Remove="wwwroot/dist/**" />
    <Content Include="wwwroot/dist/**" />
  </ItemGroup>
</Target>
<!-- Not when an editor only looks at the project, which can happen during a build. -->
<Target Name="BuildScripts" Condition="'$(DesignTimeBuild)' != 'true'" Inputs="Scripts/map.js;Scripts/package.json;Scripts/package-lock.json" Outputs="wwwroot/dist/map.js">
  <Exec Command="npm ci" WorkingDirectory="Scripts" />
  <Exec Command="npm run build" WorkingDirectory="Scripts" />
</Target>
```

The component's `module` is then `./dist/map.js`. Leave `wwwroot/dist` and `node_modules` out of Git. [samples/Editor](../samples/Editor) does all of this.

**In tests,** JavaScript doesn't run. Add a stand-in for the module before rendering:

```csharp
var screen = new TestScreen();
var module = screen.StubModule("./map.js").OnCommand("getZoom", _ => 3);
screen.Render(<CityMap city="Rome"/>);
Assert.Equal("Rome", module.Component.Props<MapProps>().Place);
module.Component.Send("click", new MapClick(1, 2));
```

See [the spec](../SPEC.md#514-javascript-components-jscomponent) for the details.

## Let the caller choose the element

A tag's name can't be a variable, as in `<Component>` with `as="section"` in React. But each tag is also a method, and a component can take that as a prop:

```csharp
public delegate Element Tag(Html.HtmlProps? props, params Node?[] children);

Node Panel(Tag tag, string? className = null, Children children = default) =>
  tag(new() { className = $"glass {className}" }, <>{children}</>);

Node Page() => <Panel tag={Html.section}>Hello</Panel>;
```

This fits tags that have only the common attributes, such as `section`, `aside` and `article`. Others, such as `div` and `h2`, have a props type of their own, so `Html.div` is a compile error here. For those, choose with a `switch`:

```csharp
Node Heading(int level, Children children) => level switch {
  1 => <h1>{children}</h1>,
  2 => <h2>{children}</h2>,
  _ => <h3>{children}</h3>
};
```

## Test your components

`Fibra.Testing` renders components without a browser, and finds elements as React Testing Library does. Tests are `.csxm` files in an xUnit, NUnit or MSTest project:

```csharp
public class CounterTests {
  [Fact]
  public void CountsClicks() {
    var screen = Render(<Counter/>);
    screen.GetByRole("button", name: "Click me").Click();
    Assert.Equal("Current count: 1", screen.GetByText(t => t.StartsWith("Current")).Text);
  }
}
```

- **Find elements** by role, label, text, placeholder, value, alt text, title or test id. `GetBy…` throws when there isn't exactly one, `QueryBy…` returns null when there's none, and `await screen.FindBy…` waits for it.
- **Use them** with `Click`, `Type`, `Clear`, `Press`, `Select`, `Upload`, `Hover` and more.
- **Drag** with `card.DragTo(column)`, for elements with `draggable`, and drop files with `zone.DropFiles(TestFile.Create("a.txt", "Hi"))`. If your app drags with pointer events instead, it depends on where things are on the page. A test has no layout, so use a real browser for that.
- **Prepare the page** by creating it first: `var screen = new TestScreen();`, then for example `Window.LocalStorage.SetItem(…)`, then `screen.Render(<App/>)`.
- **To make a test project,** go to the folder that has your app's folder in it. The template uses xUnit:

  ```
  dotnet new fibra-test -n MyApp.Tests
  dotnet add MyApp.Tests reference MyApp
  dotnet test MyApp.Tests
  ```

  Components are internal unless they say `public`. Apps and libraries from the templates let the project with their name and `.Tests` use them anyway. For other names, and in older projects, add `<InternalsVisibleTo Include="…" />` to the app's project file.

### Replace loaded data in a test

`Stub` sets what a [`Query`](#share-loaded-data) loads, on that screen only, so tests don't need a server and can run in parallel:

```csharp
var screen = new TestScreen()
  .Stub(Data.CurrentUser, new User("Ana"))
  .Stub(Data.Orders, customerId => [new Order(customerId, "Tea")]);
screen.Render(<App/>);
```

- **To test an error,** throw in the function: `id => throw new HttpRequestException()`.
- **To test the fallback,** return a task that the test finishes. With `var answer = new TaskCompletionSource<Order[]>();`, that's `_ => answer.Task`, and later `screen.Act(() => answer.SetResult([]))`.
- **To test a save,** add `.StubSave(Data.Orders)`. `UpdateAsync` then doesn't call your save function, and what it saved stays in the stubbed data.
- **To test a save that fails,** pass a function that throws: `.StubSave(Data.Orders, () => throw new HttpRequestException())`. It can also return a task that the test ends, to look at the page during the save.
- **To check what is sent to the server,** don't stub the save, and [stand in for the server](../samples/Notes/Tests/FakeServer.cs) instead.
- **To test other changes,** call `Stub` again with the new data. It's there after an `Invalidate`.

### Tests in `.cs` files

Tests that render something are `.csxm` files because they contain markup, which only the CSX compiler understands. Use `.cs` for the rest, such as [a stand-in for a server](../samples/Notes/Tests/FakeServer.cs). A `.cs` file can render too, by calling the method that a tag compiles to, but that gets clumsy once there are children:

```csharp
var screen = Render(<Greeting name="Ann"/>);            // .csxm
var screen = Render(Greeting.Create(name: "Ann"));      // .cs
```

`dotnet test` runs both kinds. So does the Test Explorer of C# Dev Kit in VS Code, where clicking a test opens it in its `.csxm` file.

There's no layout, and CSS files aren't loaded, so an element that only a class hides counts as visible. See [the tests of the Notes sample](../samples/Notes/Tests/NotesAppTests.csxm) for more examples, and [the spec](../SPEC.md#10-testing-fibratesting) for the details.

## Languages

Numbers, dates and currencies are formatted for the browser's language. `Fibra.Culture.Set("pl-PL")` switches to another one and renders everything again.

**If your app lets people switch languages, add this to its project file:**

```xml
<PropertyGroup>
  <BlazorWebAssemblyLoadAllGlobalizationData>true</BlazorWebAssemblyLoadAllGlobalizationData>
</PropertyGroup>
```

Without it, .NET downloads only one file of formats, chosen by the browser's language at startup:

| Browser's language | Languages with the right formats |
|---|---|
| English, or French, Italian, German or Spanish as spoken in the main country (`fr`, `fr-FR`) | English, French, Italian, German, Spanish |
| Chinese, Japanese, Korean | English, Chinese, Japanese, Korean |
| any other | about 45 languages: all that .NET has for the browser, except Chinese, Japanese and Korean |

Switching to a language outside that file gives no error, but the formats stay those of another language: `PLN9.50` instead of `9,50 zł`. With the setting, all of these languages work at once, about 50 in total, and the download is 1.6 MB instead of 0.6 to 1.2 MB, before compression.

## Projects and packages

The packages are on [nuget.org](https://www.nuget.org/packages/Fibra.Sdk). Install the templates once:

```
dotnet new install Fibra.Templates
```

`dotnet new fibra -n MyShop` then creates an app, and `dotnet new fibra-lib -n Acme.Ui` a component library. `dotnet new fibra-test -n MyShop.Tests` creates [a test project](#test-your-components). The `Directory.Build.rsp` in each makes `dotnet build` describe errors in terms of the markup. To get that in another project, copy it and the `.fibra` folder from a new one. [The notes](../src/Fibra.Templates/NOTES.md) say how the templates work, and how to try a change to them.

Without the templates:

- An app is `<Project Sdk="Fibra.Sdk/0.5.0">`, like [Shop](../samples/Packages/Shop/Shop.csproj).
- A library uses `Microsoft.NET.Sdk` with a `PackageReference` to `Fibra.Sdk`, like [Acme.Ui](../samples/Packages/Acme.Ui/Acme.Ui.csproj). `dotnet pack` makes a package that apps can add with `dotnet add package`.
- A test project uses `Microsoft.NET.Sdk` with a `PackageReference` to `Fibra.Sdk`, `Fibra.Testing` and your test framework. If the path of your app has a space in it, set `StaticWebAssetsEnabled` to `false` there: the .NET SDK has a bug with that.

## Move a React app

There's no automatic converter: types, npm packages and small differences between JavaScript and C# need decisions. A report says what an app uses, and what has no counterpart in Fibra. It needs Node 21 or newer, and only reads files:

```
node .claude/skills/migrate-from-react/scripts/report.mjs <folder with package.json>
```

[The skill](../.claude/skills/migrate-from-react/SKILL.md) next to it describes the whole way, for people and for Claude. To use it with Claude Code in your app's folder, copy `migrate-from-react` and `fibra` from `.claude/skills` into the `.claude/skills` folder there, and ask Claude to move the app to Fibra.

## Come from Blazor

Both run C# in the browser with .NET WebAssembly. In Fibra, a component is a function that runs again on each change, and not a class whose fields change:

```csharp
// Counter.csxm
Node Counter(int start = 0, Action<int>? onChange = null) {
  var (count, setCount) = UseState(start);

  void Add() {
    setCount(count + 1);
    onChange?.Invoke(count + 1);
  }

  return <button onClick={Add}>Clicked {count} times</button>;
}
```

| Blazor | Fibra |
|---|---|
| `[Parameter]` | a parameter of the function |
| a field, `StateHasChanged()` | `UseState`. Setting it renders again |
| `EventCallback<T>` | `Action<T>` |
| `@bind="name"` | `value={name} onChange={e => setName(e.Target.Value)}` |
| `ChildContent`, `RenderFragment` | `Children children` |
| `@if`, `@foreach`, `@key` | `{isOpen ? <Menu/> : null}`, `{rows.Select(row => <RowView key={row.Id} row={row}/>)}` |
| `OnInitializedAsync` | [`UseTask`](#load-data) to load data |
| `OnAfterRenderAsync`, `Dispose` | `UseEffect`, which can return its cleanup |
| `ShouldRender` | `[Memo]` |
| `CascadingValue` | a context, as below |
| `@page "/orders/{id:int}"` | [a `switch` over the address](#pages-and-links) |
| `Card.razor.css` | [`Card.module.css`](#styles) |
| `IJSRuntime` | typed browser APIs, such as `Window.LocalStorage`, and [`JsComponent`](#use-a-javascript-library) |
| bUnit | [`Fibra.Testing`](#test-your-components) |

**State is never changed in place.** `rows.Add(row)` on a `List<Row>` doesn't show. Use records and `ImmutableList<Row>`, and `setRows(rows.Add(row))`.

### Where do services go?

There's no dependency injection, and most apps don't need it. Pass a service as a prop, or through a context when many components use it:

```csharp
// Services.cs
public sealed record Services(HttpClient Http, Cart Cart);

public sealed partial class ServicesContext : Context<Services> {
  public static Services Default => throw new InvalidOperationException("Program.cs has to provide the services.");
}

// Program.cs
var http = new HttpClient { BaseAddress = new(Window.Location.Origin) };
var services = new Services(http, new Cart());
Fibra.Dom.CreateRoot("#app").Render(ServicesContext.Create(services, [App.Create()]));

// In a component
var cart = ServicesContext.Use().Cart;
```

- **In tests,** render the component inside a `<ServicesContext value={…}>` with other services.
- **Data from a server** that components share belongs in a [`Query`](#share-loaded-data).
- **If a library needs dependency injection,** add the package `Microsoft.Extensions.DependencyInjection`, build the services in `Program.cs`, and give them to the context.

### What Fibra doesn't have

- **Rendering on the server.** Fibra only runs in the browser.
- **Blazor's components,** also those of libraries. Razor components don't work in Fibra.
- **`EditForm` and its validation.** Use the browser's own, such as `required` and `type="email"`, or check the values in your code.

## Edit in VS Code

[The extension](https://marketplace.visualstudio.com/items?itemName=fibra.fibra-vscode) is for `.csxm` files, with completion, errors and quick fixes, navigation, rename, formatting and Emmet abbreviations. [Its readme](../editors/vscode/README.md) has the details. Search for "Fibra" in the Extensions view, or run:

```
code --install-extension fibra.fibra-vscode
```

## Edit in Visual Studio

[The extension](https://marketplace.visualstudio.com/items?itemName=fibra.visualstudio) has the same features for Visual Studio 2026, 18.11 or newer. Search for "Fibra" under Extensions > Manage Extensions, and close Visual Studio to install it.

## Edit in Rider

[The plugin](https://plugins.jetbrains.com/plugin/37919-fibra) has the same features, for Rider 2026.2 or newer. Search for "Fibra" under Settings > Plugins > Marketplace. [Its readme](../editors/rider/README.md) has the details.

## What's missing

- **AOT:** some apps [don't start with it](#experimental-compile-ahead-of-time-aot), because of bugs in .NET's compiler.
- **Lazy loading:** splitting the app's own project is [experimental](#experimental-let-publishing-split-the-app), and doesn't split its styles.
- **Culture:** downloading a language's formats when the app switches to it. Until then, apps that switch need [a setting](#languages).
- **Editors:** the number of references that Visual Studio and Rider show above C# members also counts generated code. Find references has the real uses.
- **AI suggestions:** Copilot and similar tools can mix up Fibra with React while you type, such as `useState` for `UseState`, or `FontWeight` for `fontWeight`.
- **DevTools:** a click on a component's file can't open Visual Studio. It [copies the path](#devtools) instead.
- **.NET 12:** Fibra is made for .NET 11. .NET 12 is to change the runtime in the browser, and debugging [works differently there](#breakpoints-when-your-own-server-serves-the-app).

## Known build problem

If a build fails with "Source file … `.pdb` does not exist for framework asset materialization", build again. It's a bug in the .NET 11 WebAssembly SDK, triggered by building from `C:\…` in one terminal and `c:\…` in another. Setting `MSBUILDDISABLENODEREUSE=1` avoids it.
