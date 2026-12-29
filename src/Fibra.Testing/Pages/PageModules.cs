using Fibra.Browser;

namespace Fibra.Testing.Pages;

/// <summary>The stand-ins for JavaScript modules on a page.</summary>
internal sealed class PageModules
{
    private readonly Dictionary<string, PageModule> _modules = [];

    /// <summary>The same one again for the same address.</summary>
    public PageModule Add(string address)
    {
        if (!_modules.TryGetValue(address, out var module)) _modules.Add(address, module = new(address));
        return module;
    }

    public PageModule Find(string address) => _modules.GetValueOrDefault(address)
        ?? throw new NotSupportedException($"A test can't load \"{address}\". Add a stand-in before rendering: var module = screen.StubModule(\"{address}\").");
}

/// <summary>Remembers what was mounted, instead of running JavaScript.</summary>
internal sealed class PageModule(string address) : PageObject(address)
{
    public List<PageComponent> Components { get; } = [];
    public Dictionary<string, Func<TestArguments, object?>> Commands { get; } = [];

    public PageComponent Mount(PageNode element, JsMessage props, Action<string, JsMessage> onEvent)
    {
        var component = new PageComponent(this, element, props, onEvent);
        Components.Add(component);
        return component;
    }
}

internal sealed class PageComponent(PageModule module, PageNode element, JsMessage props, Action<string, JsMessage> onEvent) : IJsComponent
{
    public PageNode Element => element;
    public JsMessage Props { get; private set; } = props;
    public JsonFormat Format => Props.Format!;

    public void Send(string name, object? data) => onEvent(name, Format.Write(data));

    public void Update(JsMessage props) => Props = props;
    public void Unmount() => module.Components.Remove(this);

    public Task<JsMessage> CallAsync(string command, JsMessage arguments)
    {
        if (!module.Commands.TryGetValue(command, out var run))
            throw new NotSupportedException($"The stand-in for \"{module.Name}\" has no command \"{command}\". Add it: module.OnCommand(\"{command}\", arguments => …).");
        return Task.FromResult(arguments.Format!.Write(run(new(arguments))));
    }
}
