using System.Collections.Immutable;

namespace Fibra;

/// <summary>
/// An address within the app, such as "/orders/5?tab=items#notes". Two are equal when they have the same text. It
/// converts to a string, so it can be passed to a Link.
/// </summary>
public sealed class Address : IEquatable<Address>
{
    /// <summary>
    /// Browsers read "//example.com" as another site, and so do links with the address in them. They take "\" for "/", and
    /// skip tabs and line breaks.
    /// </summary>
    private static readonly char[] IgnoredAtStart = ['/', '\\', '\t', '\r', '\n'];

    private Address(string path, QueryValues query, string hash)
    {
        Path = path;
        Query = query;
        Hash = hash;
        Segments = [.. path.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString)];
    }

    /// <summary>As in the address bar, so with escapes such as "%20". It starts with "/".</summary>
    public string Path { get; }

    /// <summary>
    /// The parts of the path without escapes, for a switch: "/orders/5" is ["orders", "5"], and "/" is []. A "/" at the
    /// end makes no difference.
    /// </summary>
    public ImmutableArray<string> Segments { get; }

    /// <summary>The part after "?".</summary>
    public QueryValues Query { get; }

    /// <summary>The part after "#", without escapes. Empty when there's none.</summary>
    public string Hash { get; }

    /// <summary>Reads an address such as "/orders?page=2".</summary>
    public static Address Parse(string address)
    {
        var (beforeHash, hash) = Split(address, '#');
        var (path, query) = Split(beforeHash, '?');
        return new("/" + path.TrimStart(IgnoredAtStart), QueryValues.Parse(query), Uri.UnescapeDataString(hash));
    }

    /// <summary>The same page with one query value changed, or without it when the value is null. The hash is left out.</summary>
    public Address WithQuery(string name, string? value) => new(Path, Query.With(name, value), "");

    /// <summary>The whole address, with escapes.</summary>
    public override string ToString() => Path + Query + (Hash == "" ? "" : "#" + Uri.EscapeDataString(Hash));
    /// <summary>The whole address, for a link or To().</summary>
    public static implicit operator string(Address address) => address.ToString();

    /// <summary>Whether it's the same address.</summary>
    public bool Equals(Address? other) => other is not null && ToString() == other.ToString();
    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as Address);
    /// <inheritdoc/>
    public override int GetHashCode() => ToString().GetHashCode();

    /// <summary>
    /// Whether a link to the other address leads to what's shown now. A link that says nothing about a query value still
    /// does: "/orders" is current on "/orders?page=2".
    /// </summary>
    internal bool IsShownBy(Address link) =>
        IsSamePage(link) && Query.Contains(link.Query) && (link.Hash == "" || link.Hash == Hash);

    /// <summary>Whether only the query or the hash differ, if anything.</summary>
    internal bool IsSamePage(Address other) => Segments.SequenceEqual(other.Segments);

    private static (string Before, string After) Split(string text, char separator) =>
        text.IndexOf(separator) is >= 0 and var at ? (text[..at], text[(at + 1)..]) : (text, "");
}
