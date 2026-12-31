namespace Fibra;

/// <summary>Writes the difference between an element's old and new props.</summary>
internal sealed class PropsWriter(DomBuffer buffer, Action<string> listen, Action<string> warn)
{
    private static readonly IReadOnlyDictionary<string, string> NoStyle = new Dictionary<string, string>();
    private static readonly Dictionary<string, string?> NoAttributes = [];
    private static readonly HashSet<string> UrlAttributes = [with(StringComparer.OrdinalIgnoreCase), "href", "src", "action", "formaction", "xlink:href", "data"];

    public void Write(int node, Html.ElementProps? old, Html.ElementProps? props)
    {
        if (ReferenceEquals(old, props)) return;
        WriteAttributes(node, old, props);
        WriteStyle(node, old?.StyleValue?.Values ?? NoStyle, props?.StyleValue?.Values ?? NoStyle);
        if (props?.InnerHtmlValue != old?.InnerHtmlValue) buffer.SetHtml(node, props?.InnerHtmlValue ?? "");
        if (props is null) return;
        foreach (var (type, _) in props.Handlers.Keys) listen(type);
        if (props.SubmitAction is not null) listen("submit");
    }

    private void WriteAttributes(int node, Html.ElementProps? old, Html.ElementProps? props)
    {
        var before = old?.Attributes ?? NoAttributes;
        var after = props?.Attributes ?? NoAttributes;
        // Many elements have none, and going through an empty dictionary takes time too.
        if (before.Count == 0 && after.Count == 0) return;
        foreach (var (name, value) in after)
        {
            if (value is null || value == before.GetValueOrDefault(name)) continue;
            if (ScriptIn(name, value) is not { } script)
            {
                buffer.SetAttribute(node, name, value);
                continue;
            }
            warn($"{script} was blocked in the attribute \"{name}\". Use an event handler instead.");
            buffer.RemoveAttribute(node, name);
        }
        foreach (var (name, value) in before)
            if (value is not null && after.GetValueOrDefault(name) is null) buffer.RemoveAttribute(node, name);
    }

    private void WriteStyle(int node, IReadOnlyDictionary<string, string> old, IReadOnlyDictionary<string, string> style)
    {
        if (ReferenceEquals(old, style)) return;
        // Removals first. Writing a shorthand such as "margin" also changes "margin-left", which then has to be written again.
        List<string> written = [];
        foreach (var name in old.Keys)
            if (!style.ContainsKey(name)) SetStyle(name, "");
        foreach (var (name, value) in style)
            if (old.GetValueOrDefault(name) != value || written.Exists(other => Shorthands.AreRelated(other, name))) SetStyle(name, value);

        void SetStyle(string name, string value)
        {
            buffer.SetStyle(node, name, value);
            written.Add(name);
        }
    }

    /// <summary>
    /// Writes a form control's value. After its attributes and children, because a type can reset the value, and a
    /// select needs its options.
    /// </summary>
    /// <param name="old">Null for a new element.</param>
    public void WriteControl(int node, ControlState control, ControlState? old)
    {
        // Most elements aren't form controls.
        if (control == ControlState.None && (old is null || old == ControlState.None)) return;
        WriteDefaults(node, control, old);
        if (control.IsControlled) listen("change");
        RestoreControl(node, control);
    }

    /// <summary>The defaults are what resetting the form goes back to. After mounting, they don't change what is shown.</summary>
    private void WriteDefaults(int node, ControlState control, ControlState? old)
    {
        var isNew = old is null;
        var text = control.DefaultValue ?? (isNew ? control.Value : null);
        if (text is not null && text != old?.DefaultValue) buffer.SetDefaultValue(node, text, isNew);
        var isChecked = control.DefaultChecked ?? (isNew ? control.Checked : null);
        if (isChecked is not null && isChecked != old?.DefaultChecked) buffer.SetDefaultChecked(node, isChecked.Value, isNew);
        if (control.DefaultSelected is { } selected && old?.DefaultSelected?.SequenceEqual(selected) != true) buffer.SetDefaultSelected(node, selected, isNew);
    }

    /// <summary>Makes a controlled control show its value again. The page skips it when it already does.</summary>
    public void RestoreControl(int node, ControlState control)
    {
        if (control.Value is { } value) buffer.SetValue(node, value);
        if (control.Checked is { } isChecked) buffer.SetChecked(node, isChecked);
        if (control.Selected is { } selected) buffer.SetSelected(node, selected);
    }

    /// <summary>
    /// What would run as JavaScript, or null. An app can set attributes by any name, as in ["onclick"], and browsers ignore
    /// the case of names in HTML.
    /// </summary>
    private static string? ScriptIn(string attribute, string value) =>
        attribute.StartsWith("on", StringComparison.OrdinalIgnoreCase) ? "JavaScript"
        : IsScriptUrl(attribute, value) ? "A javascript: URL"
        : null;

    /// <summary>Reads the URL as browsers do: they skip leading control characters, and tabs and line breaks anywhere.</summary>
    private static bool IsScriptUrl(string attribute, string value)
    {
        if (!UrlAttributes.Contains(attribute)) return false;
        var url = new string([.. value.SkipWhile(c => c <= ' ').Where(c => c is not ('\t' or '\r' or '\n')).Take("javascript:".Length)]);
        return url.Equals("javascript:", StringComparison.OrdinalIgnoreCase);
    }
}
