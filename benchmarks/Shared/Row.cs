using System.Collections.Immutable;

namespace Bench;

/// <summary>One row of the table. Both apps use this code, so that only the frameworks differ.</summary>
public sealed record Row(int Id, string Label);

/// <summary>The changes that the buttons make.</summary>
public static class Rows
{
    private static readonly string[] Adjectives = ["pretty", "large", "tall", "short", "clean", "helpful", "odd", "quaint", "cheap", "fancy"];
    private static readonly string[] Colors = ["red", "yellow", "blue", "green", "pink", "brown", "purple", "white", "black", "orange"];
    private static readonly string[] Nouns = ["table", "chair", "house", "desk", "car", "pony", "cookie", "burger", "pizza", "mouse"];

    private static int s_nextId = 1;

    /// <summary>The labels depend on the ids only, so both apps show the same.</summary>
    public static ImmutableArray<Row> Create(int count)
    {
        var rows = ImmutableArray.CreateBuilder<Row>(count);
        for (var i = 0; i < count; i++)
        {
            var id = s_nextId++;
            rows.Add(new(id, $"{Adjectives[id * 7 % 10]} {Colors[id / 10 % 10]} {Nouns[id * 3 % 10]}"));
        }
        return rows.MoveToImmutable();
    }

    public static ImmutableArray<Row> ChangeEveryTenth(ImmutableArray<Row> rows) =>
        [.. rows.Select((row, i) => i % 10 == 0 ? row with { Label = row.Label + " !" } : row)];

    /// <summary>The second row and the second to last.</summary>
    public static ImmutableArray<Row> Swap(ImmutableArray<Row> rows)
    {
        var changed = rows.ToBuilder();
        (changed[1], changed[^2]) = (changed[^2], changed[1]);
        return changed.ToImmutable();
    }

    public static ImmutableArray<Row> Remove(ImmutableArray<Row> rows, int id) => rows.RemoveAll(row => row.Id == id);
}
