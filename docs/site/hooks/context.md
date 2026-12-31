# Contexts

Passes a value to all components below, without a prop on each one between. A context is a class of your own, and you get its hook with it: `ThemeContext.Use()`.

## Example

[!code-csharp[](../examples/Hooks/Context.csxm)]

## Good to know

- **`Default`** is the value where nothing above provides one.
- **For shared state that changes,** keep it in a component that provides the context. Its value is then a record with the data and the functions that change it, wrapped in [UseMemo](usememo.md). Otherwise it's new in each render, and everything that uses it renders again.
- **For data from a server,** use a `Query`: see [UseTask](usetask.md). It needs no context.

## See also

- <xref:Fibra.Context`1>
