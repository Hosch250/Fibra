namespace Fibra.Tests;

/// <summary>Answers when the test says so, and remembers what was asked and cancelled.</summary>
internal sealed class FakeServer
{
    private readonly List<(string Key, TaskCompletionSource<string> Answer, CancellationToken Token)> _open = [];

    public List<string> Asked { get; } = [];
    public List<string> Cancelled { get; } = [];
    /// <summary>What was asked, and neither answered nor cancelled.</summary>
    public IEnumerable<string> Open => _open.Where(o => !o.Token.IsCancellationRequested).Select(o => o.Key);

    public Task<string> Get(string key, CancellationToken token)
    {
        Asked.Add(key);
        token.Register(() => Cancelled.Add(key));
        var answer = new TaskCompletionSource<string>();
        _open.Add((key, answer, token));
        return answer.Task;
    }

    public void Answer(string key, string? value = null) => Take(key).SetResult(value ?? $"<{key}>");
    public void Fail(string key) => Take(key).SetException(new IOException($"no {key}"));

    /// <summary>Answers one of the open questions. Returns whether there was any.</summary>
    public bool AnswerAny(Random random)
    {
        if (Open.ToList() is not { Count: > 0 } open) return false;
        Answer(open[random.Next(open.Count)]);
        return true;
    }

    private TaskCompletionSource<string> Take(string key)
    {
        var index = _open.FindIndex(o => o.Key == key);
        var answer = _open[index].Answer;
        _open.RemoveAt(index);
        return answer;
    }

    /// <summary>Ends what is left, because xUnit waits for it.</summary>
    public void Close()
    {
        while (_open.Count > 0) Take(_open[0].Key).SetCanceled();
    }
}
