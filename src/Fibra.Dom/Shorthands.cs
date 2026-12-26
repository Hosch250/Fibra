namespace Fibra;

/// <summary>Which CSS properties can change each other, such as "margin" and "margin-left".</summary>
internal static class Shorthands
{
    /// <summary>First words that differ from that of the shorthand: "gap" sets "row-gap".</summary>
    private static readonly Dictionary<string, string> Groups = new()
    {
        ["line"] = "font",
        ["top"] = "inset", ["right"] = "inset", ["bottom"] = "inset", ["left"] = "inset",
        ["row"] = "gap", ["column"] = "gap", ["columns"] = "gap",
        ["align"] = "place", ["justify"] = "place",
        ["white"] = "text",
        ["word"] = "overflow", // "word-wrap" is the old name of "overflow-wrap"
    };

    /// <summary>Also true for some that don't, such as "border-top" and "border-left". Writing those again is harmless.</summary>
    public static bool AreRelated(string first, string second) =>
        first == "all" || second == "all" || (IsStandard(first) && IsStandard(second) && GroupOf(first) == GroupOf(second));

    /// <summary>Not a variable, such as "--gap", and not a browser's own.</summary>
    private static bool IsStandard(string property) => property[0] != '-';

    private static string GroupOf(string property)
    {
        var word = property.Split('-', 2)[0];
        return Groups.GetValueOrDefault(word, word);
    }
}
