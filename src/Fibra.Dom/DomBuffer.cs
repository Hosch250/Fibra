using System.Buffers.Binary;
using System.Text;

namespace Fibra;

/// <summary>
/// The DOM operations of one commit, in one binary buffer. wwwroot/commit.js decodes it; keep the two in step.
/// Each operation is a <see cref="DomOperation"/> and a node id, followed by its own arguments. Integers are 32-bit
/// little-endian. Strings are a byte count followed by UTF-8.
/// </summary>
internal sealed class DomBuffer
{
    /// <summary>The id of the root container. Other nodes start at 1.</summary>
    public const int Container = 0;
    /// <summary>For <see cref="Insert"/>: at the end.</summary>
    public const int AtEnd = 0;

    private readonly MemoryStream _stream = new();

    public bool IsEmpty => _stream.Length == 0;

    public void CreateElement(int node, string tag, bool isSvg) => Write(isSvg ? DomOperation.CreateSvgElement : DomOperation.CreateElement, node, tag);
    public void CreateText(int node, string text) => Write(DomOperation.CreateText, node, text);
    public void SetText(int node, string text) => Write(DomOperation.SetText, node, text);
    public void SetAttribute(int node, string name, string value) => Write(DomOperation.SetAttribute, node, name, value);
    public void RemoveAttribute(int node, string name) => Write(DomOperation.RemoveAttribute, node, name);
    /// <summary>An empty value removes the property.</summary>
    public void SetStyle(int node, string name, string value) => Write(DomOperation.SetStyle, node, name, value);
    public void SetHtml(int node, string html) => Write(DomOperation.SetHtml, node, html);

    public void SetValue(int node, string value) => Write(DomOperation.SetValue, node, value);
    /// <param name="shows">Whether the control shows its default. Otherwise it keeps what it has.</param>
    public void SetDefaultValue(int node, string value, bool shows) { Write(DomOperation.SetDefaultValue, node, value); Write(shows ? 1 : 0); }
    public void SetChecked(int node, bool value) { Write(DomOperation.SetChecked, node); Write(value ? 1 : 0); }
    /// <inheritdoc cref="SetDefaultValue"/>
    public void SetDefaultChecked(int node, bool value, bool shows) { Write(DomOperation.SetDefaultChecked, node); Write(value ? 1 : 0); Write(shows ? 1 : 0); }

    /// <summary>Selects exactly these options of a select.</summary>
    public void SetSelected(int node, IReadOnlyList<string> values) => Write(DomOperation.SetSelected, node, values);
    /// <inheritdoc cref="SetDefaultValue"/>
    public void SetDefaultSelected(int node, IReadOnlyList<string> values, bool shows) { Write(DomOperation.SetDefaultSelected, node, values); Write(shows ? 1 : 0); }
    /// <summary>Sets the fields of a form back to their defaults.</summary>
    public void ResetForm(int node) => Write(DomOperation.ResetForm, node);

    private void Write(DomOperation op, int node, IReadOnlyList<string> values)
    {
        Write(op, node);
        Write(values.Count);
        foreach (var value in values) Write(value);
    }

    /// <summary>Also moves a node that's already in the document.</summary>
    public void Insert(int parent, int child, int before) { Write(DomOperation.Insert, parent); Write(child); Write(before); }
    public void Remove(int node) => Write(DomOperation.Remove, node);
    /// <summary>Ends the use of an id. The node itself stays where it is.</summary>
    public void Forget(int node) => Write(DomOperation.Forget, node);
    public void Hide(int node) => Write(DomOperation.Hide, node);
    public void Show(int node) => Write(DomOperation.Show, node);
    public void Listen(int container, string eventType) => Write(DomOperation.Listen, container, eventType);
    public void Focus(int node) => Write(DomOperation.Focus, node);

    /// <summary>Returns what was written and starts over.</summary>
    public byte[] Take()
    {
        var bytes = _stream.ToArray();
        _stream.SetLength(0);
        return bytes;
    }

    private void Write(DomOperation op, int node, params ReadOnlySpan<string> texts)
    {
        _stream.WriteByte((byte)op);
        Write(node);
        foreach (var text in texts) Write(text);
    }

    private void Write(int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        _stream.Write(bytes);
    }

    private void Write(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        Write(bytes.Length);
        _stream.Write(bytes);
    }
}
