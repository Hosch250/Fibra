# Fibra for VS Code

Support for `.csxm` files: [Fibra](https://github.com/Hosch250/Fibra), React-style components in C#.

- Completion of tags, props, HTML attributes and C#. It adds the using directive that a component or type needs, and there's a quick fix for one that's missing
- Emmet abbreviations: `ul.list>li*3` expands to CSX, with constants for the classes in the component's CSS file. `input:email` and `lorem10` work too
- The errors and warnings of a build, as you type, with quick fixes for many: a missing key or dependency, a misspelled attribute, state that is out of date, and others
- Hover, go to definition, find references and rename, across files and projects. Go to definition also opens the source of packages. Find references and rename in a `.cs` file reach the `.csxm` files too
- In `.module.css` files, renaming a class also renames its constant in C#, and the other way round. Go to definition works on the names and files after `composes`. Errors in these files are shown too
- The parameters of a call as you type it, an outline, folding, and a search for symbols (Ctrl+T) in all `.csxm` files
- Formatting of the file or the selection. It keeps your line breaks, and follows `.editorconfig`: the C# settings, and the indentation for `.csxm` files
- F5 runs the app in Edge or Chrome, with breakpoints in `.csxm` and `.cs` files, and shows each change that you save without losing the state of the page
- Close tags added as you type, and both tags of an element edited together

It needs the .NET 11 SDK. Run `dotnet restore` or build the project once, so that its packages are there. Files are only checked when they belong to a project below the folder that's open.

If something seems out of date, run the command **Fibra: Restart Language Server**. The language server writes to the **Fibra** channel in the Output panel.

## Run and debug

F5 in a `.csxm` file runs the app that it belongs to, with `dotnet watch`. Ctrl+F5 does it without the debugger. The browser is Edge on Windows, and Chrome elsewhere.

To choose the app or the browser, or to start from any file, add a `.vscode/launch.json`. `project` and `browser` can be left out:

```json
{
  "version": "0.2.0",
  "configurations": [
    { "type": "fibra", "request": "launch", "name": "Fibra app", "project": "${workspaceFolder}/MyApp/MyApp.csproj", "browser": "chrome" }
  ]
}
```

## Settings

| Setting | |
|---|---|
| `fibra.dotnetPath` | The `dotnet` command that runs the language server |
| `fibra.serverPath` | A `Fibra.LanguageServer.dll` to use instead of the one in the extension |
| `fibra.autoCloseTags` | Whether typing `>` adds the close tag |
| `fibra.trace.server` | Logs the messages between VS Code and the server |
