using System.ComponentModel;
using System.Text.Json.Serialization;
using Fibra.Browser;

namespace Fibra;

/// <summary>
/// An element whose content belongs to a JavaScript module, such as an editor or a map (spec 5.14). The module exports
/// mount(element, props, host), which returns { update(props), unmount(), commands }. Each of these is optional.
/// </summary>
[Component]
public sealed class JsComponent : IComponent<JsComponent.Props>
{
    /// <summary>The props of a JsComponent. "Create" describes them.</summary>
    public sealed record Props : PropsBase
    {
        /// <summary>The module's address, relative to the page's base address.</summary>
        public required string module { get; init; }
        /// <summary>What the module gets.</summary>
        public object? props { get; init; }
        /// <summary>What the module can send.</summary>
        public IReadOnlyList<JsEvent>? events { get; init; }
        /// <summary>Knows the types of the props, the events and the commands.</summary>
        public JsonSerializerContext? json { get; init; }
        /// <summary>Gets what runs the module's commands.</summary>
        public IRefTarget<JsCommands>? @ref { get; init; }
        /// <summary>Attributes of the element that the module fills.</summary>
        public Html.DivProps? rest { get; init; }

        /// <summary>What an attribute before a spread lowers to (spec 3.3). The compiler generates these two for .csxm files.</summary>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public Props __Under(string module = default!, object? props = null, IReadOnlyList<JsEvent>? events = null, JsonSerializerContext? json = null,
            IRefTarget<JsCommands>? @ref = null, Html.DivProps? rest = null)
        {
            _ = module; // The spread always has it.
            return this with
            {
                props = this.props ?? props, events = this.events ?? events, json = this.json ?? json, @ref = this.@ref ?? @ref,
                rest = rest is null ? this.rest : new() { [0] = rest, [1] = this.rest },
            };
        }

        /// <summary>What a spread after another one lowers to.</summary>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public Props __Over(Props __other) => __Under(__other.module, __other.props, __other.events, __other.json, __other.@ref, __other.rest);
    }

    /// <summary>The component as a value (spec 2.4).</summary>
    public static Component<Props> Component { get; } = new(typeof(JsComponent), ComponentFactory<JsComponent, Props>.Create);

    /// <summary>What &lt;JsComponent&gt; lowers to.</summary>
    /// <param name="module">The module's address, relative to the page's base address: "./editor.js" is wwwroot/editor.js.</param>
    /// <param name="props">What the module gets. When it's not equal to the last one, the module's "update" gets it.</param>
    /// <param name="events">What the module can send: [JsEvent.On("change", (EditorChange change) => …)].</param>
    /// <param name="json">Knows the types of the props, the events and the commands. Text, numbers and byte arrays don't need it.</param>
    /// <param name="ref">Gets what runs the module's commands.</param>
    /// <param name="rest">Attributes of the &lt;div&gt; that the module fills.</param>
    public static Element Create(string module, object? props = null, IReadOnlyList<JsEvent>? events = null, JsonSerializerContext? json = null,
        IRefTarget<JsCommands>? @ref = null, [Rest] Html.DivProps? rest = null, object? key = null) =>
        CreateFrom(new() { module = module, props = props, events = events, json = json, @ref = @ref, rest = rest }, key);

    /// <summary>Creates an element from props.</summary>
    public static Element CreateFrom(Props props, object? key = null) => new ComponentElement<JsComponent, Props>(props, key);

    /// <summary>Shows the element, and lets the module fill it.</summary>
    public static Node? Render(Props props)
    {
        var (module, target) = (props.module, props.@ref);
        var format = JsonFormat.For(props.json);
        foreach (var handled in props.events ?? []) handled.Check(format);
        var message = State.UseMemo(() => format.Write(props.props), [props.props, format]);

        var box = State.UseRef<HtmlDivElement>();
        var mount = State.UseRef<JsMount>();
        var latest = State.UseRef<Props>();
        var owner = Dispatcher.Required.UseCell(component => new Owner(component)).Component;

        void Receive(string name, JsMessage data)
        {
            var current = latest.Current!;
            foreach (var handled in current.events ?? [])
                if (handled.Name == name) handled.Run(JsonFormat.For(current.json), data, owner.ReportUnhandled);
        }

        // Layout effects, because their cleanups run while the element is still on the page.
        State.UseLayoutEffect(() => { latest.Current = props; }, Deps.None);
        State.UseLayoutEffect(() =>
        {
            var current = mount.Current = new(Js.Runtime, owner, Receive);
            current.Show(message);
            current.Start(module, box.Current!.Handle);
            return current.Unmount;
        }, [module]);
        State.UseLayoutEffect(() => mount.Current!.Show(message), [message]);
        State.UseLayoutEffect(() => target?.Attach(new(mount.Current!, format)), [target, module, format]);

        // Another module gets a new element, because the first one can have left something in it.
        return Html.div(new() { [0] = props.rest, key = module, @ref = box });
    }

    private sealed record Owner(IComponentInstance Component);
}
