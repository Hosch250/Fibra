# Fragment

Groups elements without one around them. Write `<>…</>`.

## Example

[!code-csharp[](../examples/Components/Fragment.csxm)]

## Good to know

- **Several elements in a row** need one, also in `return ( … )`.
- **In a list,** a fragment needs a key. `<>` can't have one, so write `<Fragment key={item.Id}>…</Fragment>`.

## See also

- <xref:Fibra.Fragment>
