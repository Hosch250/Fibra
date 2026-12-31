using System.Buffers.Binary;
using System.Text;

namespace Fibra.Testing.Pages;

/// <summary>Applies the operations of a commit. Like wwwroot/commit.js in Fibra.Dom; the format is in DomBuffer.cs.</summary>
internal sealed class CommitReader(byte[] bytes, Dictionary<int, PageNode> nodes, Action<int, PageNode> add, HashSet<string> eventTypes, List<PageNode> focused)
{
    private readonly List<string> _names = [];
    private int _position;

    public void Apply()
    {
        while (_position < bytes.Length)
        {
            var operation = (DomOperation)bytes[_position++];
            Apply(operation, Int());
        }
    }

    private void Apply(DomOperation operation, int id)
    {
        switch (operation)
        {
            case DomOperation.CreateElement: add(id, new(Name())); break;
            case DomOperation.CreateSvgElement: add(id, new(Name()) { IsSvg = true }); break;
            case DomOperation.CreateText: add(id, new("") { Text = String() }); break;
            case DomOperation.SetText: nodes[id].Text = String(); break;
            case DomOperation.SetAttribute: nodes[id].Attributes[Name()] = String(); break;
            case DomOperation.RemoveAttribute: nodes[id].Attributes.Remove(Name()); break;
            case DomOperation.SetStyle: nodes[id].SetStyle(Name(), String()); break;
            case DomOperation.SetHtml: nodes[id].SetHtml(String()); break;
            case DomOperation.SetValue: nodes[id].ShowValue(String()); break;
            case DomOperation.SetDefaultValue: nodes[id].SetDefaultValue(String(), shows: Int() == 1); break;
            case DomOperation.SetChecked: nodes[id].IsChecked = Int() == 1; break;
            case DomOperation.SetDefaultChecked: nodes[id].SetDefaultChecked(Int() == 1, shows: Int() == 1); break;
            case DomOperation.SetSelected: nodes[id].SelectValues(Strings()); break;
            case DomOperation.Insert: nodes[id].Insert(nodes[Int()], Int() is not DomBuffer.AtEnd and var before ? nodes[before] : null); break;
            case DomOperation.Remove: nodes[id].Remove(); break;
            case DomOperation.Forget: nodes.Remove(id); break;
            case DomOperation.Hide: nodes[id].IsHeldBack = true; break;
            case DomOperation.Show: nodes[id].IsHeldBack = false; break;
            case DomOperation.Listen: eventTypes.Add(String()); break;
            case DomOperation.Focus: focused.Add(nodes[id]); break;
            case DomOperation.SetDefaultSelected: nodes[id].SetDefaultSelected(Strings(), shows: Int() == 1); break;
            case DomOperation.ResetForm: nodes[id].ResetFields(); break;
            default: throw new InvalidDataException($"Unknown operation {operation}.");
        }
    }

    private int Int()
    {
        _position += 4;
        return BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(_position - 4));
    }

    private string Name()
    {
        var number = Int();
        if (number == _names.Count) _names.Add(String());
        return _names[number];
    }

    private string String()
    {
        var length = Int();
        _position += length;
        return Encoding.UTF8.GetString(bytes, _position - length, length);
    }

    private string[] Strings() => [.. Enumerable.Range(0, Int()).Select(_ => String())];
}
