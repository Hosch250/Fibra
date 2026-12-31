# UseReducer

State that changes in several ways, with all of them in one function: the reducer. It gets the state and what happened, and returns the next state.

```csharp
var (state, dispatch) = UseReducer<TState, TAction>(reduce, initial);
```

## Example

[!code-csharp[](../examples/Hooks/UseReducer.csxm)]

## Good to know

- **The reducer must not change the old state,** or anything else. It returns a new one.
- **Records make good actions,** because a `switch` can take them apart.
- **You can test a reducer without a component,** because it's an ordinary function.

## See also

- [UseReducer](xref:Fibra.State.UseReducer*) in the API
- [UseState](usestate.md), for simple state
