using System.Text.Json.Serialization;

namespace Fibra.Testing.Tests;

public sealed record MapProps(string Place, int Zoom, byte[]? Tile = null);
public sealed record MapClick(double X, double Y);
public sealed record Unknown(int Id);

[JsonSerializable(typeof(MapProps))]
[JsonSerializable(typeof(MapClick))]
internal sealed partial class MapJson : JsonSerializerContext;
