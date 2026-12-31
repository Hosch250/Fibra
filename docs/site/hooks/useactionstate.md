# UseActionState

State that is the result of the last action, such as what the server answered to a form.

```csharp
var (state, run, isPending) = UseActionState<TState, TInput>(action, initial);
```

## Example

[!code-csharp[](../examples/Hooks/UseActionState.csxm)]

[!code-csharp[](../examples/Hooks/UseFormStatus.csxm)]

## Good to know

- **Write the types out,** as in the example.
- **The form is reset** when the action is done.
- **When it's called again** before it's done, that call waits.
- **Exceptions go to the nearest [`<ErrorBoundary>`](../components/errorboundary.md).** Return what the user can correct, such as a name that is taken.

## See also

- [UseActionState](xref:Fibra.State.UseActionState*) in the API
- [UseFormStatus](useformstatus.md), for the button
