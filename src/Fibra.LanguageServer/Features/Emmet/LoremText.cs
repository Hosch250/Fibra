using System.Globalization;
using System.Text.RegularExpressions;

namespace Fibra.LanguageServer.Features.Emmet;

/// <summary>
/// The text for "lorem", or "lorem10" for ten words. Each text goes on where the last one stopped, so that they differ but
/// an abbreviation always expands to the same.
/// </summary>
internal sealed partial class LoremText
{
    private const int UsualWords = 30, MaxWords = 10_000;

    private static readonly string[] Passage = """
        Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore magna aliqua.
        Ut enim ad minim veniam, quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo consequat.
        Duis aute irure dolor in reprehenderit in voluptate velit esse cillum dolore eu fugiat nulla pariatur.
        Excepteur sint occaecat cupidatat non proident, sunt in culpa qui officia deserunt mollit anim id est laborum.
        """.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private int _written;

    public static bool Is(string? name) => name is not null && Name().IsMatch(name);

    /// <summary>Null when it would be too much, with all texts before it.</summary>
    /// <param name="name">For which <see cref="Is"/> is true.</param>
    public string? Next(string name)
    {
        var digits = Name().Match(name).Groups["words"].Value;
        var count = UsualWords;
        if (digits != "" && !int.TryParse(digits, CultureInfo.InvariantCulture, out count) || count is 0 || count > MaxWords - _written) return null;
        var text = string.Join(" ", Enumerable.Range(_written, count).Select(i => Passage[i % Passage.Length])).TrimEnd('.', ',');
        _written += count;
        return char.ToUpperInvariant(text[0]) + text[1..] + ".";
    }

    [GeneratedRegex("^lorem(?<words>[0-9]*)$")]
    private static partial Regex Name();
}
