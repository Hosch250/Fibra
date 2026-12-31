# Fibra for Rider

Support for `.csxm` files: [Fibra](https://github.com/Hosch250/Fibra), React-style components in C#. It uses the same language server and colors as [the VS Code extension](../vscode/README.md), so the features are the same:

- Completion of tags, props, HTML attributes and C#, with the using directives they need, and Emmet abbreviations
- The errors and warnings of a build, as you type, with quick fixes
- Hover, go to definition, find usages and rename, across `.csxm` files and projects
- The parameters of a call as you type it, the file's structure, folding, and a search for symbols
- Formatting of the file or the selection. A file keeps the indentation it has, or gets the one from a section for `.csxm` files in `.editorconfig`
- Close tags added as you type, and both tags of an element edited together
- In `.module.css` files, errors, and a rename of a class or animation that changes its constant in C# too
- Breakpoints, and hot reload of `.csxm` and `.css` files, with Debug and with Run. The run configuration needs a Chromium-based browser, such as Edge or Chrome

Rider itself keeps handling `.cs` files. A rename that starts there changes the `.csxm` files too. It then asks for the new name in a dialog, and doesn't rename the file of a class. Find Usages and Show Usages list the uses in both kinds of files. The number of usages that Rider shows above a member also counts generated code.

It needs Rider 2026.2 or later and the .NET 11 SDK. Build the project once, so that its packages are there.

## Build and install

This needs a JDK, version 25. It downloads Rider, unless `RIDER_PATH` is the folder of an installed one, such as `C:\Program Files\JetBrains\JetBrains Rider 2026.3.2`.

```
cd editors/rider
./gradlew buildPlugin
```

Then, in Rider: Settings > Plugins > ⚙ > Install Plugin from Disk, and choose the file in `build/distributions`.

## Settings

Under Settings > Languages & Frameworks > Fibra: the `dotnet` command that runs the language server, a `Fibra.LanguageServer.dll` to use instead of the one in the plugin, and whether typing `>` adds the close tag. The language server's state is in the status bar, where it can be restarted.

## Test

`./gradlew testInRider` starts Rider with settings of its own, opens this repo in it, and runs the checks in `src/ideTest`. Rider asks for a license the first time. Leave its window in front: suggestions close when it loses the focus. `FIBRA_TEST_FILTER` picks tests by name.
