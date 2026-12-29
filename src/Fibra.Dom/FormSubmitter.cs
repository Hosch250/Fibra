using Fibra.Browser;

namespace Fibra;

/// <summary>Runs the function in a form's action, or in the formAction of the button that submitted it.</summary>
internal sealed class FormSubmitter(Root root)
{
    /// <summary>After the handlers of the submit event, which can prevent it.</summary>
    /// <param name="button">The one that submitted the form, if it's in the tree.</param>
    public void Submit(Fiber form, Fiber? button, IJsObject native)
    {
        if (native.Get("defaultPrevented") is true || ActionOf(form, button) is not { } action) return;
        native.Call("preventDefault");
        Run(form, action, FormData.Of(root.GetNode(form.NodeId), native.Get("submitter") as IJsObject));
    }

    /// <summary>Null when the browser has to submit the form itself, to a URL.</summary>
    private static SubmitAction? ActionOf(Fiber form, Fiber? button)
    {
        if (button?.CommittedProps is { } props && (props.SubmitAction is not null || props.Attributes.GetValueOrDefault("formaction") is not null))
            return props.SubmitAction;
        return form.CommittedProps?.SubmitAction;
    }

    private async void Run(Fiber form, SubmitAction action, FormData data)
    {
        try
        {
            if (action.IsAsync)
            {
                await RunAsync(form, action, data);
                return;
            }
            _ = action.Invoke(data);
            root.ResetForm(form);
        }
        catch (Exception error) { root.CaptureError(form, error); }
    }

    /// <summary>As a transition, so that UseOptimistic works in it, and so that its state arrives together with the reset.</summary>
    private Task RunAsync(Fiber form, SubmitAction action, FormData data)
    {
        var state = form.Form ??= new();
        var hasBegun = false;
        var task = TransitionScope.RunAsync(async () =>
        {
            try
            {
                await action.Invoke(data)!;
                root.ResetForm(form);
            }
            finally { if (hasBegun) state.End(); }
        }, source: form);
        if (task.IsCompleted) return task;
        hasBegun = true;
        state.Begin(data);
        return task;
    }
}
