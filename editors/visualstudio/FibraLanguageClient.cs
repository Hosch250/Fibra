using System.ComponentModel.Composition;
using System.Diagnostics;
using System.IO;
using Microsoft.VisualStudio.LanguageServer.Client;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Threading;
using Microsoft.VisualStudio.Utilities;
using StreamJsonRpc;

namespace Fibra.VisualStudio;

/// <summary>
/// Starts the language server when a .csxm file is opened, or a .cs or .module.css file next to those. Visual Studio does the
/// rest: the features are its own, and what it does differently from other editors is in the server (VisualStudio.cs).
/// </summary>
[Export, Export(typeof(ILanguageClient)), ContentType(CsxmContentType.Name)]
[method: ImportingConstructor]
internal sealed class FibraLanguageClient(ILanguageClientBroker broker) : ILanguageClient, ILanguageClientCustomMessage2
{
    private TaskCompletionSource<JsonRpc> _server = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private JsonRpc? _starting;
    private JsonRpc? _ready;
    private Task? _loading;

    public string Name => "Fibra";
    public IEnumerable<string>? ConfigurationSections => null;
    public object? InitializationOptions => null;
    /// <summary>The server asks for these itself.</summary>
    public IEnumerable<string>? FilesToWatch => null;
    public bool ShowNotificationOnInitializeFailed => true;

    public event AsyncEventHandler<EventArgs>? StartAsync;
    public event AsyncEventHandler<EventArgs>? StopAsync { add { } remove { } }

    /// <summary>Also when the server starts again. Not on the UI thread.</summary>
    public event Action? Started;

    public Task OnLoadedAsync() => StartAsync?.InvokeAsync(this, EventArgs.Empty) ?? Task.CompletedTask;

    public object? MiddleLayer => null;
    public object? CustomMessageTarget => null;

    public Task AttachForCustomMessageAsync(JsonRpc rpc)
    {
        _starting = rpc;
        return Task.CompletedTask;
    }

    public Task OnServerInitializedAsync()
    {
        // Visual Studio starts the server again when it stops.
        if (_server.Task.IsCompleted) _server = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _ready = _starting!;
        _server.SetResult(_ready);
        Started?.Invoke();
        return Task.CompletedTask;
    }

    public Task<InitializationFailureContext?> OnServerInitializeFailedAsync(ILanguageClientInitializationInfo state)
    {
        var message = $"The Fibra language server didn't start. It needs the .NET 11 SDK. {state.InitializationException?.Message}";
        _server.TrySetException(new InvalidOperationException(message));
        return Task.FromResult<InitializationFailureContext?>(new() { FailureMessage = message });
    }

    // The user can cancel each wait, and the server doesn't need the thread that waits, once it's ready.
#pragma warning disable VSTHRD003
    /// <summary>Tells the server about a rename in .cs files. Returns whether it has changes for other files.</summary>
    public Task<bool> RenamingAsync(string rqName, string newName, string project, CancellationToken cancel) =>
        AskAsync<bool>("fibra/renaming", new { rqName, newName, project }, cancel);

    /// <summary>The same for a rename that starts at a position. False when Visual Studio is going to tell which symbol it is.</summary>
    public Task<bool> RenamingAtAsync(string path, SnapshotPoint at, CancellationToken cancel)
    {
        var textDocument = new { uri = UriOf(path), text = at.Snapshot.GetText() };
        return AskAsync<bool>("fibra/renamingAt", new { textDocument, position = PositionOf(at) }, cancel);
    }

    /// <summary>All uses of a symbol in a .cs file. Null when only .cs files have them.</summary>
    public Task<AllReferences?> ReferencesAsync(string path, SnapshotPoint at, IEnumerable<(string Path, string Text)> unsavedFiles, CancellationToken cancel)
    {
        return AskAsync<AllReferences?>("fibra/references", new { textDocument = new { uri = UriOf(path) }, position = PositionOf(at), unsaved = Items(unsavedFiles) }, cancel);
    }

    /// <summary>The class or animation at a position in a CSS file.</summary>
    public Task<StyleName?> StyleNameAsync(string path, SnapshotPoint at, CancellationToken cancel) =>
        AskAsync<StyleName?>("textDocument/prepareRename", new { textDocument = new { uri = UriOf(path) }, position = PositionOf(at) }, cancel);

    /// <summary>Renames it in all files.</summary>
    /// <exception cref="RemoteInvocationException">The new name can't be used. The message is for the user.</exception>
    public Task RenameStyleAsync(string path, SnapshotPoint at, string newName, IEnumerable<(string Path, string Text)> unsavedFiles, CancellationToken cancel) =>
        AskAsync<object?>("fibra/rename", new { textDocument = new { uri = UriOf(path) }, position = PositionOf(at), newName, unsaved = Items(unsavedFiles) }, cancel);

    /// <summary>Tells the server something, in the order of the calls. Does nothing before it's ready.</summary>
    public void Notify(string method, object parameters) => _ready?.NotifyWithParameterObjectAsync(method, parameters).FileAndForget("fibra/notify");

    private static IEnumerable<object> Items(IEnumerable<(string Path, string Text)> files) => files.Select(file => new { uri = UriOf(file.Path), text = file.Text });

    public static string UriOf(string path) => new Uri(path).AbsoluteUri;

    private static object PositionOf(SnapshotPoint point)
    {
        var line = point.GetContainingLine();
        return new { line = line.LineNumber, character = point - line.Start };
    }

    /// <summary>Visual Studio itself starts the server when a .csxm file is opened.</summary>
    public Task LoadAsync() => _starting is not null ? Task.CompletedTask : _loading ??= broker.LoadAsync(new Metadata(), this);

    /// <summary>The server can't start while the UI thread waits for it. Don't block that before this is true.</summary>
    public bool IsReady => _server.Task.Status == TaskStatus.RanToCompletion;

    private async Task<T> AskAsync<T>(string method, object parameters, CancellationToken cancel)
    {
        await LoadAsync();
        var server = await _server.Task.WithCancellation(cancel);
        return await server.InvokeWithParameterObjectAsync<T>(method, parameters, cancel);
    }

    /// <summary>The rename is done, so the server can change the other files.</summary>
    public async Task RenamedAsync(string newName) => await (await _server.Task).InvokeWithParameterObjectAsync("fibra/renamed", new { newName });
#pragma warning restore VSTHRD003

    private sealed class Metadata : ILanguageClientMetadata
    {
        public string? ClientName => null;
        public IEnumerable<string> ContentTypes => [CsxmContentType.Name];
    }

    public Task<Connection?> ActivateAsync(CancellationToken token)
    {
        var folder = Path.GetDirectoryName(typeof(FibraLanguageClient).Assembly.Location);
        var process = Process.Start(new ProcessStartInfo("dotnet", $"\"{Path.Combine(folder, "server", "Fibra.LanguageServer.dll")}\"")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        });
        return Task.FromResult<Connection?>(new(process.StandardOutput.BaseStream, process.StandardInput.BaseStream));
    }
}
