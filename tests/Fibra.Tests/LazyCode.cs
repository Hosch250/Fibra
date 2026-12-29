namespace Fibra.Tests;

/// <summary>A lazy component whose code loads when the test says so.</summary>
internal sealed class LazyCode
{
    private static int _assemblies;
    private static readonly Dictionary<string, LazyCode> All = [];
    private readonly string _name = $"Lazy{Interlocked.Increment(ref _assemblies)}";
    public TaskCompletionSource Loading { get; private set; } = new();
    public int Loads { get; private set; }

    static LazyCode() => LazyAssembly.Loader = name =>
    {
        LazyCode code;
        lock (All) code = All[name];
        code.Loads++;
        return code.Loading.Task;
    };

    public LazyCode() { lock (All) All[_name] = this; }

    public Element Create(Func<Node?> body) => new LazyElement(_name, LazyAssembly.Get(_name), () => Probe.Create(body), null);
    public Task Preload() => LazyAssembly.Get(_name).LoadAsync();
    public void Retry() => Loading = new();
}
