using Fibra.Browser;
using Fibra.Testing.Pages;

namespace Fibra.Testing;

/// <summary>Stands in for the JavaScript module of a JsComponent. <see cref="TestScreen.StubModule"/> creates it.</summary>
public sealed class TestModule
{
    private readonly TestScreen _screen;
    private readonly PageModule _module;

    internal TestModule(TestScreen screen, PageModule module) => (_screen, _module) = (screen, module);

    /// <summary>The components on the page that use the module.</summary>
    public IReadOnlyList<TestJsComponent> Components
    {
        get
        {
            _screen.Settle();
            return [.. _module.Components.Select(component => new TestJsComponent(_screen, component))];
        }
    }

    /// <summary>The only one of them.</summary>
    public TestJsComponent Component => Components is [var only] ? only
        : throw new QueryException($"Expected one component on the page that uses \"{_module.Name}\", but found {Components.Count}.");

    /// <summary>Says what a command does, and what it returns.</summary>
    public TestModule OnCommand(string name, Func<TestArguments, object?> run)
    {
        _module.Commands[name] = run;
        return this;
    }

    /// <summary>The same for a command without a result.</summary>
    public TestModule OnCommand(string name, Action<TestArguments> run) => OnCommand(name, arguments =>
    {
        run(arguments);
        return null;
    });
}

/// <summary>A JsComponent on the page, as its module sees it.</summary>
public sealed class TestJsComponent
{
    private readonly TestScreen _screen;
    private readonly PageComponent _component;

    internal TestJsComponent(TestScreen screen, PageComponent component) => (_screen, _component) = (screen, component);

    /// <summary>The element that the module would fill.</summary>
    public TestElement Element => new(_screen, _component.Element);

    /// <summary>The latest props. They have been to JSON and back, as in a browser, so they're a copy.</summary>
    public T Props<T>()
    {
        _screen.Settle();
        return _component.Format.Read<T>(_component.Props);
    }

    /// <summary>Sends an event to the component, as the module does with host.send.</summary>
    public void Send(string name, object? data = null) => _screen.Page.Act(() => _component.Send(name, data));
}

/// <summary>What a command was called with.</summary>
public sealed class TestArguments
{
    private readonly JsMessage _message;

    internal TestArguments(JsMessage message) => _message = message;

    /// <summary>An argument by its position, from 0.</summary>
    public T Get<T>(int index) => _message.Format!.ReadAt<T>(_message, index);
}
