using System.Collections.Immutable;

namespace Bench;

/// <summary>The text of the form's fields.</summary>
public static class Fields
{
    public static ImmutableArray<string> Create() => [.. Enumerable.Range(1, 200).Select(i => $"Value {i}")];
    public static int CountLetters(ImmutableArray<string> fields) => fields.Sum(field => field.Length);
}
