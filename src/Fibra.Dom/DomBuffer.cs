using System.Buffers.Binary;
using System.Text;

namespace Fibra;

/// <summary>
/// The DOM operations of one commit, in one binary buffer. wwwroot/commit.js decodes it; keep the two in step.
/// Each operation is a <see cref="DomOperation"/> and a node id, followed by its own arguments. Integers are 32-bit
/// little-endian. Strings are a byte count followed by UTF-8. Names of tags, attributes and styles are numbered from 0
/// within the commit: each is its number, followed by the string the first time.
/// </summary>
internal sealed class DomBuffer
{
    /// <summary>The id of the root container. Other nodes start at 1.</summary>
    public const int Container = 0;
    /// <summary>For <see cref="Insert"/>: at the end.</summary>
    public const int AtEnd = 0;

    // An array and not a MemoryStream, because this runs for every node that is created.
    private byte[] _bytes = new byte[1024];
    private int _length;
    /// <summary>The numbers of the names so far. Only for one commit, so that one that fails can't mix up those after it.</summary>
    private readonly Dictionary<string, int> _names = [];

    public bool IsEmpty => _length == 0;

    public void CreateElement(int node, string tag, bool isSvg) => WriteNamed(isSvg ? DomOperation.CreateSvgElement : DomOperation.CreateElement, node, tag);
    public void CreateText(int node, string text) => Write(DomOperation.CreateText, node, text);
    public void SetText(int node, string text) => Write(DomOperation.SetText, node, text);
    public void SetAttribute(int node, string name, string value) => WriteNamed(DomOperation.SetAttribute, node, name, value);
    public void RemoveAttribute(int node, string name) => WriteNamed(DomOperation.RemoveAttribute, node, name);
    /// <summary>An empty value removes the property.</summary>
    public void SetStyle(int node, string name, string value) => WriteNamed(DomOperation.SetStyle, node, name, value);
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
        var bytes = _bytes.AsSpan(0, _length).ToArray();
        _length = 0;
        _names.Clear();
        return bytes;
    }

    private void Write(DomOperation op, int node)
    {
        MakeRoom(5);
        _bytes[_length++] = (byte)op;
        Write(node);
    }

    private void Write(DomOperation op, int node, string text)
    {
        Write(op, node);
        Write(text);
    }

    private void WriteNamed(DomOperation op, int node, string name, string value)
    {
        WriteNamed(op, node, name);
        Write(value);
    }

    private void WriteNamed(DomOperation op, int node, string name)
    {
        Write(op, node);
        if (_names.TryGetValue(name, out var number))
        {
            Write(number);
            return;
        }
        Write(_names.Count);
        Write(name);
        _names.Add(name, _names.Count);
    }

    private void Write(int value)
    {
        MakeRoom(4);
        BinaryPrimitives.WriteInt32LittleEndian(_bytes.AsSpan(_length), value);
        _length += 4;
    }

    private void Write(string value)
    {
        MakeRoom(4 + Encoding.UTF8.GetMaxByteCount(value.Length));
        var count = Encoding.UTF8.GetBytes(value, _bytes.AsSpan(_length + 4));
        Write(count);
        _length += count;
    }

    private void MakeRoom(int count)
    {
        if (_bytes.Length - _length < count) Array.Resize(ref _bytes, Math.Max(_bytes.Length * 2, _length + count));
    }
}
