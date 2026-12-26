namespace Fibra;

/// <summary>
/// The operations of a commit (<see cref="DomBuffer"/>), as numbered in the buffer. wwwroot/commit.js has them in the
/// same order; a test compares the two.
/// </summary>
internal enum DomOperation : byte
{
    CreateElement = 1,
    CreateSvgElement,
    CreateText,
    SetText,
    SetAttribute,
    RemoveAttribute,
    SetStyle,
    SetHtml,
    SetValue,
    SetDefaultValue,
    SetChecked,
    SetDefaultChecked,
    SetSelected,
    Insert,
    Remove,
    Forget,
    Hide,
    Show,
    Listen,
    Focus,
    SetDefaultSelected,
    ResetForm,
}
