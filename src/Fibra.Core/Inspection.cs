namespace Fibra;

/// <summary>What a hook keeps between renders, as DevTools shows it (spec 7.1).</summary>
internal interface IInspectable
{
    /// <summary>The hook's name.</summary>
    string Hook { get; }

    /// <summary>What the current render got from it.</summary>
    object? Shown { get; }

    /// <summary>Whether a change of it renders the component.</summary>
    bool IsState => true;
}

/// <summary>State that DevTools can set, as the component's own setter does.</summary>
internal interface ISettable
{
    Type Type { get; }
    void Set(object? value);
}

/// <summary>What <see cref="IInspectable.Shown"/> is for data that isn't there yet.</summary>
internal sealed class NotLoaded
{
    public static NotLoaded Instance { get; } = new();
}

/// <summary>
/// Kept by the UseTask of a query, which is made of several hooks. DevTools then only shows the last of them, and not the
/// one before this and the one after it.
/// </summary>
internal interface IQueryHook;
