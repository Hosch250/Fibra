using System.Text.Json.Serialization;

namespace BrowserTestApp;

internal sealed record WidgetProps(string Name, byte[] Data);
internal sealed record WidgetSent(string Text, byte[] Data, string? Missing);

[JsonSerializable(typeof(WidgetProps))]
[JsonSerializable(typeof(WidgetSent))]
internal sealed partial class WidgetJson : JsonSerializerContext;
