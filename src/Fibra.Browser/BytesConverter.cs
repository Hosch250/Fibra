using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fibra.Browser;

/// <summary>Keeps byte arrays out of the JSON, where they would become long texts.</summary>
internal sealed class BytesConverter : JsonConverter<byte[]>
{
    private const string Property = "$bytes";

    // The serializer has no place for a message's own data. It never awaits, so the thread is enough.
    [ThreadStatic] private static List<byte[]>? _current;

    /// <summary>Runs the serializer with the bytes that belong to its JSON.</summary>
    public static T With<T>(List<byte[]> bytes, Func<T> run)
    {
        var outer = _current;
        _current = bytes;
        try { return run(); }
        finally { _current = outer; }
    }

    /// <summary>Whether the message that is being read has any.</summary>
    public static bool HasBytes => _current is { Count: > 0 };

    /// <summary>Null when the element doesn't stand for a byte array.</summary>
    public static byte[]? Find(JsonElement element) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(Property, out var index) ? _current![index.GetInt32()] : null;

    public override void Write(Utf8JsonWriter writer, byte[] value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber(Property, _current!.Count);
        writer.WriteEndObject();
        _current.Add([.. value]); // The message can wait, and the caller can use its array for something else.
    }

    public override byte[] Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject || !reader.Read() || !reader.ValueTextEquals(Property) || !reader.Read())
            throw new JsonException("Expected a Uint8Array or an ArrayBuffer.");
        var index = reader.GetInt32();
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndObject) throw new JsonException();
        return _current![index];
    }
}
