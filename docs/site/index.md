---
title: Fibra
_disableToc: true
_disableContribution: true
---

# Fibra

**React-style components in C#.** Write markup and C# in one file, keep state in hooks, and run it all in the browser on .NET WebAssembly.

[!code-csharp[](examples/Hooks/UseState.csxm)]

## Start an app

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download).

```
dotnet new install Fibra.Templates
dotnet new fibra -n MyApp
cd MyApp
dotnet watch
```

## Find your way

- **[Guide](obj/guide/samples.md):** samples, styles, pages, loading data, tests and editors.
- **[Hooks](hooks/usestate.md):** a page with an example for each, from `UseState` to `UseBlocker`.
- **[Components](components/suspense.md):** what comes with Fibra, such as `<Suspense>`, `<Router>` and `[Memo]`.
- **[API](xref:Fibra):** every public type and member.

These pages describe the latest release.
