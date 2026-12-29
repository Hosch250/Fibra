using System.ComponentModel.Composition;
using System.Diagnostics;
using System.IO;
using Microsoft.VisualStudio.LanguageServer.Client;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Threading;
using Microsoft.VisualStudio.Utilities;
using StreamJsonRpc;

namespace Fibra.VisualStudio;

/// <summary>
/// Starts the language server when a .csxm file is opened, or a .cs file next to those. Visual Studio does the rest: the features are its own, and what
/// it does differently from other editors is in the server (VisualStudio.cs).
/// </summary>
[Export, Export(typeof(ILanguageClient)), ContentType(CsxmContentType.Name)]
[method: ImportingConstructor]
internal sealed class FibraLanguageClient(ILanguageClientBroker broker) : ILanguageClient, ILanguageClientCustomMessage2
{
    private TaskCompletionSource<JsonRpc> _server = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private JsonRpc? _starting;
    private Task? _loading;

    public string Name => "Fibra";
    public IEnumerable<string>? ConfigurationSections => null;
    public object? InitializationOptions => null;
    /// <summary>The server asks for these itself.</summary>
    public IEnumerable<string>? FilesToWatch => null;
    public bool ShowNotificationOnInitializeFailed => true;

    public event AsyncEventHandler<EventArgs>? StartAsync;
    public event AsyncEventHandler<EventArgs>? StopAsync { add { } remove { } }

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
        _server.SetResult(_starting!);
        return Task.CompletedTask;
    }

    public Task<InitializationFailureContext?> OnServerInitializeFailedAsync(ILanguageClientInitializationInfo state)
    {
        var message = $"The Fibra language server didn't start. It needs the .NET 11 SDK. {state.InitializationException?.Message}";
        _server.TrySetException(new InvalidOperationException(message));
        return Task.FromResult<InitializationFailureContext?>(new() { FailureMessage = message });
    }

    // The user can cancel the wait, also when Visual Studio starts the server on the thread that is waiting.
#pragma warning disable VSTHRD003
    /// <summary>Tells the server about a rename in .cs files. Returns whether it has changes for other files.</summary>
    public Task<bool> RenamingAsync(string rqName, string newName, string project, CancellationToken cancel) =>
        AskAsync("fibra/renaming", new { rqName, newName, project }, cancel);

    /// <summary>The same for a rename that starts at a position. False when Visual Studio is going to tell which symbol it is.</summary>
    public Task<bool> RenamingAtAsync(string path, SnapshotPoint at, CancellationToken cancel)
    {
        var line = at.GetContainingLine();
        var textDocument = new { uri = new Uri(path).AbsoluteUri, text = at.Snapshot.GetText() };
        return AskAsync("fibra/renamingAt", new { textDocument, position = new { line = line.LineNumber, character = at - line.Start } }, cancel);
    }

    /// <summary>Visual Studio itself starts the server when a .csxm file is opened.</summary>
    public Task LoadAsync() => _starting is not null ? Task.CompletedTask : _loading ??= broker.LoadAsync(new Metadata(), this);

    private async Task<bool> AskAsync(string method, object parameters, CancellationToken cancel)
    {
        await LoadAsync();
        var server = await _server.Task.WithCancellation(cancel);
        return await server.InvokeWithParameterObjectAsync<bool>(method, parameters, cancel);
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
