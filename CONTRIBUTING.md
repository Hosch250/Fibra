# Contributing to Fibra

The repo has phases 0 to 4 of the [plan](SPEC.md#12-phases). [The guide](docs/guide.md) lists [what's missing](docs/guide.md#whats-missing).

## Tests

```
dotnet test tests/Fibra.Compiler.Tests
dotnet test tests/Fibra.LanguageServer.Tests
dotnet test tests/Fibra.Tests
dotnet test tests/Fibra.Testing.Tests
dotnet test tests/Fibra.Router.Tests
```

`npm test` in `tests/browser` tests the JavaScript side of the renderer, with a small app and some of the samples. Build the solution and run `npm ci` first. Set `FIBRA_BROWSER` to `msedge` or `chrome` to use an installed browser, or run `npx playwright install chromium`. With `firefox` or `webkit`, the engine of Safari, it uses those, which `npx playwright install` downloads too. `npm run test:published` does the same with published apps.

`npm test` in `editors/vscode` tests the extension in a VS Code window of its own, which it downloads. Set `VSCODE_PATH` to use an installed one. Run `npm run server` first.

`./gradlew testInRider` in `editors/rider` does the same in Rider. [Its readme](editors/rider/README.md) has the details.

`.github/workflows/ci.yml` runs all of this on GitHub, except for the Rider tests, which need a license. It also runs each week, because a new .NET SDK can break Fibra by itself: the SDK package and the logger use parts of it that aren't public. Before a release, `release.yml` also runs JetBrains' `./gradlew verifyPlugin`, which checks that the Rider plugin works with the versions it names.

The parser is tested against the cases in `tests/Fibra.Compiler.Tests/Corpus`. After a deliberate change, run the tests with `FIBRA_UPDATE_CORPUS=1` and review the diff.

To see the C# that a `.csxm` file lowers to, build with `-p:EmitCompilerGeneratedFiles=true` and look in `obj/Debug/net11.0/generated`.

## Regenerate the HTML and browser APIs

The files in `src/Fibra.Html/Generated` and `src/Fibra.Browser/Generated` come from `@types/react` and TypeScript's `lib.dom.d.ts`. To rebuild them after changing `tools/catalog` or its pinned versions (needs Node):

```
cd tools/catalog
npm ci
npm run generate
```

## Build the documentation site

[The site](https://hosch250.github.io/Fibra/) is in `docs/site`, and [DocFX](https://dotnet.github.io/docfx/) builds it. Build `Fibra.slnx` first:

```
dotnet run docs/site/build.cs
cd docs/site
dotnet docfx serve bin/site --open-browser
```

- **The guide** is `docs/guide.md`. The build makes a page of each `##` part.
- **Hooks and components** have a page each, in `hooks` and `components`. Add new ones to the `toc.yml` there.
- **Examples** are in `examples`, a project in `Fibra.slnx`, so that they keep compiling. A test in `Fibra.Testing.Tests` renders them.
- **The API pages** come from the XML comments. The build fails for a public member without one. `filter.yml` has what is left out.

A broken link is an error.

## Try the VS Code extension

This builds it and installs it in your VS Code (needs Node), from `editors/vscode`:

```
npm ci
npm run package
code --install-extension fibra-vscode-<version>.vsix
```

The readmes of [the Visual Studio extension](editors/visualstudio/README.md) and [the Rider plugin](editors/rider/README.md) say it for those.

## Change the version

`src/Fibra.Sdk/Sdk/Fibra.Version.props` has the version of all packages and editor extensions. `samples/Packages` and `docs/guide.md` name it too; a test compares them. `README.md` only says "version 0.2". A version that was published can't be replaced, so change it before each release: small changes go from 0.1.0 to 0.1.1.

## Release a version

1. Change the version (above), and push it to `main`.
2. Tag that commit and push the tag: `git tag v0.1.1`, then `git push origin v0.1.1`.

`.github/workflows/release.yml` then runs all tests, builds everything, and makes a release on GitHub with the files. It also publishes to the stores, and the documentation site, that the repository variable `PUBLISH_TO` names, such as `nuget vscode openvsx visualstudio rider docs`. Without the variable, it publishes nothing. If a store fails, run only that job again.

Each store needs some setup first. Make an environment called `release` in the settings of the repository on GitHub. Where a store asks for a trusted publisher, enter the repository, the workflow `release.yml` and the environment `release`.

| Store | In `PUBLISH_TO` | Name there | Setup |
|---|---|---|---|
| nuget.org | `nuget` | `Fibra.*` | a trusted publishing policy, and the variable `NUGET_USER` with your user name there |
| Visual Studio Marketplace | `vscode`, `visualstudio` | `fibra.fibra-vscode`, `fibra.visualstudio` | the publisher `fibra`, with a trusted publishing policy |
| Open VSX | `openvsx` | `fibra.fibra-vscode` | own the namespace `fibra`, publish the first version by hand, then add a trusted publisher |
| JetBrains Marketplace | `rider` | `fibra` | upload the first version by hand, then add the secrets `JETBRAINS_TOKEN`, `CERTIFICATE_CHAIN`, `PRIVATE_KEY` and `PRIVATE_KEY_PASSWORD` |

For `docs`, turn on GitHub Pages in the settings of the repository, with "GitHub Actions" as the source. Then allow tags named `v*` in the environment `github-pages`, which only lets `main` publish at first. To publish the site without a release, run the workflow "Documentation" by hand.

To sign the first version of the Rider plugin, set the last three of those as environment variables and run `./gradlew signPlugin` in `editors/rider`. [JetBrains says](https://plugins.jetbrains.com/docs/intellij/plugin-signing.html) how to make the key. Never commit it.

The name of a VS Code extension has to be unique in the whole Marketplace, not only for its publisher.

The page of the Visual Studio extension in the store is `editors/visualstudio/overview.md`. The one for VS Code is its readme.

## Add a package to the language server

The extensions come with the licenses of what's in them. After adding a package to `Fibra.LanguageServer`, add it to its `THIRD-PARTY-NOTICES.txt`; a test checks that.
