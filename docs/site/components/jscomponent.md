# JsComponent

Gives an element to a JavaScript module, such as an editor, a map or a chart. Fibra never touches what is inside.

```csharp
<JsComponent module="./map.js" props={…} events={…} json={…} ref={…}/>
```

## Example

[!code-csharp[](../examples/Components/JsComponent.csxm)]

[!code-csharp[](../examples/Components/MapTypes.cs)]

## The module

It exports `mount`. What it returns is optional.

[!code-js[](../examples/Components/map.js)]

## Good to know

- **Values are copied as JSON.** Functions can't be passed: use events and commands.
- **The `JsonSerializerContext` must be in a `.cs` file.** Text, numbers and `byte[]` don't need one.
- **Other attributes,** such as `className`, go to the element.
- **In tests,** `screen.StubModule("./map.js")` stands in for the module.

## See also

- <xref:Fibra.JsComponent>, <xref:Fibra.JsEvent>, <xref:Fibra.JsCommands>
- [Use a JavaScript library](../obj/guide/use-a-javascript-library.md) in the guide, with packages from npm
