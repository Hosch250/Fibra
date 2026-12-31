namespace Fibra.Compiler.Css;

/// <summary>A class that another one is composed of.</summary>
/// <param name="Name">Where it's written, after "composes".</param>
/// <param name="Source">What's after "from": the text of a string, or "global". Null for the same file.</param>
public sealed record CssComposition(CssName Name, CssSource? Source);

/// <param name="Path">As it's written, from the folder of the CSS file. Null for "global", whose classes keep their names.</param>
public sealed record CssSource(string? Path, int Start, int Length);

/// <summary>The "composes" of classes (spec 5.12). Browsers don't know it, so the bundle doesn't have it.</summary>
public sealed partial class CssModule
{
    /// <summary>What's open at a place in the file.</summary>
    /// <param name="Classes">Those of a rule for nothing else, such as ".a, .b". Null for other rules.</param>
    private sealed record Block(IReadOnlyList<CssName>? Classes);

    private readonly Stack<Block> _blocks = new();
    private readonly Dictionary<string, List<CssComposition>> _compositions = [];
    private readonly List<(int Start, int Length, string Message)> _wrongCompositions = [];

    /// <summary>By the class that has them.</summary>
    public IReadOnlyDictionary<string, List<CssComposition>> Compositions => _compositions;

    /// <summary>Each once, also in a rule for several classes.</summary>
    public IEnumerable<CssComposition> AllCompositions => _compositions.Values.SelectMany(list => list).Distinct();

    /// <summary>Where a "composes" can't be, or isn't finished.</summary>
    public IReadOnlyList<(int Start, int Length, string Message)> WrongCompositions => _wrongCompositions;

    private void OpenBlock(int start, int end, int firstClass)
    {
        start = CssTokens.SkipSpace(_css, start);
        if (_css[start] != '@') _blocks.Push(new(ClassesOnly(start, end, firstClass)));
        // A layer only sets the order. With other at-rules, it would look as if a class is composed in some cases only.
        else _blocks.Push(AtRuleName(start).Equals("layer", StringComparison.OrdinalIgnoreCase) && _blocks.Count > 0 ? _blocks.Peek() : new(null));
    }

    /// <summary>The classes of a selector such as ".a, .b". Null when it has anything else.</summary>
    /// <param name="firstClass">The index of the first one that was read from it.</param>
    private List<CssName>? ClassesOnly(int start, int end, int firstClass)
    {
        var classes = _classes.GetRange(firstClass, _classes.Count - firstClass);
        foreach (var name in classes)
        {
            if (start >= end || _css[start] != '.' || name.Start != start + 1) return null;
            start = CssTokens.SkipSpace(_css, name.Start + name.Length);
            if (start < end && _css[start] == ',') start = CssTokens.SkipSpace(_css, start + 1);
            else if (start < end) return null;
        }
        return classes.Count > 0 && start >= end ? classes : null;
    }

    /// <param name="start">Where the property starts.</param>
    /// <param name="value">What's after the colon.</param>
    /// <param name="end">The ";" or "}".</param>
    private void ReadComposes(int start, int value, int end)
    {
        _removed.Add((start, (end < _css.Length && _css[end] == ';' ? end + 1 : end) - start));
        if (_blocks.Count == 0 || _blocks.Peek().Classes is not { } owners)
        {
            _wrongCompositions.Add((start, "composes".Length, "'composes' only works in a rule for a class and nothing else, such as '.name { … }'."));
            return;
        }

        while (true)
        {
            var next = EndOfItem(value, end);
            if (ReadItem(value, next) is { } compositions) AddCompositions(owners, compositions);
            else _wrongCompositions.Add((start, "composes".Length, "'composes' needs names of classes, and then possibly 'from \"./other.module.css\"' or 'from global'."));
            if (next >= end) return;
            value = next + 1;
        }
    }

    private void AddCompositions(IReadOnlyList<CssName> owners, List<CssComposition> compositions)
    {
        foreach (var owner in owners)
        {
            if (!_compositions.TryGetValue(owner.Name, out var list)) _compositions.Add(owner.Name, list = []);
            list.AddRange(compositions);
        }
    }

    /// <summary>The "," in "a from 'x', b from 'y'", or the end.</summary>
    private int EndOfItem(int start, int end)
    {
        while (start < end && _css[start] != ',') start = CssTokens.End(_css, start);
        return Math.Min(start, end);
    }

    /// <summary>Such as "a b from 'x'". Null when it's something else.</summary>
    private List<CssComposition>? ReadItem(int start, int end)
    {
        var names = new List<CssName>();
        CssSource? source = null;
        for (var i = CssTokens.SkipSpace(_css, start); i < end; i = CssTokens.SkipSpace(_css, i))
        {
            if (source is not null || !CssTokens.IsNameStart(_css, i)) return null;
            var name = NameBetween(CssNameKind.Class, i, CssTokens.EndOfName(_css, i));
            i = name.Start + name.Length;
            if (name.Name != "from" || names.Count == 0) names.Add(name);
            else if (ReadSource(CssTokens.SkipSpace(_css, i), end) is { } read) i = (source = read).Start + source.Length;
            else return null;
        }
        return names.Count > 0 ? names.ConvertAll(name => new CssComposition(name, source)) : null;
    }

    private CssSource? ReadSource(int start, int end)
    {
        if (start >= end) return null;
        var length = CssTokens.End(_css, start) - start;
        var text = _css.Substring(start, length);
        if (text == "global") return new(null, start, length);
        return text[0] is '"' or '\'' && length > 2 && text[^1] == text[0] ? new(CssTokens.Unescape(text[1..^1]), start, length) : null;
    }
}
