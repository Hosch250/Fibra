namespace Fibra.Browser;

/// <summary>
/// A value on its way to JavaScript or back. It's only text and bytes, so it can also go to another process.
/// </summary>
/// <param name="Json">Has {"$bytes": index} in the place of each byte array.</param>
/// <param name="Bytes">The byte arrays, in the order of their index.</param>
public sealed record JsMessage(string Json, IReadOnlyList<byte[]> Bytes)
{
    /// <summary>What wrote it, so that a test's stand-in for a module can read it.</summary>
    internal JsonFormat? Format { get; init; }

    /// <summary>Equal when the JSON and the content of the byte arrays are.</summary>
    public bool Equals(JsMessage? other) =>
        other is not null && Json == other.Json && Bytes.Count == other.Bytes.Count
        && Bytes.Zip(other.Bytes).All(pair => pair.First.AsSpan().SequenceEqual(pair.Second));

    /// <inheritdoc/>
    public override int GetHashCode() => Json.GetHashCode();
}
