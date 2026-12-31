using System.Buffers.Binary;
using System.Text;

namespace Fibra.Tests;

/// <summary>A JavaScript object with only the properties a test gives it. Records what is read from it and called on it.</summary>
internal class FakeObject : IJsObject
{
    public Dictionary<string, object?> Properties { get; init; } = [];
    public List<string> Calls { get; } = [];

    public List<string> Reads { get; } = [];

    public virtual object? Get(string property)
    {
        Reads.Add(property);
        return Properties.GetValueOrDefault(property);
    }

    public virtual void Set(string property, object? value) => Properties[property] = value;

    public Task<object?> GetAsync(string property) => Task.FromResult(Get(property));

    public object? Call(string method, params object?[] arguments)
    {
        Calls.Add($"{method}({string.Join(", ", Js.TrimArguments(arguments))})");
        if (method == "preventDefault") Properties["defaultPrevented"] = true;
        return null;
    }

    public Task<object?> CallAsync(string method, params object?[] arguments) => Task.FromResult(Call(method, arguments));
}

/// <summary>An element or, without a tag, a text node.</summary>
internal sealed class FakeNode : FakeObject
{
    public string Tag { get; init; } = "";
    public bool IsSvg { get; init; }
    public string Text { get; set; } = "";
    public string? InnerHtml { get; set; }
    public bool IsHidden { get; set; }
    public FakeNode? Parent { get; private set; }
    public List<FakeNode> Children { get; } = [];
    public Dictionary<string, string> Attributes { get; } = [];
    public Dictionary<string, string> Style { get; } = [];
    public IReadOnlyList<string> Selected { get; set; } = [];
    public IReadOnlyList<string> DefaultSelected { get; set; } = [];
    public string Value { get => (string?)Get("value") ?? ""; set => Set("value", value); }
    public bool Checked { get => Get("checked") is true; set => Set("checked", value); }

    public void Insert(FakeNode child, FakeNode? before)
    {
        child.Remove();
        var index = before is null ? Children.Count : Children.IndexOf(before);
        if (index < 0) throw new InvalidOperationException("The node to insert before isn't a child of the parent.");
        Children.Insert(index, child);
        child.Parent = this;
    }

    public void Remove()
    {
        Parent?.Children.Remove(this);
        Parent = null;
    }

    public IEnumerable<FakeNode> Descendants => Children.SelectMany(child => child.Descendants.Prepend(child));

    public string InnerText => Tag == "" ? Text : string.Concat(Children.Select(child => child.InnerText));

    /// <summary>What a person sees, as HTML. Style, values and hidden nodes only show where they matter.</summary>
    public string Html
    {
        get
        {
            if (IsHidden) return "";
            if (Tag == "") return Text;
            var attributes = string.Concat(Attributes.Select(a => $" {a.Key}=\"{a.Value}\""));
            if (Style.Count > 0) attributes += $" style=\"{string.Join("; ", Style.Select(s => $"{s.Key}: {s.Value}"))}\"";
            return $"<{Tag}{attributes}>{InnerHtml ?? string.Concat(Children.Select(child => child.Html))}</{Tag}>";
        }
    }
}

/// <summary>Applies commit buffers to fake nodes, like wwwroot/commit.js. The format is in DomBuffer.cs.</summary>
internal sealed class CommitReader(byte[] bytes, Dictionary<int, FakeNode> nodes, HashSet<(int, string)> listeners, List<string> log)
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
            case DomOperation.CreateElement: nodes[id] = new() { Tag = Name() }; Log("create"); break;
            case DomOperation.CreateSvgElement: nodes[id] = new() { Tag = Name(), IsSvg = true }; Log("create"); break;
            case DomOperation.CreateText: nodes[id] = new() { Text = String() }; Log("create"); break;
            case DomOperation.SetText: nodes[id].Text = String(); Log("text"); break;
            case DomOperation.SetAttribute: nodes[id].Attributes[Name()] = String(); Log("attribute"); break;
            case DomOperation.RemoveAttribute: nodes[id].Attributes.Remove(Name()); Log("attribute"); break;
            case DomOperation.SetStyle: SetStyle(nodes[id].Style, Name(), String()); break;
            case DomOperation.SetHtml: nodes[id].InnerHtml = String(); break;
            case DomOperation.SetValue: nodes[id].Value = String(); break;
            case DomOperation.SetDefaultValue: nodes[id].Set("defaultValue", String()); Int(); break;
            case DomOperation.SetChecked: nodes[id].Checked = Int() == 1; break;
            case DomOperation.SetDefaultChecked: nodes[id].Set("defaultChecked", Int() == 1); Int(); break;
            case DomOperation.SetSelected: nodes[id].Selected = Strings(); break;
            case DomOperation.Insert: Insert(nodes[id], nodes[Int()], Int()); break;
            case DomOperation.Remove: nodes[id].Remove(); Log("remove"); break;
            case DomOperation.Forget: nodes.Remove(id); break;
            case DomOperation.Hide: nodes[id].IsHidden = true; break;
            case DomOperation.Show: nodes[id].IsHidden = false; break;
            case DomOperation.Listen: listeners.Add((id, String())); break;
            case DomOperation.Focus: Log("focus"); break;
            case DomOperation.SetDefaultSelected: SetDefaultSelected(nodes[id], Strings(), shows: Int() == 1); break;
            case DomOperation.ResetForm: Reset(nodes[id]); Log("reset"); break;
            default: throw new InvalidDataException($"Unknown operation {operation}.");
        }
    }

    private void Insert(FakeNode parent, FakeNode child, int before)
    {
        Log(child.Parent is null ? "insert" : "move");
        parent.Insert(child, before == DomBuffer.AtEnd ? null : nodes[before]);
    }

    private static void SetDefaultSelected(FakeNode select, string[] values, bool shows)
    {
        select.DefaultSelected = values;
        if (shows) select.Selected = values;
    }

    private static void Reset(FakeNode form)
    {
        foreach (var field in form.Descendants)
        {
            field.Value = (string?)field.Get("defaultValue") ?? "";
            field.Checked = field.Get("defaultChecked") is true;
            field.Selected = field.DefaultSelected;
        }
    }

    private static void SetStyle(Dictionary<string, string> style, string name, string value)
    {
        // A shorthand such as "margin" replaces "margin-left".
        foreach (var part in style.Keys.Where(key => key.StartsWith(name + "-")).ToList()) style.Remove(part);
        if (value == "") style.Remove(name);
        else style[name] = value;
    }

    private void Log(string operation) => log.Add(operation);

    private string[] Strings() => [.. Enumerable.Range(0, Int()).Select(_ => String())];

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
}
