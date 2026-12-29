using System.Text.Json.Serialization;

namespace EditorSample;

/// <summary>What Scripts/editor.js gets, and what it sends. In JavaScript, the names start in lower case.</summary>
internal sealed record EditorProps(string Html, string Label, bool IsReadOnly);

internal sealed record EditorStatus(int Words = 0, bool IsBold = false, bool IsItalic = false, bool CanUndo = false, bool CanRedo = false);

/// <summary>Publishing trims away what JSON would need to find out about the types by itself.</summary>
[JsonSerializable(typeof(EditorProps))]
[JsonSerializable(typeof(EditorStatus))]
internal sealed partial class EditorJson : JsonSerializerContext;
