namespace Fibra.VisualStudio;

// What the server answers to "fibra/references" and, for StyleName, "textDocument/prepareRename". See Protocol/Messages.cs there.

internal sealed record AllReferences(string Symbol, IReadOnlyList<Reference> References);
internal sealed record Reference(Location Location, string Project, string? Type, string? Member, IReadOnlyList<CodePart> Line);
internal sealed record CodePart(string Text, string Classification, bool IsReference);
internal sealed record Location(string Uri, Range Range)
{
    public string Path => new Uri(Uri).LocalPath;
}
internal sealed record Range(Position Start);
internal sealed record StyleName(string Placeholder);
internal sealed record Position(int Line, int Character);
