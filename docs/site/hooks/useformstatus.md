# UseFormStatus

Tells a component whether the form around it is being sent. A button can then work in every form.

```csharp
var (isPending, data) = UseFormStatus();
```

## Example

[!code-csharp[](../examples/Hooks/UseFormStatus.csxm)]

[!code-csharp[](../examples/Hooks/UseActionState.csxm)]

## Good to know

- **The form must be above** the component that calls it, and not in what it returns.
- **`Data`** has the fields that are being sent, or `null`.

## See also

- [UseFormStatus](xref:Fibra.FormHooks.UseFormStatus*) in the API
- <xref:Fibra.FormStatus>
