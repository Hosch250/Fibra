using System.Text.Json.Serialization;

namespace Examples.Components;

public sealed record MapProps(string Place);
public sealed record MapClick(double X, double Y);

[JsonSerializable(typeof(MapProps))]
[JsonSerializable(typeof(MapClick))]
internal sealed partial class MapJson : JsonSerializerContext;
