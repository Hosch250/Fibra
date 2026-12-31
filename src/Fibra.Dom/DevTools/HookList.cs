using System.Text.RegularExpressions;

namespace Fibra;

/// <summary>A hook of a component, as DevTools lists it.</summary>
/// <param name="Variable">What its result is called in the code, if that's known.</param>
/// <param name="Cell">What the hook keeps.</param>
internal sealed record HookEntry(string? Variable, string Hook, object Cell)
{
    public bool IsState => Cell is IInspectable { IsState: true };
}

/// <summary>Finds the hooks that have something to show, and their names in the code.</summary>
internal static partial class HookList
{
    private const string UseId = nameof(State.UseId);

    /// <summary>Without effects, which have no value.</summary>
    public static List<object> CellsOf(Fiber fiber)
    {
        var shown = new List<object>();
        var cells = fiber.Cells ?? [];
        for (var i = 0; i < cells.Count; i++)
        {
            if (cells[i] is IInspectable or string) shown.Add(cells[i]);
            if (cells[i] is not IQueryHook) continue;
            // The hook before it only waits for the first data, and the next one is a function.
            shown.RemoveAt(shown.Count - 1);
            i++;
        }
        return shown;
    }

    public static List<HookEntry> Of(Fiber fiber)
    {
        var cells = CellsOf(fiber);
        var hooks = cells.ConvertAll(cell => new HookEntry(null, cell is IInspectable hook ? hook.Hook : UseId, cell));
        var calls = ReadCalls(((ComponentElement)fiber.Pending!).HookSignature);
        AddNames(hooks, calls, fiber.HasAllHooks);
        return hooks;
    }

    /// <summary>
    /// The signature that hot reload uses has the names. A custom hook can be made of any number of others, so names are
    /// matched from both ends up to the first one. If it's the only one, what's left in the middle belongs to it.
    /// </summary>
    /// <param name="isComplete">False when the component waits for data on its first render, and doesn't have its last hooks yet.</param>
    private static void AddNames(List<HookEntry> hooks, List<(string? Variable, string Hook)> calls, bool isComplete)
    {
        var (start, end) = (0, 0);
        while (start < Math.Min(calls.Count, hooks.Count) && calls[start].Hook == hooks[start].Hook)
        {
            hooks[start] = hooks[start] with { Variable = calls[start].Variable };
            start++;
        }
        while (isComplete && start + end < Math.Min(calls.Count, hooks.Count) && calls[^(end + 1)].Hook == hooks[^(end + 1)].Hook)
        {
            end++;
            hooks[^end] = hooks[^end] with { Variable = calls[^end].Variable };
        }
        if (calls.Count - start - end != 1) return;
        var (variable, custom) = calls[start];
        for (var i = start; i < hooks.Count - end; i++) hooks[i] = hooks[i] with { Variable = variable, Hook = $"{custom} › {hooks[i].Hook}" };
    }

    /// <summary>The hooks that can have a value, in the order of the code.</summary>
    private static List<(string? Variable, string Hook)> ReadCalls(string signature)
    {
        var calls = new List<(string?, string)>();
        foreach (var call in Split(signature))
        {
            var match = Call().Match(call);
            if (!match.Success || match.Groups["hook"].Value is "UseEffect" or "UseLayoutEffect") continue;
            calls.Add((VariableIn(match.Groups["target"].Value), match.Groups["hook"].Value));
        }
        return calls;
    }

    /// <summary>At each "; " that isn't inside brackets or quotes, because the first value of a state can be any code.</summary>
    private static IEnumerable<string> Split(string signature)
    {
        var (start, depth, quote) = (0, 0, '\0');
        for (var i = 0; i < signature.Length; i++)
        {
            var c = signature[i];
            if (quote != '\0')
            {
                if (c == '\\') i++;
                else if (c == quote) quote = '\0';
            }
            else if (c is '"' or '\'') quote = c;
            else if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (c == ';' && depth == 0)
            {
                yield return signature[start..i];
                start = i + 2;
            }
        }
        if (start < signature.Length) yield return signature[start..];
    }

    /// <summary>The first name in "count", "int count" or "var ( count , setCount )".</summary>
    private static string? VariableIn(string target)
    {
        var first = target[(target.IndexOf('(') + 1)..].Split(',', ')')[0].Trim();
        var name = first[(first.LastIndexOf(' ') + 1)..];
        return name is "" or "_" ? null : name;
    }

    [GeneratedRegex(@"^((?<target>[^=]+?) = )?([\w.: ]+\. )?(?<hook>Use\w+)( <|\()")]
    private static partial Regex Call();
}
