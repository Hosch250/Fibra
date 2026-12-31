using Fibra.Browser;

namespace Fibra;

// The event types follow React's. Each reads its values from the browser's event once, when it is created.

/// <summary>A change to a form control. For text it comes with every keystroke, as in React.</summary>
public sealed class ChangeEvent<TTarget> : Event, IEvent<ChangeEvent<TTarget>> where TTarget : DomElement, IJsWrapper<TTarget>
{
    private readonly TTarget? _target;

    /// <summary>An event without a browser, for tests.</summary>
    public ChangeEvent(TTarget target) => _target = target;
    private ChangeEvent(IJsObject native) : base(native) { }
    static ChangeEvent<TTarget> IEvent<ChangeEvent<TTarget>>.Read(IJsObject native) => new(native);

    /// <summary>The control, such as an HtmlInputElement with its Value and Checked.</summary>
    public new TTarget Target => _target ?? base.Target!.As<TTarget>();
}

/// <summary>An event of the user interface.</summary>
public class UIEvent : Event, IEvent<UIEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public UIEvent() { }
    private protected UIEvent(IJsObject native) : base(native) => Detail = (int)Js.Number(native.Get("detail"));
    static UIEvent IEvent<UIEvent>.Read(IJsObject native) => new(native);

    /// <summary>For clicks, how many in a row.</summary>
    public int Detail { get; init; }
}

/// <summary>An event that knows which modifier keys were down.</summary>
public abstract class ModifiedEvent : UIEvent
{
    private protected ModifiedEvent() { }

    private protected ModifiedEvent(IJsObject native) : base(native)
    {
        AltKey = Js.Bool(native.Get("altKey"));
        CtrlKey = Js.Bool(native.Get("ctrlKey"));
        MetaKey = Js.Bool(native.Get("metaKey"));
        ShiftKey = Js.Bool(native.Get("shiftKey"));
    }

    /// <summary>Whether Alt was down. On a Mac, that's Option.</summary>
    public bool AltKey { get; init; }
    /// <summary>Whether Ctrl was down.</summary>
    public bool CtrlKey { get; init; }
    /// <summary>Whether the Windows key was down. On a Mac, that's Command.</summary>
    public bool MetaKey { get; init; }
    /// <summary>Whether Shift was down.</summary>
    public bool ShiftKey { get; init; }
}

/// <summary>An event with a position. Clicks and movements of the pointer are a PointerEvent.</summary>
public class MouseEvent : ModifiedEvent, IEvent<MouseEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public MouseEvent() { }

    private protected MouseEvent(IJsObject native) : base(native)
    {
        ClientX = Js.Number(native.Get("clientX"));
        ClientY = Js.Number(native.Get("clientY"));
        PageX = Js.Number(native.Get("pageX"));
        PageY = Js.Number(native.Get("pageY"));
        ScreenX = Js.Number(native.Get("screenX"));
        ScreenY = Js.Number(native.Get("screenY"));
        Button = (int)Js.Number(native.Get("button"));
        Buttons = (int)Js.Number(native.Get("buttons"));
        RelatedTarget = Js.NullableWrap<DomElement>(native.Get("relatedTarget"));
    }

    static MouseEvent IEvent<MouseEvent>.Read(IJsObject native) => new(native);

    /// <summary>From the left of the visible part of the page, in pixels.</summary>
    public double ClientX { get; init; }
    /// <summary>From the top of the visible part of the page, in pixels.</summary>
    public double ClientY { get; init; }
    /// <summary>From the left of the whole page, in pixels.</summary>
    public double PageX { get; init; }
    /// <summary>From the top of the whole page, in pixels.</summary>
    public double PageY { get; init; }
    /// <summary>From the left of the screen, in pixels.</summary>
    public double ScreenX { get; init; }
    /// <summary>From the top of the screen, in pixels.</summary>
    public double ScreenY { get; init; }
    /// <summary>0 is the main button, 1 the middle one, 2 the secondary one.</summary>
    public int Button { get; init; }
    /// <summary>The buttons that are down: 1 for the main one, plus 2 for the secondary one, plus 4 for the middle one.</summary>
    public int Buttons { get; init; }
    /// <summary>For enter and leave, the element on the other side. Null when it's outside of the page.</summary>
    public DomElement? RelatedTarget { get; init; }
}

/// <summary>Something is dragged or dropped.</summary>
public sealed class DragEvent : MouseEvent, IEvent<DragEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public DragEvent() { }
    private DragEvent(IJsObject native) : base(native) => DataTransfer = Js.NullableWrap<DataTransfer>(native.Get("dataTransfer"));
    static DragEvent IEvent<DragEvent>.Read(IJsObject native) => new(native);

    /// <summary>What is dragged, such as files.</summary>
    public DataTransfer? DataTransfer { get; init; }
}

/// <summary>A mouse, finger or pen moves or presses. Clicks send it too.</summary>
public sealed class PointerEvent : MouseEvent, IEvent<PointerEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public PointerEvent() { }

    private PointerEvent(IJsObject native) : base(native)
    {
        PointerId = (int)Js.Number(native.Get("pointerId"));
        PointerType = Js.String(native.Get("pointerType"));
        IsPrimary = Js.Bool(native.Get("isPrimary"));
        Pressure = Js.Number(native.Get("pressure"));
    }

    static PointerEvent IEvent<PointerEvent>.Read(IJsObject native) => new(native);

    /// <summary>Tells fingers apart.</summary>
    public int PointerId { get; init; }
    /// <summary>"mouse", "pen" or "touch".</summary>
    public string PointerType { get; init; } = "";
    /// <summary>Whether it's the first finger. True for a mouse.</summary>
    public bool IsPrimary { get; init; }
    /// <summary>How hard it presses, from 0 to 1.</summary>
    public double Pressure { get; init; }
}

/// <summary>The user turns the wheel, or scrolls with a touchpad.</summary>
public sealed class WheelEvent : MouseEvent, IEvent<WheelEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public WheelEvent() { }

    private WheelEvent(IJsObject native) : base(native)
    {
        DeltaX = Js.Number(native.Get("deltaX"));
        DeltaY = Js.Number(native.Get("deltaY"));
        DeltaMode = (int)Js.Number(native.Get("deltaMode"));
    }

    static WheelEvent IEvent<WheelEvent>.Read(IJsObject native) => new(native);

    /// <summary>How far to the right, in the unit of DeltaMode.</summary>
    public double DeltaX { get; init; }
    /// <summary>How far down, in the unit of DeltaMode.</summary>
    public double DeltaY { get; init; }
    /// <summary>The unit of the deltas: 0 for pixels, 1 for lines, 2 for pages.</summary>
    public int DeltaMode { get; init; }
}

/// <summary>A key goes down or up.</summary>
public sealed class KeyboardEvent : ModifiedEvent, IEvent<KeyboardEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public KeyboardEvent() { }

    private KeyboardEvent(IJsObject native) : base(native)
    {
        Key = Js.String(native.Get("key"));
        Code = Js.String(native.Get("code"));
        Repeat = Js.Bool(native.Get("repeat"));
        IsComposing = Js.Bool(native.Get("isComposing"));
    }

    static KeyboardEvent IEvent<KeyboardEvent>.Read(IJsObject native) => new(native);

    /// <summary>The key's meaning, such as "a" or "Enter".</summary>
    public string Key { get; init; } = "";
    /// <summary>The physical key, such as "KeyA".</summary>
    public string Code { get; init; } = "";
    /// <summary>Whether the key is held down, and this isn't the first event of it.</summary>
    public bool Repeat { get; init; }
    /// <summary>Whether an input method is composing a character, so that Enter doesn't mean "done" yet.</summary>
    public bool IsComposing { get; init; }
}

/// <summary>Fingers touch the screen, move or leave it.</summary>
public sealed class TouchEvent : ModifiedEvent, IEvent<TouchEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public TouchEvent() { }

    private TouchEvent(IJsObject native) : base(native)
    {
        Touches = Js.List<Touch>(native.Get("touches"));
        ChangedTouches = Js.List<Touch>(native.Get("changedTouches"));
    }

    static TouchEvent IEvent<TouchEvent>.Read(IJsObject native) => new(native);

    /// <summary>All fingers on the screen.</summary>
    public IReadOnlyList<Touch> Touches { get; init; } = [];
    /// <summary>The fingers that this event is about.</summary>
    public IReadOnlyList<Touch> ChangedTouches { get; init; } = [];
}

/// <summary>One finger of a <see cref="TouchEvent"/>.</summary>
/// <param name="Identifier">Tells fingers apart. It stays the same while the finger is down.</param>
/// <param name="ClientX">From the left of the visible part of the page, in pixels.</param>
/// <param name="ClientY">From the top of the visible part of the page, in pixels.</param>
public sealed record Touch(int Identifier, double ClientX, double ClientY) : IJsWrapper<Touch>
{
    /// <summary>Reads a finger of the browser's event.</summary>
    public static Touch Wrap(IJsObject handle) => new(
        (int)Js.Number(handle.Get("identifier")), Js.Number(handle.Get("clientX")), Js.Number(handle.Get("clientY")));
}

/// <summary>An element gets or loses the focus.</summary>
public sealed class FocusEvent : UIEvent, IEvent<FocusEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public FocusEvent() { }
    private FocusEvent(IJsObject native) : base(native) => RelatedTarget = Js.NullableWrap<DomElement>(native.Get("relatedTarget"));
    static FocusEvent IEvent<FocusEvent>.Read(IJsObject native) => new(native);

    /// <summary>The element that loses the focus in onFocus, or gets it in onBlur.</summary>
    public DomElement? RelatedTarget { get; init; }
}

/// <summary>Text is typed, pasted or deleted.</summary>
public sealed class InputEvent : UIEvent, IEvent<InputEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public InputEvent() { }
    private InputEvent(IJsObject native) : base(native) => Data = Js.NullableString(native.Get("data"));
    static InputEvent IEvent<InputEvent>.Read(IJsObject native) => new(native);

    /// <summary>The inserted text.</summary>
    public string? Data { get; init; }
}

/// <summary>Text comes from an input method, as for Japanese or Chinese.</summary>
public sealed class CompositionEvent : UIEvent, IEvent<CompositionEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public CompositionEvent() { }
    private CompositionEvent(IJsObject native) : base(native) => Data = Js.String(native.Get("data"));
    static CompositionEvent IEvent<CompositionEvent>.Read(IJsObject native) => new(native);

    /// <summary>The text so far.</summary>
    public string Data { get; init; } = "";
}

/// <summary>A form is submitted.</summary>
public sealed class SubmitEvent : Event, IEvent<SubmitEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public SubmitEvent() { }
    private SubmitEvent(IJsObject native) : base(native) => Submitter = Js.NullableWrap<HtmlElement>(native.Get("submitter"));
    static SubmitEvent IEvent<SubmitEvent>.Read(IJsObject native) => new(native);

    /// <summary>The button that submitted the form.</summary>
    public HtmlElement? Submitter { get; init; }
}

/// <summary>The user copies, cuts or pastes.</summary>
public sealed class ClipboardEvent : Event, IEvent<ClipboardEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public ClipboardEvent() { }
    private ClipboardEvent(IJsObject native) : base(native) => ClipboardData = Js.NullableWrap<DataTransfer>(native.Get("clipboardData"));
    static ClipboardEvent IEvent<ClipboardEvent>.Read(IJsObject native) => new(native);

    /// <summary>What is copied or pasted.</summary>
    public DataTransfer? ClipboardData { get; init; }
}

/// <summary>A CSS animation starts, repeats or ends.</summary>
public sealed class AnimationEvent : Event, IEvent<AnimationEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public AnimationEvent() { }
    private AnimationEvent(IJsObject native) : base(native) => AnimationName = Js.String(native.Get("animationName"));
    static AnimationEvent IEvent<AnimationEvent>.Read(IJsObject native) => new(native);

    /// <summary>The name in @keyframes. In a CSS module, that's the changed name.</summary>
    public string AnimationName { get; init; } = "";
}

/// <summary>A CSS transition starts, ends or is canceled.</summary>
public sealed class TransitionEvent : Event, IEvent<TransitionEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public TransitionEvent() { }
    private TransitionEvent(IJsObject native) : base(native) => PropertyName = Js.String(native.Get("propertyName"));
    static TransitionEvent IEvent<TransitionEvent>.Read(IJsObject native) => new(native);

    /// <summary>The CSS property, such as "opacity".</summary>
    public string PropertyName { get; init; } = "";
}

/// <summary>A details element, dialog or popover that opens or closes.</summary>
public sealed class ToggleEvent : Event, IEvent<ToggleEvent>
{
    /// <summary>An event without a browser, for tests.</summary>
    public ToggleEvent() { }

    private ToggleEvent(IJsObject native) : base(native)
    {
        OldState = Js.String(native.Get("oldState"));
        NewState = Js.String(native.Get("newState"));
    }

    static ToggleEvent IEvent<ToggleEvent>.Read(IJsObject native) => new(native);

    /// <summary>"open" or "closed".</summary>
    public string OldState { get; init; } = "";
    /// <summary>"open" or "closed".</summary>
    public string NewState { get; init; } = "";
}
