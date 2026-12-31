# Your own hooks

A hook is a static method that calls other hooks. Use one to share logic between components.

## Example

[!code-csharp[](../examples/Hooks/CustomHooks.csxm)]

## Good to know

- **Its name must start with `Use`.** Then the analyzers check it like the others.
- **Call hooks at the top level** of a component or a hook: not in an `if`, a loop or a lambda, and not after an early `return`.
- **Each component has its own state,** also when several call the same hook.

## See also

- [UseSyncExternalStore](usesyncexternalstore.md)
