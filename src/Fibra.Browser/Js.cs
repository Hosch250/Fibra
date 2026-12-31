namespace Fibra.Browser;

/// <summary>Converts what JavaScript returned to the types the generated bindings declare.</summary>
public static class Js
{
    private static IJsRuntime? _runtime;

    /// <summary>Set by the renderer, once, before any component renders.</summary>
    public static IJsRuntime Runtime
    {
        get => _runtime ?? throw new InvalidOperationException("Browser APIs only work in a browser, once Fibra.Dom has started, or in a test that has created a TestScreen of Fibra.Testing.");
        set => _runtime = value;
    }

    /// <summary>JavaScript's "new", for what the bindings don't cover: Js.New("Intl.NumberFormat", "de").Call("format", 1.5).</summary>
    public static IJsObject New(string type, params object?[] arguments) => Runtime.New(type, arguments);

    /// <summary>A plain object, such as the options of a method: Js.Object(("style", "percent")).</summary>
    public static IJsObject Object(params (string Name, object? Value)[] properties)
    {
        var result = Runtime.New("Object");
        foreach (var (name, value) in properties) result.Set(name, value);
        return result;
    }

    /// <summary>An array, such as for an argument that is a list.</summary>
    public static IJsObject Array(params IEnumerable<object?> items)
    {
        var result = Runtime.New("Array");
        foreach (var item in items) result.Call("push", item);
        return result;
    }

    /// <summary>
    /// JavaScript's "undefined", such as for an argument that is left out before another one. JavaScript often treats that
    /// differently from null.
    /// </summary>
    public static readonly object Undefined = new UndefinedValue();
    internal static object Optional(object? argument) => argument ?? Undefined;

    /// <summary>Drops the omitted arguments at the end. One before another argument stays Undefined.</summary>
    public static object?[] TrimArguments(object?[] arguments)
    {
        var count = arguments.Length;
        while (count > 0 && arguments[count - 1] == Undefined) count--;
        return [.. arguments.Take(count).Select(a => a is JsObject wrapper ? wrapper.Handle : a)];
    }

    /// <summary>The value as text, or "" when it isn't text.</summary>
    public static string String(object? value) => value as string ?? "";
    /// <summary>The value as text, or null when it isn't text.</summary>
    public static string? NullableString(object? value) => value as string;
    /// <summary>The value as a number, or 0 when it isn't one.</summary>
    public static double Number(object? value) => value is double number ? number : 0;
    /// <summary>The value as a number, or null when it isn't one.</summary>
    public static double? NullableNumber(object? value) => value as double?;
    /// <summary>True only for true.</summary>
    public static bool Bool(object? value) => value is true;
    /// <summary>The value as a boolean, or null when it isn't one.</summary>
    public static bool? NullableBool(object? value) => value as bool?;

    /// <summary>The value as a typed object. Throws when it isn't an object.</summary>
    public static T Wrap<T>(object? value) where T : IJsWrapper<T> =>
        value is IJsObject handle ? T.Wrap(handle) : throw new InvalidOperationException($"The browser returned no {typeof(T).Name}.");

    /// <summary>The value as a typed object, or null when it isn't an object.</summary>
    public static T? NullableWrap<T>(object? value) where T : class, IJsWrapper<T> =>
        value is IJsObject handle ? T.Wrap(handle) : null;

    /// <summary>Copies an array or a live collection. Null is an empty list.</summary>
    public static IReadOnlyList<T> List<T>(object? value) where T : IJsWrapper<T> => [.. Items(value).Select(Wrap<T>)];
    /// <summary>Copies an array of texts. Null is an empty list.</summary>
    public static IReadOnlyList<string> Strings(object? value) => [.. Items(value).Select(String)];

    internal static IEnumerable<object?> Items(object? value)
    {
        if (value is not IJsObject list) yield break;
        var length = (int)Number(list.Get("length"));
        for (var i = 0; i < length; i++) yield return list.Get(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    internal static async Task<T> Then<T>(Task<object?> task, Func<object?, T> convert) => convert(await task);

    private sealed class UndefinedValue
    {
        public override string ToString() => "undefined";
    }
}
