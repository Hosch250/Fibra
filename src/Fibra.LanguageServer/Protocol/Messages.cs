using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fibra.LanguageServer.Protocol;

// The part of the Language Server Protocol 3.17 that the server uses. Names and values are the protocol's.

public sealed record Position(int Line, int Character);
public sealed record Range(Position Start, Position End);
public sealed record Location(string Uri, Range Range);
public sealed record TextEdit(Range Range, string NewText);
public sealed record WorkspaceEdit(Dictionary<string, List<TextEdit>> Changes);

public sealed record DocumentId(string Uri);
public sealed record DocumentItem(string Uri, string Text);
public sealed record ContentChange(Range? Range, string Text);

public sealed record WorkspaceFolder(string Uri);
public sealed record InitializeParams(WorkspaceFolder[]? WorkspaceFolders, string? RootUri, ClientCapabilities? Capabilities = null);
public sealed record ClientCapabilities(
    WorkspaceCapabilities? Workspace = null, TextDocumentCapabilities? TextDocument = null, [property: JsonPropertyName("_vs_supportsVisualStudioExtensions")] bool IsVisualStudio = false);
public sealed record WorkspaceCapabilities(DynamicCapability? DidChangeWatchedFiles);
public sealed record TextDocumentCapabilities(DynamicCapability? Synchronization, DynamicCapability? Rename, DynamicCapability? References, DynamicCapability? Definition);
public sealed record DynamicCapability(bool DynamicRegistration);
public sealed record DidOpenParams(DocumentItem TextDocument);
public sealed record DidChangeParams(DocumentId TextDocument, ContentChange[] ContentChanges);
public sealed record DidCloseParams(DocumentId TextDocument);
public sealed record DidChangeWatchedFilesParams(FileEvent[] Changes);
public sealed record FileEvent(string Uri, FileChangeType Type);
public enum FileChangeType { Created = 1, Changed = 2, Deleted = 3 }

public sealed record DocumentParams(DocumentId TextDocument);
public sealed record PositionParams(DocumentId TextDocument, Position Position);
public sealed record ReferenceParams(DocumentId TextDocument, Position Position, ReferenceContext Context);
public sealed record ReferenceContext(bool IncludeDeclaration);
public sealed record RenameParams(DocumentId TextDocument, Position Position, string NewName);
public sealed record SymbolRenameParams(string RqName, string NewName, string Project);
public sealed record PositionRenameParams(DocumentItem TextDocument, Position Position);
public sealed record RenamedParams(string NewName);
/// <param name="Unsaved">As in <see cref="AllReferencesParams"/>.</param>
public sealed record RenameAndApplyParams(DocumentId TextDocument, Position Position, string NewName, DocumentItem[] Unsaved);
/// <param name="Unsaved">Documents with changes that aren't on disk, which the server can't know of.</param>
public sealed record AllReferencesParams(DocumentId TextDocument, Position Position, DocumentItem[] Unsaved);
public sealed record FormattingParams(DocumentId TextDocument, Range? Range, FormattingOptions Options);
public sealed record FormattingOptions(int TabSize, bool InsertSpaces);
public sealed record CompletionParams(DocumentId TextDocument, Position Position, CompletionContext? Context);
public sealed record CompletionContext(int TriggerKind, string? TriggerCharacter);

public sealed record Diagnostic(Range Range, DiagnosticSeverity Severity, string Code, string Source, string Message);
public enum DiagnosticSeverity { Error = 1, Warning = 2, Information = 3 }
public sealed record PublishDiagnosticsParams(string Uri, List<Diagnostic> Diagnostics);

public sealed record MarkupContent(string Value, string Kind = "markdown");
public sealed record Hover(MarkupContent Contents, Range Range);
public sealed record PrepareRename(Range Range, string Placeholder);
public sealed record DocumentHighlight(Range Range);
/// <param name="Symbol">With its type, as "Todo.Text".</param>
public sealed record AllReferences(string Symbol, List<Reference> References);
/// <param name="Type">The type that it's in, and <paramref name="Member"/> the member, or the component. Null outside of them.</param>
/// <param name="Line">The line of code.</param>
public sealed record Reference(Location Location, string Project, string? Type, string? Member, List<CodePart> Line);
/// <param name="Classification">One of Roslyn's names, or "text".</param>
/// <param name="IsReference">For the name itself, not the code around it.</param>
public sealed record CodePart(string Text, string Classification, bool IsReference);
public sealed record LinkedEditingRanges(Range[] Ranges);
public sealed record SemanticTokens(List<int> Data);

/// <param name="Diagnostics">As JSON, because those from other extensions can have other kinds of codes.</param>
public sealed record CodeActionContext(JsonElement[] Diagnostics, string[]? Only);
public sealed record CodeActionParams(DocumentId TextDocument, Range Range, CodeActionContext Context);
public sealed record CodeAction(string Title, string Kind, List<JsonElement> Diagnostics, WorkspaceEdit Edit)
{
    public const string QuickFix = "quickfix";
    public bool IsPreferred { get; init; }
}

/// <param name="Detail">Shown next to the name.</param>
public sealed record DocumentSymbol(string Name, SymbolKind Kind, Range Range, Range SelectionRange, string? Detail, List<DocumentSymbol> Children);
public sealed record WorkspaceSymbolParams(string Query);
public sealed record SymbolInformation(string Name, SymbolKind Kind, Location Location, string? ContainerName);
public enum SymbolKind
{
    Namespace = 3, Class = 5, Method = 6, Property = 7, Field = 8, Constructor = 9, Enum = 10, Interface = 11, Function = 12,
    Constant = 14, EnumMember = 22, Struct = 23, Event = 24,
}

/// <summary>The first line stays visible, and the last doesn't.</summary>
public sealed record FoldingRange(int StartLine, int EndLine, string? Kind)
{
    public const string Comment = "comment";
    public const string Imports = "imports";
    public const string Region = "region";
}

/// <param name="ActiveParameter">That of the active signature, for editors that don't look for one in each.</param>
public sealed record SignatureHelp(List<SignatureInformation> Signatures, int ActiveSignature, int ActiveParameter);
public sealed record SignatureInformation(string Label, MarkupContent? Documentation, List<ParameterInformation> Parameters, int ActiveParameter);
/// <param name="Label">A part of the signature's label, which the editor highlights.</param>
public sealed record ParameterInformation(string Label, MarkupContent? Documentation);

public sealed record CompletionList(bool IsIncomplete, List<CompletionItem> Items);
public sealed record CompletionItem(string Label, CompletionItemKind Kind)
{
    public string? Detail { get; init; }
    public string? FilterText { get; init; }
    public string? SortText { get; init; }
    public bool? Preselect { get; init; }
    public InsertTextFormat? InsertTextFormat { get; init; }
    public CompletionLabelDetails? LabelDetails { get; init; }
    public TextEdit? TextEdit { get; init; }
    public List<TextEdit>? AdditionalTextEdits { get; init; }
    public MarkupContent? Documentation { get; init; }
    /// <summary>Comes back in completionItem/resolve.</summary>
    public JsonElement? Data { get; init; }
}
/// <param name="Description">Shown next to the label.</param>
public sealed record CompletionLabelDetails(string Description);
public enum InsertTextFormat { PlainText = 1, Snippet = 2 }
public enum CompletionItemKind
{
    Text = 1, Method = 2, Field = 4, Variable = 6, Class = 7, Interface = 8, Module = 9, Property = 10, Enum = 13,
    Keyword = 14, Snippet = 15, EnumMember = 20, Constant = 21, Struct = 22, Event = 23, TypeParameter = 25,
}
