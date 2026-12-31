namespace Fibra;

/// <summary>Finds which children of a changed list have to move.</summary>
internal static class Moves
{
    /// <summary>
    /// The fewest that have to move. The others are the longest series whose old positions rise, so they are in the right
    /// order already. Each move costs time in the browser, and an element that moves loses its focus and scroll position.
    /// </summary>
    /// <param name="children">In their new order.</param>
    public static List<T> Fewest<T>(List<(T Child, int OldIndex)> children)
    {
        // For each length, the child that ends the best series so far: the one with the lowest old position.
        var ends = new List<int>();
        var previous = new int[children.Count];
        for (var i = 0; i < children.Count; i++)
        {
            var length = CountLower(children, ends, children[i].OldIndex);
            previous[i] = length == 0 ? -1 : ends[length - 1];
            if (length == ends.Count) ends.Add(i);
            else ends[length] = i;
        }

        var moves = new List<T>();
        if (ends.Count == children.Count) return moves;
        var staying = ends[^1];
        for (var i = children.Count - 1; i >= 0; i--)
        {
            if (i == staying) staying = previous[i];
            else moves.Add(children[i].Child);
        }
        return moves;
    }

    /// <summary>How many series end before the position. Their ends rise, so half of them can be ruled out each time.</summary>
    private static int CountLower<T>(List<(T Child, int OldIndex)> children, List<int> ends, int oldIndex)
    {
        // Most children come after all others so far.
        if (ends.Count == 0 || children[ends[^1]].OldIndex < oldIndex) return ends.Count;
        var (low, high) = (0, ends.Count - 1);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (children[ends[middle]].OldIndex < oldIndex) low = middle + 1;
            else high = middle;
        }
        return low;
    }
}
