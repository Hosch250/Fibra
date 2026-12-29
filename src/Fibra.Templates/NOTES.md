# Fibra.Templates: notes and next steps

The package has three templates. It exists only locally: nothing has been published to nuget.org.

| Command | Creates |
|---|---|
| `dotnet new fibra -n MyShop` | a browser app with two pages, and a component with its styles |
| `dotnet new fibra-lib -n Acme.Ui` | a component library, ready for `dotnet pack` |
| `dotnet new fibra-test -n MyShop.Tests` | an xUnit project for components |

## Try them

`TemplateTests` in `tests/Fibra.Tests` packs them, creates projects and builds those. It runs the new test project, but no app in a browser. To do that, from the root of the repo:

```
dotnet build samples/Packages/pack.proj
dotnet nuget add source <full path of the repo>/artifacts/packages -n fibra-local
dotnet new install artifacts/packages/Fibra.Templates.0.1.0.nupkg
```

The source is needed because the new projects get the Fibra packages from NuGet. To undo it all: `dotnet new uninstall Fibra.Templates` and `dotnet nuget remove source fibra-local`.

NuGet keeps the first copy of a version that it unpacks. After changing Fibra without a new version, delete the `fibra.*` folders in `~/.nuget/packages`, or new projects keep using the old build. After changing a template, install it again with `--force`.

## How they work

- **Project files are named `.csproj.in`.** Packing writes the `.csproj` files, with `FIBRA_VERSION` replaced by the version in `Fibra.Version.props`. So install the package, not this folder.
- **The dash in `FibraApp-1` and `FibraLibrary-1` matters.** `dotnet new` replaces that name in several forms, such as the name itself and the name as an identifier. Without the dash the forms look the same, and an app called `My App` linked to `My_App.styles.css`, which doesn't exist.
- **`FIBRA_NAMESPACE`** becomes the project's name as a namespace: `my-app` gives `my_app`.
- **An app and a library let `<name>.Tests` see their internals,** because components are internal unless they say otherwise. A test project with another name needs its own `InternalsVisibleTo` there.
- **The test project doesn't refer to an app.** `dotnet add reference` does that, and knows the right path. Its example test has a component of its own, so that it runs right away.
- **`StaticWebAssetsEnabled` is off in the test project,** because the .NET SDK (11.0.101) fails with "An item with the same key has already been added" if it refers to an app with a space in its path. It lists the app's files twice. That happens without Fibra too.
- **The versions of xUnit** are in `FibraTests-1.csproj.in` too. Keep them the same as in `samples/Todo/Tests`.
- **`Program.cs` uses the full name, `MyShop.App`,** so that a project called `App` compiles too.

## The logger

`dotnet build` says "`<Card>` is missing the required prop 'title'." instead of the C# compiler's "There is no argument given that corresponds to…" (spec 9.4). Each new project has two files for it, which belong in source control:

- `Directory.Build.rsp` turns off MSBuild's console logger and turns on ours. MSBuild only reads the one closest to the project or solution that is built. For a solution in a parent folder, move both there.
- `.fibra/Fibra.Logger.dll` is a copy, not a package, because MSBuild loads loggers before it restores packages. Without the DLL, every build stops with MSB1021.

The DLL changes nothing but the errors in `.csxm` files. The wording is in `ErrorWording` in `Fibra.Compiler`, which the language server uses too, so updating `Fibra.Sdk` updates the wording in both. If anything goes wrong there, the compiler's own message appears.

- **Keep `ErrorWording.ForBuild` and the message `FIBRACOMPILER` in `Fibra.Sdk.targets` as they are.** Projects have old copies of the DLL that depend on them.
- **On the command line, "A setter takes the new value" only appears for a setter that is a prop of the component.** The editor knows types, so it also recognizes other setters.
- **Not tested:** `MSBuild.exe` and builds in Visual Studio.

## Next steps

1. **When publishing:** publish the other `Fibra.*` packages first, because new projects need them. `release.yml` does that: see "Release a version" in [CONTRIBUTING.md](../../CONTRIBUTING.md#release-a-version). The names were free on nuget.org in December 2026.
2. **Maybe later:** an item template for a component with its `.module.css`, and a solution template with an app, a library and tests.
