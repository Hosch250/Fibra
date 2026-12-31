namespace Fibra;

/// <summary>One thing that differs from the render before.</summary>
/// <param name="Before">Null when showing the two values wouldn't help.</param>
internal sealed record RenderChange(string Text, ShownValue? Before = null, ShownValue? After = null);

/// <summary>Why a component rendered.</summary>
/// <param name="IsUnneeded">Whether [Memo] would have skipped it.</param>
internal sealed record RenderCause(IReadOnlyList<RenderChange> Changes, bool IsUnneeded = false)
{
    /// <summary>Only found when someone looks at the component, because this takes longer than most renders.</summary>
    public static RenderCause? Of(Fiber fiber)
    {
        if (fiber.Info is not { Last: { } now } info) return null;
        if (info.Previous is not { } last) return Because("It's new on the page.");
        if (now.IsForAll) return Because("Everything rendered again, after hot reload or for another language.");

        RenderChange[] changes = [.. HookChanges(fiber, last, now), .. ContextChanges(last, now), .. PropChanges(last, now)];
        if (changes.Length > 0) return new(changes);
        if (now.IsOwn) return Because("One of its hooks asked for it, but no value that it shows has changed.");

        var above = info.Source is { } parent ? $"<{ComponentNames.Of(parent.Type!)}> above it rendered" : "The app called Render again";
        return new([new($"{above}. Its own props are equal.")], !now.Element.IsMemo && now.Element.HasSameProps(last.Element));
    }

    private static RenderCause Because(string text) => new([new(text)]);

    private static IEnumerable<RenderChange> HookChanges(Fiber fiber, ComponentRender last, ComponentRender now)
    {
        var hooks = HookList.Of(fiber);
        for (var i = 0; i < Math.Min(hooks.Count, Math.Min(last.Hooks.Count, now.Hooks.Count)); i++)
        {
            if (!hooks[i].IsState || Equals(last.Hooks[i], now.Hooks[i])) continue;
            var name = hooks[i].Variable ?? hooks[i].Hook;
            if (now.Hooks[i] is NotLoaded) yield return new($"{name} has to load again.");
            else if (last.Hooks[i] is NotLoaded) yield return new($"The data of {name} arrived.");
            else yield return Change($"State {name}", last.Hooks[i], now.Hooks[i]);
        }
    }

    private static IEnumerable<RenderChange> ContextChanges(ComponentRender last, ComponentRender now)
    {
        foreach (var (context, value) in now.Contexts)
            if (last.Contexts.TryGetValue(context, out var before) && !Equals(before, value))
                yield return Change($"Context {ComponentNames.Of(context)}", before, value);
    }

    private static IEnumerable<RenderChange> PropChanges(ComponentRender last, ComponentRender now)
    {
        var before = PropList.Of(last.Element).ToDictionary(prop => prop.Name, prop => prop.Value);
        foreach (var (name, value) in PropList.Of(now.Element))
        {
            var old = before.GetValueOrDefault(name);
            if (Equals(old, value)) continue;
            if (value is Delegate && old is Delegate) yield return new($"Prop {name} is a new function.");
            else if (value is Children) yield return new($"Prop {name} has new elements.");
            else yield return Change($"Prop {name}", old, value);
        }
    }

    private static RenderChange Change(string what, object? before, object? after)
    {
        var (old, next) = (ShownValue.Of(before), ShownValue.Of(after));
        return old == next ? new($"{what} is another object that looks the same.", null, next) : new($"{what} changed.", old, next);
    }
}
