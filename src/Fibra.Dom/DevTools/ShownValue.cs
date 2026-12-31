using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Fibra;

/// <summary>A value of the app as one line of text.</summary>
/// <param name="Kind">"string", "number" or "other", for its color.</param>
internal sealed record ShownValue(string Text, string Kind)
{
    private const int MaxLength = 300, MaxItems = 10, MaxDepth = 3;

    public static ShownValue Of(object? value)
    {
        var text = Write(value, 0);
        if (text.Length > MaxLength) text = text[..MaxLength] + "…";
        return new(text, value switch
        {
            string or char => "string",
            bool or Enum => "number",
            IFormattable and ValueType => "number",
            _ => "other",
        });
    }

    private static string Write(object? value, int depth)
    {
        try
        {
            return value switch
            {
                null => "null",
                NotLoaded => "loading…",
                string text => $"\"{(text.Length > MaxLength ? text[..MaxLength] : text)}\"",
                char c => $"'{c}'",
                bool b => b ? "true" : "false",
                Enum => $"{TypeNames.Of(value.GetType())}.{value}",
                Delegate or Browser.JsObject or Browser.IJsObject => TypeNames.Of(value.GetType()),
                Exception error => $"{error.GetType().Name}: {error.Message}",
                Node node => Write(node.Value, depth),
                Element element => WriteElement(element),
                IFormattable formattable when value.GetType().Namespace?.StartsWith("System", StringComparison.Ordinal) == true =>
                    formattable.ToString(null, CultureInfo.InvariantCulture),
                IDictionary items => WriteItems(Pairs(items, depth + 1), value, depth),
                IEnumerable items when IsCollection(value) => WriteItems(items.Cast<object?>().Select(item => Write(item, depth + 1)), value, depth),
                _ when ReferenceEquals(value, ContextValue.Default) => "its default",
                _ => WriteObject(value, depth),
            };
        }
        // From the app's own code, which mustn't break the panel.
        catch (Exception error) { return $"{TypeNames.Of(value!.GetType())} ({error.GetType().Name})"; }
    }

    private static string WriteElement(Element element) => $"<{element switch
    {
        IntrinsicElement intrinsic => intrinsic.Tag,
        ComponentElement component => ComponentNames.Of(component.ComponentType),
        LazyElement lazy => lazy.Component,
        ContextElement context => ComponentNames.Of(context.Context),
        _ => element.GetType().Name,
    }}>";

    /// <summary>Not every IEnumerable, because going through one can run a query or never end.</summary>
    private static bool IsCollection(object value) => value is ICollection or Children || CountOf(value) is not null;

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Only in development.")]
    private static object? CountOf(object value) => value.GetType().GetInterfaces()
        .FirstOrDefault(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyCollection<>))?.GetProperty("Count")?.GetValue(value);

    /// <summary>With "foreach (DictionaryEntry …)", generic dictionaries would give other objects.</summary>
    private static IEnumerable<string> Pairs(IDictionary items, int depth)
    {
        for (var item = items.GetEnumerator(); item.MoveNext();) yield return $"{Write(item.Key, depth)}: {Write(item.Value, depth)}";
    }

    private static string WriteItems(IEnumerable<string> items, object value, int depth)
    {
        var count = (value as ICollection)?.Count ?? (value is Children children ? children.Count() : CountOf(value));
        var start = value is Children ? "" : $"{TypeNames.Of(value.GetType())} ({count}) ";
        if (depth >= MaxDepth) return start.TrimEnd();
        var shown = items.Take(MaxItems + 1).ToList();
        if (shown.Count > MaxItems) shown[MaxItems] = "…";
        return $"{start}[{string.Join(", ", shown)}]";
    }

    /// <summary>
    /// The app's own ToString, but not that of a record, which never ends when records refer to each other in a circle.
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Only in development.")]
    private static string WriteObject(object value, int depth)
    {
        var type = value.GetType();
        var isAnonymous = type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false);
        var toString = type.GetMethod(nameof(ToString), BindingFlags.Public | BindingFlags.Instance, [])!;
        var name = isAnonymous ? "" : TypeNames.Of(type);
        if (value is ITuple tuple) return $"({string.Join(", ", Enumerable.Range(0, tuple.Length).Select(i => Write(tuple[i], depth + 1)))})";
        if (toString.DeclaringType == typeof(object) || toString.DeclaringType == typeof(ValueType)) return name;
        if (!isAnonymous && !toString.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false)) return value.ToString() ?? name;
        if (depth >= MaxDepth) return $"{name} {{ … }}".TrimStart();
        return $"{name} {{ {string.Join(", ", PropList.Of(value).Select(prop => $"{prop.Name} = {Write(prop.Value, depth + 1)}"))} }}".TrimStart();
    }
}
