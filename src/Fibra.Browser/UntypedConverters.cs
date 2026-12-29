using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fibra.Browser;

/// <summary>Data without a type of its own can't refer to bytes next to the JSON, so it gets them as base64.</summary>
internal sealed class ElementConverter : JsonConverter<JsonElement>
{
    public override void Write(Utf8JsonWriter writer, JsonElement value, JsonSerializerOptions options) => value.WriteTo(writer);

    public override JsonElement Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => ReadElement(ref reader);

    public static JsonElement ReadElement(ref Utf8JsonReader reader)
    {
        var element = JsonElement.ParseValue(ref reader);
        if (!BytesConverter.HasBytes) return element;
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer)) Copy(element, writer);
        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return document.RootElement.Clone();
    }

    private static void Copy(JsonElement element, Utf8JsonWriter writer)
    {
        if (BytesConverter.Find(element) is { } bytes) writer.WriteBase64StringValue(bytes);
        else if (element.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var property in element.EnumerateObject())
            {
                writer.WritePropertyName(property.Name);
                Copy(property.Value, writer);
            }
            writer.WriteEndObject();
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in element.EnumerateArray()) Copy(item, writer);
            writer.WriteEndArray();
        }
        else element.WriteTo(writer);
    }
}

/// <summary>The same for what is declared as object, such as the values of a dictionary.</summary>
internal sealed class ObjectConverter : JsonConverter<object>
{
    public override object Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => ElementConverter.ReadElement(ref reader);

    /// <summary>As the type that it has.</summary>
    public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
    {
        if (value.GetType() != typeof(object))
        {
            JsonSerializer.Serialize(writer, value, options.GetTypeInfo(value.GetType()));
            return;
        }
        writer.WriteStartObject();
        writer.WriteEndObject();
    }
}
