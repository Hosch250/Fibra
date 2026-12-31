namespace Fibra.Compiler.Css;

/// <summary>The names of @keyframes, and where the animations of the same file use them.</summary>
public sealed partial class CssModule
{
    /// <summary>What a word in "animation" means when it isn't a name. Of two words for the same thing, the second is the name.</summary>
    private static readonly Dictionary<string, string> Keywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["linear"] = "easing", ["ease"] = "easing", ["ease-in"] = "easing", ["ease-out"] = "easing", ["ease-in-out"] = "easing",
        ["step-start"] = "easing", ["step-end"] = "easing", ["infinite"] = "count",
        ["normal"] = "direction", ["reverse"] = "direction", ["alternate"] = "direction", ["alternate-reverse"] = "direction",
        ["none"] = "fill", ["forwards"] = "fill", ["backwards"] = "fill", ["both"] = "fill",
        ["running"] = "state", ["paused"] = "state",
    };

    /// <summary>Those that every property has. @keyframes can't have them as a name.</summary>
    private static readonly string[] KeywordsOfAll = ["initial", "inherit", "unset", "revert", "revert-layer", "default"];

    private readonly List<CssName> _keyframes = [];
    private readonly HashSet<string> _otherAnimations = [];

    /// <summary>The values that can have names. They're read last, because the @keyframes can come after them.</summary>
    private readonly List<(int Start, int End, bool IsShorthand)> _animations = [];

    /// <summary>
    /// The names of the file's @keyframes, and after them their uses. An animation that isn't in the file isn't here,
    /// because it can be one of the whole page.
    /// </summary>
    public IReadOnlyList<CssName> Keyframes => _keyframes;

    /// <summary>Whether the file uses an animation that isn't in it. One with that name would take its place.</summary>
    public bool UsesOtherAnimation(string name) => _otherAnimations.Contains(name);

    /// <summary>Whether "animation" can take the word for something else than a name.</summary>
    public static bool IsKeyword(string word) => Keywords.ContainsKey(word) || KeywordsOfAll.Contains(word, StringComparer.OrdinalIgnoreCase);

    /// <summary>Reads the name after "@keyframes".</summary>
    private void ReadAtRule(int start, int end)
    {
        start = CssTokens.SkipSpace(_css, start);
        if (WithoutPrefix(AtRuleName(start)) != "keyframes") return;
        var i = CssTokens.SkipSpace(_css, CssTokens.End(_css, start + 1));
        if (i >= end) return;
        if (IsGlobal(i)) ReadGlobal(i);
        else if (KeyframesAt(i) is { } name) _keyframes.Add(name);
    }

    private void ReadDeclaration(int start, int end)
    {
        start = CssTokens.SkipSpace(_css, start);
        if (!CssTokens.IsNameStart(_css, start)) return;
        var nameEnd = CssTokens.EndOfName(_css, start);
        var colon = CssTokens.SkipSpace(_css, nameEnd);
        if (colon >= end || _css[colon] != ':') return;
        if (_css[start..nameEnd].Equals("composes", StringComparison.OrdinalIgnoreCase)) ReadComposes(start, colon + 1, end);
        var property = WithoutPrefix(_css[start..nameEnd]);
        if (property is "animation" or "animation-name") _animations.Add((colon + 1, end, property == "animation"));
    }

    private void ReadAnimations()
    {
        var names = new HashSet<string>(_keyframes.Select(k => k.Name));
        foreach (var (start, end, isShorthand) in _animations) ReadAnimation(start, end, isShorthand, names);
    }

    private void ReadAnimation(int start, int end, bool isShorthand, HashSet<string> names)
    {
        var known = new HashSet<string>(); // of the current animation in a list of them
        for (var i = start; i < end;)
        {
            if (_css[i] == '!') return; // Only "!important" can follow.
            if (_css[i] == ',') known.Clear();
            if (IsGlobal(i)) i = ReadGlobal(i);
            else if (_css[i] is >= '0' and <= '9') i = CssTokens.EndOfName(_css, i); // The "s" of "1s" is no name.
            else if (KeyframesAt(i) is not { } word) i = CssTokens.End(_css, i);
            else if (word.Start == i && CssTokens.StartsWith(_css, i + word.Length, "(")) i = ReadFunction(word, isShorthand, names);
            else
            {
                var isKeyword = isShorthand && word.Start == i && Keywords.TryGetValue(word.Name, out var meaning) && known.Add(meaning);
                if (!isKeyword && names.Contains(word.Name)) _keyframes.Add(word);
                else if (!isKeyword) _otherAnimations.Add(word.Name);
                i = CssTokens.End(_css, i);
            }
        }
    }

    /// <summary>Returns where the function ends.</summary>
    private int ReadFunction(CssName function, bool isShorthand, HashSet<string> names)
    {
        var open = function.Start + function.Length;
        var close = CssTokens.ClosingParenthesis(_css, open);
        foreach (var (start, end) in ResultsOf(function.Name, open + 1, close)) ReadAnimation(start, end, isShorthand, names);
        return Math.Min(close + 1, _css.Length);
    }

    /// <summary>The parts that can have a name: "spin" in "var(--x, spin)" and in "if(style(--x): spin; else: none)".</summary>
    private IEnumerable<(int Start, int End)> ResultsOf(string function, int start, int end)
    {
        var (before, after) = function.ToLowerInvariant() switch { "var" => (',', '\0'), "if" => (':', ';'), _ => default };
        if (before == default) yield break;
        int? result = null;
        for (var i = start; i < end; i = CssTokens.End(_css, i))
        {
            if (_css[i] == '(') i = CssTokens.ClosingParenthesis(_css, i);
            else if (result is null && _css[i] == before) result = i + 1;
            else if (result is { } from && _css[i] == after)
            {
                yield return (from, i);
                result = null;
            }
        }
        if (result is { } last) yield return (last, end);
    }

    /// <summary>A word, or a string, which is another way to write the name. Null for anything else.</summary>
    private CssName? KeyframesAt(int i)
    {
        if (CssTokens.IsNameStart(_css, i)) return NameBetween(CssNameKind.Keyframes, i, CssTokens.EndOfName(_css, i));
        if (_css[i] is not ('"' or '\'')) return null;
        var close = CssTokens.End(_css, i) - 1;
        return close > i + 1 && _css[close] == _css[i] ? NameBetween(CssNameKind.Keyframes, i + 1, close) : null;
    }

    /// <summary>"-webkit-animation" is "animation".</summary>
    private static string WithoutPrefix(string name)
    {
        var end = name.StartsWith("-", StringComparison.Ordinal) && !name.StartsWith("--", StringComparison.Ordinal) ? name.IndexOf('-', 1) : -1;
        return name[(end + 1)..].ToLowerInvariant();
    }
}
