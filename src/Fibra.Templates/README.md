# Fibra.Templates

Part of [Fibra](https://github.com/Hosch250/Fibra): React-style components in C#, with markup in `.csxm` files, running in the browser on .NET WebAssembly.

These are the templates for new projects. You need the .NET 11 SDK:

```
dotnet new install Fibra.Templates
dotnet new fibra -n MyApp
cd MyApp
dotnet watch
```

It shows each change that you save in the running app. `dotnet run` runs it without that. In Visual Studio, or in VS Code with the Fibra extension, press F5. In Rider with the Fibra plugin, choose Debug.

| Command | Creates |
|---|---|
| `dotnet new fibra -n MyApp` | a browser app with two pages, and a component with its styles |
| `dotnet new fibra-lib -n Acme.Ui` | a component library, ready for `dotnet pack` |
| `dotnet new fibra-test -n MyApp.Tests` | a test project with xUnit |

Make the test project next to the app, not in its folder, and then run `dotnet add MyApp.Tests reference MyApp`.

[The guide](https://github.com/Hosch250/Fibra/blob/main/docs/guide.md) has the details.
