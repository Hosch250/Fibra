namespace Fibra.Tests;

/// <summary>A page, a server and a clock for tests of queries.</summary>
public abstract class QueryTestBase
{
    private protected static readonly AsyncLocal<QueryCache?> Cache = new();
    static QueryTestBase() => QueryCache.Finder = () => Cache.Value;

    private protected readonly FakeHost _host = new() { Tick = TimeSpan.FromMilliseconds(5) };
    private protected readonly FakeServer _server = new();
    private protected readonly Clock _clock = new();
    private protected readonly Query<string, string> _query;
    private protected readonly QueryCache _cache;

    private protected sealed class Clock : TimeProvider
    {
        public TimeSpan Now { get; set; } = TimeSpan.FromHours(1);
        public override long GetTimestamp() => Now.Ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    }

    protected QueryTestBase()
    {
        OneThread.Use();
        Cache.Value = _cache = new(_clock);
        _query = new(_server.Get);
    }

    private protected Element Data(string key) => Probe.Create(() => Html.b(null, UseTask(_query, key)));
    private protected static Element Loading(params Node?[] children) => Suspense.Create(fallback: "loading ", children: [.. children]);

    private protected string Answer(string key, string? value = null)
    {
        _server.Answer(key, value);
        return _host.Settle();
    }

    /// <summary>Shows the data for these keys, each in a Suspense of its own.</summary>
    private protected string Show(params string[] keys)
    {
        _host.Render(Fragment.Create([.. keys.Select((key, i) => Fragment.Create([Loading(Data(key))], key: i))]));
        return _host.Settle();
    }
}
