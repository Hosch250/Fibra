using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Fibra.Browser;

/// <summary>Converts values to messages and back, with the types of an app's JsonSerializerContext.</summary>
internal sealed class JsonFormat
{
    /// <summary>For apps that only pass simple values.</summary>
    private static readonly JsonFormat Simple = new(null);
    private static readonly ConditionalWeakTable<JsonSerializerContext, JsonFormat> Formats = [];

    private readonly JsonSerializerOptions _options;

    private JsonFormat(JsonSerializerContext? context)
    {
        _options = context is null ? new() : new(context.Options);
        // As JavaScript names things. [JsonPropertyName] and the context's own policy win.
        _options.PropertyNamingPolicy ??= JsonNamingPolicy.CamelCase;
        // The result is never part of a page's HTML, so only what JSON itself needs is escaped.
        _options.Encoder ??= JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
        _options.Converters.Add(new BytesConverter());
        _options.Converters.Add(new ElementConverter());
        _options.Converters.Add(new ObjectConverter());
        _options.TypeInfoResolver = JsonTypeInfoResolver.Combine(context, SimpleJson.Default);
        _options.MakeReadOnly();
    }

    public static JsonFormat For(JsonSerializerContext? context) => context is null ? Simple : Formats.GetValue(context, c => new(c));

    /// <summary>Fails when the context doesn't know the type, so that a mistake shows at once and not at the first event.</summary>
    public void Check(Type type) => TypeInfo(type);

    public JsMessage Write(object? value)
    {
        List<byte[]> bytes = [];
        return new(BytesConverter.With(bytes, () => ToJson(value)), bytes) { Format = this };
    }

    /// <summary>The arguments of a command. Each is written as the type that it has.</summary>
    public JsMessage WriteAll(IEnumerable<object?> values)
    {
        List<byte[]> bytes = [];
        return new(BytesConverter.With(bytes, () => $"[{string.Join(',', values.Select(ToJson))}]"), bytes) { Format = this };
    }

    public T Read<T>(JsMessage message) => ReadJson<T>(message.Json, message);

    /// <summary>One of the arguments of a command.</summary>
    public T ReadAt<T>(JsMessage message, int index)
    {
        using var all = JsonDocument.Parse(message.Json);
        if (index >= all.RootElement.GetArrayLength()) throw new ArgumentOutOfRangeException(nameof(index), $"The command only got {all.RootElement.GetArrayLength()} arguments.");
        return ReadJson<T>(all.RootElement[index].GetRawText(), message);
    }

    private T ReadJson<T>(string json, JsMessage message) => BytesConverter.With([.. message.Bytes],
        () => WithTypes(typeof(T), () => JsonSerializer.Deserialize(json, (JsonTypeInfo<T>)TypeInfo(typeof(T)))!));

    private string ToJson(object? value) =>
        value is null ? "null" : WithTypes(value.GetType(), () => JsonSerializer.Serialize(value, TypeInfo(value.GetType())));

    private JsonTypeInfo TypeInfo(Type type) => WithTypes(type, () => _options.GetTypeInfo(type));

    /// <summary>A type inside of another one can be unknown too, such as a value in a dictionary.</summary>
    private static T WithTypes<T>(Type type, Func<T> run)
    {
        try { return run(); }
        catch (NotSupportedException error)
        {
            throw new InvalidOperationException(
                $"A JsComponent can't convert {type.Name} to or from JSON. In a .cs file, add [JsonSerializable(typeof({type.Name}))] to a class that derives from JsonSerializerContext, such as AppJson, and pass json={{AppJson.Default}}.", error);
        }
    }
}

/// <summary>The types that need no context of the app's own.</summary>
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(decimal))]
[JsonSerializable(typeof(byte[]))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(double[]))]
[JsonSerializable(typeof(object[]))]
[JsonSerializable(typeof(Dictionary<string, object>))]
[JsonSerializable(typeof(JsonElement))]
internal sealed partial class SimpleJson : JsonSerializerContext;
