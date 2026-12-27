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

`npm test` in `tests/browser` tests the JavaScript side of the renderer, with a small app and some of the samples. Build the solution and run `npm ci` first. Set `FIBRA_BROWSER` to `msedge` or `chrome` to use an installed browser, or run `npx playwright install chromium`. `npm run test:published` does the same with published apps.

`npm test` in `editors/vscode` tests the extension in a VS Code window of its own, which it downloads. Set `VSCODE_PATH` to use an installed one. Run `npm run server` first.

`./gradlew testInRider` in `editors/rider` does the same in Rider. [Its readme](editors/rider/README.md) has the details.

`.github/workflows/ci.yml` runs all of this on GitHub, except for the Rider tests, which need a license. It also runs each week, because a new .NET SDK can break Fibra by itself: the SDK package and the logger use parts of it that aren't public.

The parser is tested against the cases in `tests/Fibra.Compiler.Tests/Corpus`. After a deliberate change, run the tests with `FIBRA_UPDATE_CORPUS=1` and review the diff.

To see the C# that a `.csxm` file lowers to, build with `-p:EmitCompilerGeneratedFiles=true` and look in `obj/Debug/net11.0/generated`.

## Regenerate the HTML and browser APIs

The files in `src/Fibra.Html/Generated` and `src/Fibra.Browser/Generated` come from `@types/react` and TypeScript's `lib.dom.d.ts`. To rebuild them after changing `tools/catalog` or its pinned versions (needs Node):

```
cd tools/catalog
npm ci
npm run generate
```

## Change the version

`src/Fibra.Sdk/Sdk/Fibra.Version.props` has the version of all packages and editor extensions. `samples/Packages`, `README.md` and `docs/guide.md` name it too; a test compares them. A version that was published can't be replaced, so change it before each release: small changes go from 0.1.0 to 0.1.1.

The extensions come with the licenses of what's in them. After adding a package to `Fibra.LanguageServer`, add it to its `THIRD-PARTY-NOTICES.txt`; a test checks that.
