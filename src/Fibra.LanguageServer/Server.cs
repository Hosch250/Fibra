using Fibra.LanguageServer.Features;
using Fibra.LanguageServer.Features.Emmet;
using Fibra.LanguageServer.Features.Usings;
using Fibra.LanguageServer.Fixes;
using Fibra.LanguageServer.Formatting;
using Fibra.LanguageServer.Protocol;
using Fibra.LanguageServer.Workspaces;
using StreamJsonRpc;

namespace Fibra.LanguageServer;

/// <summary>The Language Server Protocol's requests. Each finds the file and position, and leaves the work to a feature.</summary>
internal sealed class Server
{
    private static readonly TimeSpan DiagnosticsDelay = TimeSpan.FromMilliseconds(250);

    private readonly JsonRpc _rpc;
    private readonly FibraWorkspace _workspace;
    private readonly CSharpCompletion _csharpCompletion = new();
    private IReadOnlyList<string> _folders = [];
    private bool _isVisualStudio;
    private ClientCapabilities? _editor;
    /// <summary>The CSS files that the editor shows errors in.</summary>
    private List<string> _stylesWithErrors = [];
    private CancellationTokenSource _diagnosing = new();
    private RenameElsewhere? _renaming;

    public Server(JsonRpc rpc)
    {
        _rpc = rpc;
        _workspace = new(cancel => new ProjectLoader(Log).LoadAsync(_folders, cancel));
    }

    private void Log(string message) => _ = _rpc.NotifyWithParameterObjectAsync("window/logMessage", new { type = 3, message });

    private void ShowError(string message) => _ = _rpc.NotifyWithParameterObjectAsync("window/showMessage", new { type = 1, message });

    [JsonRpcMethod("initialize", UseSingleObjectParameterDeserialization = true)]
    public object Initialize(InitializeParams parameters)
    {
        var uris = parameters.WorkspaceFolders?.Select(folder => folder.Uri) ?? (parameters.RootUri is { } root ? [root] : []);
        _folders = [.. uris.Select(Conversions.ToPath).Select(FolderOf)];
        _isVisualStudio = parameters.Capabilities is { IsVisualStudio: true };
        // Visual Studio can watch files whatever it says. It only asks about the files of its extension.
        _editor = _isVisualStudio ? new(new(new(true))) : parameters.Capabilities;
        return new { capabilities = Capabilities(_isVisualStudio), serverInfo = new { name = "Fibra" } };
    }

    /// <summary>Visual Studio can give the solution's file as the root.</summary>
    private static string FolderOf(string path) => File.Exists(path) ? Path.GetDirectoryName(path)! : path;

    private static readonly string[] TriggerCharacters =
        [".", "<", "/", " ", "{", .. Enumerable.Range(0, 128).Where(c => EmmetCompletion.IsTrigger((char)c)).Select(c => ((char)c).ToString())];

    private static object Capabilities(bool isVisualStudio) => new
    {
        textDocumentSync = new { openClose = true, change = 2 },
        completionProvider = new { triggerCharacters = TriggerCharacters, resolveProvider = true },
        hoverProvider = true,
        definitionProvider = true,
        referencesProvider = true,
        documentHighlightProvider = true,
        documentSymbolProvider = true,
        workspaceSymbolProvider = true,
        foldingRangeProvider = true,
        signatureHelpProvider = new { triggerCharacters = new[] { "(", "," } },
        codeActionProvider = new { codeActionKinds = new[] { CodeAction.QuickFix } },
        renameProvider = new { prepareProvider = true },
        linkedEditingRangeProvider = true,
        documentFormattingProvider = true,
        documentRangeFormattingProvider = true,
        semanticTokensProvider = new { legend = new { tokenTypes = Coloring.TokenTypes, tokenModifiers = Array.Empty<string>() }, full = true },
        _vs_onAutoInsertProvider = isVisualStudio ? VisualStudio.AutoInsert : null,
    };

    [JsonRpcMethod("initialized")]
    public void Initialized()
    {
        if (OtherFiles.Registrations(_editor) is { Count: > 0 } registrations)
            _ = _rpc.InvokeWithParameterObjectAsync("client/registerCapability", new { registrations });
        PublishDiagnostics();
    }

    [JsonRpcMethod("shutdown")]
    public object? Shutdown() => null;

    [JsonRpcMethod("exit")]
    public void Exit() => Environment.Exit(0);

    [JsonRpcMethod("textDocument/didOpen", UseSingleObjectParameterDeserialization = true)]
    public void DidOpen(DidOpenParams parameters)
    {
        _workspace.Open(Conversions.ToPath(parameters.TextDocument.Uri), parameters.TextDocument.Text);
        PublishDiagnostics();
    }

    [JsonRpcMethod("textDocument/didChange", UseSingleObjectParameterDeserialization = true)]
    public void DidChange(DidChangeParams parameters)
    {
        _workspace.Change(Conversions.ToPath(parameters.TextDocument.Uri), parameters.ContentChanges);
        PublishDiagnostics();
    }

    [JsonRpcMethod("textDocument/didClose", UseSingleObjectParameterDeserialization = true)]
    public Task DidClose(DidCloseParams parameters)
    {
        var path = Conversions.ToPath(parameters.TextDocument.Uri);
        _workspace.Close(path);
        if (!OtherFiles.Has(path)) return PublishAsync(parameters.TextDocument.Uri, []);
        // What's on disk can have, or cause, other errors than what the editor had.
        PublishDiagnostics();
        return Task.CompletedTask;
    }

    [JsonRpcMethod("workspace/didChangeWatchedFiles", UseSingleObjectParameterDeserialization = true)]
    public void DidChangeWatchedFiles(DidChangeWatchedFilesParams parameters)
    {
        foreach (var change in parameters.Changes)
        {
            var path = Conversions.ToPath(change.Uri);
            if (!FileChanges.Matters(path, _folders, _workspace.HasFilesIn)) continue;
            // Visual Studio saves by replacing the file, which looks like a new one.
            if (FileChanges.IsCode(path) && (change.Type == FileChangeType.Changed || _workspace.HasFile(path) && File.Exists(path))) _workspace.ReadFromDisk(path);
            else _workspace.Reload();
        }
        PublishDiagnostics();
    }

    /// <summary>
    /// For every open .csxm file, because a change in one can cause or fix errors in others, and for all CSS files, whose
    /// errors would otherwise only show as missing constants. Waits for a pause in the typing.
    /// </summary>
    private void PublishDiagnostics()
    {
        var next = new CancellationTokenSource();
        Interlocked.Exchange(ref _diagnosing, next).Cancel();
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(DiagnosticsDelay, next.Token);
                var snapshot = await _workspace.GetSnapshotAsync(next.Token);
                foreach (var path in _workspace.OpenPaths)
                    if (snapshot.Files.TryGetValue(path, out var file)) await PublishAsync(Conversions.ToUri(path), await Diagnostics.GetAsync(snapshot, file, next.Token));
                await PublishStylesAsync(snapshot, next.Token);
            }
            catch (OperationCanceledException) { }
            catch (Exception error) { Log(error.ToString()); }
        });
    }

    private async Task PublishStylesAsync(Snapshot snapshot, CancellationToken cancel)
    {
        var errors = new Dictionary<string, List<Diagnostic>>(Snapshot.PathComparer);
        foreach (var file in await StylesFile.AllAsync(snapshot, cancel)) errors.Add(file.Path, await StylesFeatures.DiagnoseAsync(snapshot, file, cancel));
        var withErrors = errors.Where(file => file.Value.Count > 0).Select(file => file.Key).ToList();
        // At once, because the next check can start before this one is done.
        var before = Interlocked.Exchange(ref _stylesWithErrors, withErrors);
        foreach (var path in withErrors.Union(before, Snapshot.PathComparer))
            await PublishAsync(Conversions.ToUri(path), errors.GetValueOrDefault(path) ?? []);
    }

    private Task PublishAsync(string uri, List<Diagnostic> diagnostics) =>
        _rpc.NotifyWithParameterObjectAsync("textDocument/publishDiagnostics", new PublishDiagnosticsParams(uri, diagnostics));

    /// <summary>Runs a request on the current code. The default for a file that belongs to no project.</summary>
    private async Task<T?> OnFile<T>(DocumentId document, Func<Snapshot, CsxFile, Task<T?>> feature, CancellationToken cancel)
    {
        var snapshot = await _workspace.GetSnapshotAsync(cancel);
        return snapshot.Files.TryGetValue(Conversions.ToPath(document.Uri), out var file) ? await feature(snapshot, file) : default;
    }

    /// <summary>Runs a request that can also come from a file of another language.</summary>
    private async Task<T?> OnFile<T>(DocumentId document, Func<Snapshot, CsxFile, Task<T?>> feature, Func<Snapshot, string, Task<T?>> elsewhere, CancellationToken cancel)
    {
        var path = Conversions.ToPath(document.Uri);
        return OtherFiles.Has(path) ? await elsewhere(await _workspace.GetSnapshotAsync(cancel), path) : await OnFile(document, feature, cancel);
    }

    [JsonRpcMethod("textDocument/completion", UseSingleObjectParameterDeserialization = true)]
    public Task<CompletionList?> Completion(CompletionParams parameters, CancellationToken cancel) => OnFile<CompletionList>(parameters.TextDocument, async (snapshot, file) =>
    {
        var trigger = parameters.Context is { TriggerKind: 2, TriggerCharacter: [var typed] } ? typed : (char?)null;
        var list = await Features.Completion.GetAsync(snapshot, file, file.Text.ToOffset(parameters.Position), trigger, _csharpCompletion, cancel);
        return _isVisualStudio ? VisualStudio.Indented(list, file) : list;
    }, cancel);

    [JsonRpcMethod("completionItem/resolve", UseSingleObjectParameterDeserialization = true)]
    public Task<CompletionItem> ResolveCompletion(CompletionItem item, CancellationToken cancel) => _csharpCompletion.ResolveAsync(item, cancel);

    [JsonRpcMethod("textDocument/hover", UseSingleObjectParameterDeserialization = true)]
    public Task<Hover?> Hover(PositionParams parameters, CancellationToken cancel) => OnFile(parameters.TextDocument,
        (snapshot, file) => HoverText.GetAsync(snapshot, file, file.Text.ToOffset(parameters.Position), cancel), cancel);

    [JsonRpcMethod("textDocument/definition", UseSingleObjectParameterDeserialization = true)]
    public Task<List<Location>?> Definition(PositionParams parameters, CancellationToken cancel) => OnFile<List<Location>>(parameters.TextDocument, async (snapshot, file) =>
    {
        var symbol = await SymbolFinding.FindAsync(snapshot, file, file.Text.ToOffset(parameters.Position), cancel);
        return symbol is null ? null : [.. (await SymbolFinding.DefinitionsAsync(snapshot, symbol, cancel)).Select(d => d.ToLocation())];
    }, async (snapshot, path) => await OtherFiles.DefinitionAsync(snapshot, path, parameters.Position, cancel) is { } found ? [found.ToLocation()] : null, cancel);

    [JsonRpcMethod("textDocument/references", UseSingleObjectParameterDeserialization = true)]
    public Task<List<Location>?> References(ReferenceParams parameters, CancellationToken cancel) => OnFile<List<Location>>(parameters.TextDocument, async (snapshot, file) =>
    {
        var symbol = await SymbolFinding.FindAsync(snapshot, file, file.Text.ToOffset(parameters.Position), cancel);
        if (symbol is null) return null;
        var found = await SymbolFinding.ReferencesAsync(snapshot, symbol, cancel);
        if (parameters.Context.IncludeDeclaration) found.InsertRange(0, [.. await SymbolFinding.DeclarationsAsync(snapshot, symbol, cancel), .. await StylesFeatures.UsesInCssAsync(snapshot, symbol, cancel)]);
        return [.. found.Distinct().Select(f => f.ToLocation())];
    }, async (snapshot, path) => [.. (await OtherFiles.ReferencesAsync(snapshot, path, parameters.Position, parameters.Context.IncludeDeclaration, cancel)).Select(f => f.ToLocation())], cancel);

    [JsonRpcMethod("textDocument/documentHighlight", UseSingleObjectParameterDeserialization = true)]
    public Task<List<DocumentHighlight>?> Highlight(PositionParams parameters, CancellationToken cancel) => OnFile<List<DocumentHighlight>>(parameters.TextDocument, async (snapshot, file) =>
        [.. (await Highlights.GetAsync(snapshot, file, file.Text.ToOffset(parameters.Position), cancel)).Select(span => new DocumentHighlight(file.Text.ToRange(span)))], cancel);

    [JsonRpcMethod("textDocument/documentSymbol", UseSingleObjectParameterDeserialization = true)]
    public Task<List<DocumentSymbol>?> DocumentSymbols(DocumentParams parameters, CancellationToken cancel) => OnFile<List<DocumentSymbol>>(parameters.TextDocument,
        async (snapshot, file) => Outline.Of(file.Text, file.Lowered.Syntax, snapshot.ProjectOf(file).ParseOptions, cancel), cancel);

    [JsonRpcMethod("workspace/symbol", UseSingleObjectParameterDeserialization = true)]
    public async Task<List<SymbolInformation>> WorkspaceSymbols(WorkspaceSymbolParams parameters, CancellationToken cancel) =>
        SymbolSearch.Find(await _workspace.GetSnapshotAsync(cancel), parameters.Query, cancel);

    [JsonRpcMethod("textDocument/foldingRange", UseSingleObjectParameterDeserialization = true)]
    public Task<List<FoldingRange>?> FoldingRanges(DocumentParams parameters, CancellationToken cancel) => OnFile<List<FoldingRange>>(parameters.TextDocument,
        async (snapshot, file) => Folding.Of(file.Text, file.Lowered.Syntax, snapshot.ProjectOf(file).ParseOptions), cancel);

    [JsonRpcMethod("textDocument/signatureHelp", UseSingleObjectParameterDeserialization = true)]
    public Task<SignatureHelp?> SignatureHelp(PositionParams parameters, CancellationToken cancel) => OnFile(parameters.TextDocument,
        (snapshot, file) => SignatureHelper.GetAsync(snapshot, file, file.Text.ToOffset(parameters.Position), cancel), cancel);

    [JsonRpcMethod("textDocument/prepareRename", UseSingleObjectParameterDeserialization = true)]
    public Task<PrepareRename?> PrepareRename(PositionParams parameters, CancellationToken cancel) => OnFile(parameters.TextDocument,
        (snapshot, file) => Features.Rename.PrepareAsync(snapshot, file, file.Text.ToOffset(parameters.Position), cancel),
        (snapshot, path) => OtherFiles.PrepareRenameAsync(snapshot, path, parameters.Position, cancel), cancel);

    [JsonRpcMethod("textDocument/rename", UseSingleObjectParameterDeserialization = true)]
    public Task<WorkspaceEdit?> Rename(RenameParams parameters, CancellationToken cancel) => OnFile(parameters.TextDocument, async (snapshot, file) =>
    {
        try { return await Features.Rename.GetEditAsync(snapshot, file, file.Text.ToOffset(parameters.Position), parameters.NewName, cancel); }
        catch (ArgumentException error) { throw new LocalRpcException(error.Message) { ErrorCode = -32803 /* RequestFailed */ }; }
    }, async (snapshot, path) =>
    {
        try { return await OtherFiles.RenameAsync(snapshot, path, parameters.Position, parameters.NewName, cancel); }
        catch (ArgumentException error)
        {
            // After an error, VS Code would ask the file's own language support, which can't rename in .csxm files.
            ShowError(error.Message);
            return new([]);
        }
    }, cancel);

    /// <summary>
    /// For editors that can't add to the list of their C# support, as VS Code does. Null when only .cs files have the symbol.
    /// </summary>
    [JsonRpcMethod("fibra/references", UseSingleObjectParameterDeserialization = true)]
    public async Task<AllReferences?> AllReferences(AllReferencesParams parameters, CancellationToken cancel) => await AllReferencesFinder.FindAsync(
        await _workspace.GetSnapshotAsync(cancel), Conversions.ToPath(parameters.TextDocument.Uri), parameters.Position, parameters.Unsaved, cancel);

    /// <summary>Visual Studio is going to rename something in the .cs files. Returns whether other files have to change too.</summary>
    [JsonRpcMethod("fibra/renaming", UseSingleObjectParameterDeserialization = true)]
    public async Task<bool> Renaming(SymbolRenameParams parameters, CancellationToken cancel)
    {
        if (await RenameElsewhere.FindAsync(await _workspace.GetSnapshotAsync(cancel), parameters.RqName, parameters.Project, cancel) is not { } found) return false;
        try { await found.GetEditsAsync(parameters.NewName, cancel); }
        catch (ArgumentException error) { throw new LocalRpcException(error.Message) { ErrorCode = -32803 /* RequestFailed */ }; }
        _renaming = found;
        return true;
    }

    /// <summary>The user starts to rename in a .cs file. Only returns true for what Visual Studio won't send "fibra/renaming" for.</summary>
    [JsonRpcMethod("fibra/renamingAt", UseSingleObjectParameterDeserialization = true)]
    public async Task<bool> RenamingAt(PositionRenameParams parameters, CancellationToken cancel)
    {
        var (uri, text) = parameters.TextDocument;
        if (await RenameElsewhere.FindAsync(await _workspace.GetSnapshotAsync(cancel), Conversions.ToPath(uri), text, parameters.Position, cancel) is not { } found) return false;
        _renaming = found;
        return true;
    }

    /// <summary>The rename is done in the .cs files.</summary>
    [JsonRpcMethod("fibra/renamed", UseSingleObjectParameterDeserialization = true)]
    public async Task Renamed(RenamedParams parameters, CancellationToken cancel)
    {
        if (Interlocked.Exchange(ref _renaming, null) is not { } renaming) return;
        try
        {
            var (others, done) = await renaming.GetEditsAsync(parameters.NewName, cancel);
            // Otherwise there would be errors until the .cs files are saved.
            await _workspace.ApplyAsync(renaming.Before, done, cancel);
            await ApplyInEditorAsync(others, cancel);
        }
        catch (ArgumentException error) { ShowError(error.Message); }
    }

    /// <summary>A rename that starts in a CSS file, for Visual Studio, which can't apply the answer to "textDocument/rename" itself.</summary>
    [JsonRpcMethod("fibra/rename", UseSingleObjectParameterDeserialization = true)]
    public async Task RenameAndApply(RenameAndApplyParams parameters, CancellationToken cancel)
    {
        var snapshot = await (await _workspace.GetSnapshotAsync(cancel)).WithTextsAsync(parameters.Unsaved, cancel);
        try
        {
            if (await OtherFiles.RenameAsync(snapshot, Conversions.ToPath(parameters.TextDocument.Uri), parameters.Position, parameters.NewName, cancel) is not { } edit) return;
            await _workspace.ApplyAsync(snapshot, edit, cancel);
            await ApplyInEditorAsync(edit, cancel);
        }
        catch (ArgumentException error) { throw new LocalRpcException(error.Message) { ErrorCode = -32803 /* RequestFailed */ }; }
    }

    private Task ApplyInEditorAsync(WorkspaceEdit edit, CancellationToken cancel) =>
        _rpc.InvokeWithParameterObjectAsync("workspace/applyEdit", new { label = "Rename", edit }, cancel);

    [JsonRpcMethod("textDocument/linkedEditingRange", UseSingleObjectParameterDeserialization = true)]
    public Task<LinkedEditingRanges?> LinkedEditing(PositionParams parameters, CancellationToken cancel) => OnFile(parameters.TextDocument,
        (_, file) => Task.FromResult(TagEditing.LinkedNames(file, file.Text.ToOffset(parameters.Position))), cancel);

    [JsonRpcMethod("textDocument/codeAction", UseSingleObjectParameterDeserialization = true)]
    public Task<List<CodeAction>?> CodeActions(CodeActionParams parameters, CancellationToken cancel) => OnFile<List<CodeAction>>(parameters.TextDocument, async (snapshot, file) =>
    {
        // The editor asks at every move of the caret.
        if (parameters.Context is not { Diagnostics: { Length: > 0 } errors, Only: var only } || only?.Contains(CodeAction.QuickFix) == false) return [];
        return [.. await QuickFixes.GetAsync(snapshot, file, file.Text.ToSpan(parameters.Range), cancel), .. await UsingFixes.GetAsync(snapshot, file, errors, cancel)];
    }, cancel);

    [JsonRpcMethod("textDocument/formatting", UseSingleObjectParameterDeserialization = true)]
    public Task<List<TextEdit>?> Format(FormattingParams parameters, CancellationToken cancel) => OnFile<List<TextEdit>>(parameters.TextDocument, async (snapshot, file) =>
        await DocumentFormatting.GetAsync(snapshot, file, parameters.Options, parameters.Range is { } range ? file.Text.ToSpan(range) : null, cancel), cancel);

    [JsonRpcMethod("textDocument/rangeFormatting", UseSingleObjectParameterDeserialization = true)]
    public Task<List<TextEdit>?> FormatRange(FormattingParams parameters, CancellationToken cancel) => Format(parameters, cancel);

    [JsonRpcMethod("textDocument/semanticTokens/full", UseSingleObjectParameterDeserialization = true)]
    public Task<SemanticTokens?> SemanticTokens(DocumentParams parameters, CancellationToken cancel) => OnFile<SemanticTokens>(parameters.TextDocument,
        async (snapshot, file) => await Coloring.GetAsync(snapshot, file, cancel), cancel);

    /// <summary>Not in the protocol: what to insert after the "&gt;" that was just typed.</summary>
    [JsonRpcMethod("fibra/closeTag", UseSingleObjectParameterDeserialization = true)]
    public Task<string?> CloseTag(PositionParams parameters, CancellationToken cancel) => OnFile(parameters.TextDocument,
        (_, file) => Task.FromResult(TagEditing.CloseTagFor(file, file.Text.ToOffset(parameters.Position))), cancel);

    /// <summary>The same, as Visual Studio asks for it.</summary>
    [JsonRpcMethod("textDocument/_vs_onAutoInsert", UseSingleObjectParameterDeserialization = true)]
    public Task<AutoInsertion?> AutoInsert(AutoInsertParams parameters, CancellationToken cancel) => OnFile(parameters.TextDocument,
        (_, file) => Task.FromResult(VisualStudio.CloseTagAt(file, parameters.Position)), cancel);
}
