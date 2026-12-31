using System.Globalization;

namespace Fibra;

/// <summary>The values that can be typed into the panel: text, numbers, bool and enums, each also nullable.</summary>
internal static class TypedValue
{
    private const string Null = "null";
    /// <summary>The panel gets the whole text again after each render, and nobody types this much.</summary>
    private const int MaxLength = 10_000;

    public static bool IsEditable(Type type, object? value) =>
        value is not string { Length: > MaxLength } && Inner(type) is var inner && (inner.IsEnum || Type.GetTypeCode(inner) is TypeCode.String or (>= TypeCode.Boolean and <= TypeCode.Decimal));

    /// <summary>What <see cref="Parse"/> reads as the same value. Null for a string that is null, because "" is another one.</summary>
    public static string? Write(Type type, object? value) =>
        value is null ? Choices(type) is not null ? Null : type == typeof(string) ? null : ""
        : value is bool isTrue ? isTrue ? "true" : "false"
        : value is Enum ? value.ToString()
        : Convert.ToString(value, CultureInfo.InvariantCulture);

    /// <summary>All values, if there are only a few. Null when it has to be typed.</summary>
    public static IReadOnlyList<string>? Choices(Type type)
    {
        var inner = Inner(type);
        IReadOnlyList<string>? choices = inner == typeof(bool) ? ["true", "false"]
            : inner.IsEnum && !inner.IsDefined(typeof(FlagsAttribute), inherit: false) ? Enum.GetNames(inner)
            : null;
        return choices is null || inner == type ? choices : [Null, .. choices];
    }

    /// <exception cref="FormatException">The text doesn't fit the type. The message is for the panel.</exception>
    public static object? Parse(Type type, string text)
    {
        var inner = Inner(type);
        if (inner != type && (text.Trim() is "" or Null)) return null;
        try
        {
            // Not Convert for these, because it reads "1,5" as 15.
            if (inner.IsEnum) return Enum.Parse(inner, text);
            if (inner == typeof(double)) return double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
            if (inner == typeof(float)) return float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
            if (inner == typeof(decimal)) return decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
            return Convert.ChangeType(text, inner, CultureInfo.InvariantCulture);
        }
        catch (Exception error) when (error is FormatException or OverflowException or ArgumentException)
        {
            throw new FormatException(error is OverflowException ? $"\"{text}\" is out of range for {TypeNames.Of(type)}." : $"\"{text}\" isn't a value of type {TypeNames.Of(type)}.");
        }
    }

    private static Type Inner(Type type) => Nullable.GetUnderlyingType(type) ?? type;
}
