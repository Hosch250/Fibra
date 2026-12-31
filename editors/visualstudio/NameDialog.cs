using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.VisualStudio.PlatformUI;
using Microsoft.VisualStudio.Shell;

namespace Fibra.VisualStudio;

/// <summary>Asks for a name, in the colors of Visual Studio.</summary>
internal sealed class NameDialog : DialogWindow
{
    private readonly TextBox _name;

    public NameDialog(string question, string name)
    {
        (Width, SizeToContent, ResizeMode, WindowStartupLocation) = (420, SizeToContent.Height, ResizeMode.NoResize, WindowStartupLocation.CenterOwner);
        SetResourceReference(BackgroundProperty, EnvironmentColors.ToolWindowBackgroundBrushKey);
        SetResourceReference(ForegroundProperty, EnvironmentColors.ToolWindowTextBrushKey);

        _name = new() { Text = name, Margin = new(0, 8, 0, 16) };
        _name.SetResourceReference(StyleProperty, VsResourceKeys.TextBoxStyleKey);
        AutomationProperties.SetName(_name, question);
        var ok = Button("OK");
        ok.IsDefault = true;
        ok.Click += (_, _) => DialogResult = true;
        var cancel = Button("Cancel");
        cancel.IsCancel = true;
        cancel.Margin = new(8, 0, 0, 0);

        Content = new StackPanel
        {
            Margin = new(16),
            Children =
            {
                new TextBlock { Text = question, TextWrapping = TextWrapping.Wrap },
                _name,
                new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cancel } },
            },
        };
        Loaded += (_, _) =>
        {
            _name.Focus();
            _name.SelectAll();
        };
    }

    public string NewName => _name.Text.Trim();

    private static Button Button(string text)
    {
        var button = new Button { Content = text, MinWidth = 80 };
        button.SetResourceReference(StyleProperty, VsResourceKeys.ButtonStyleKey);
        return button;
    }
}
