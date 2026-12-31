namespace Fibra.Browser;

/// <summary>A form's fields by name, as they were when it was submitted. It stays valid after an await.</summary>
public sealed class FormData(IJsObject handle) : JsObject(handle), IJsWrapper<FormData>
{
    /// <summary>Makes one from the JavaScript object. For Fibra itself and for converters.</summary>
    public static FormData Wrap(IJsObject handle) => new(handle);

    /// <summary>What the browser would send for the form. The submitter is the button that was used, whose value goes along.</summary>
    internal static FormData Of(IJsObject form, IJsObject? submitter) => new(Js.Runtime.CreateFormData(form, submitter));

    /// <summary>A field's text. Null when the form has no such field, as for a checkbox that isn't checked.</summary>
    public string? Get(string name) => Js.NullableString(Handle.Call("get", name));
    /// <summary>For a name that several fields share, or a select with "multiple".</summary>
    public IReadOnlyList<string> GetAll(string name) => [.. Items(name).OfType<string>()];

    /// <summary>The file chosen in a file input, or null.</summary>
    public File? GetFile(string name) => GetFiles(name) is [var file, ..] ? file : null;
    /// <summary>All files in a field, such as an input with "multiple".</summary>
    public IReadOnlyList<File> GetFiles(string name) =>
        [.. Items(name).OfType<IJsObject>().Select(File.Wrap).Where(IsChosen)];

    /// <summary>Whether there is a field with this name. A checkbox that is off has none.</summary>
    public bool Has(string name) => Js.Bool(Handle.Call("has", name));

    private IEnumerable<object?> Items(string name) => Js.Items(Handle.Call("getAll", name));

    /// <summary>For an empty file input, the browser adds a file without a name.</summary>
    private static bool IsChosen(File file) => file.Name != "" || file.Size > 0;
}
