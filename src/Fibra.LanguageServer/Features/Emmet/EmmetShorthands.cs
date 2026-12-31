namespace Fibra.LanguageServer.Features.Emmet;

/// <summary>Emmet's names for an element with the attributes that it's often used with, such as "input:email".</summary>
internal static class EmmetShorthands
{
    public sealed record Shorthand(string Tag, params EmmetAttribute[] Attributes);

    private static readonly EmmetAttribute Name = new("name", null), Id = new("id", null), Href = new("href", null);

    private static readonly Dictionary<string, Shorthand> All = new()
    {
        ["btn"] = new("button"),
        ["button:submit"] = Typed("button", "submit"),
        ["button:reset"] = Typed("button", "reset"),
        ["button:button"] = Typed("button", "button"),
        ["button:disabled"] = new("button", new EmmetAttribute("disabled", null)),
        ["a:link"] = new("a", Filled("href", "https://")),
        ["a:mail"] = new("a", Filled("href", "mailto:")),
        ["a:tel"] = new("a", Filled("href", "tel:+")),
        ["a:blank"] = new("a", Filled("href", "https://"), new("target", "_blank"), new("rel", "noopener noreferrer")),
        ["form:get"] = new("form", new EmmetAttribute("method", "get")),
        ["form:post"] = new("form", new EmmetAttribute("method", "post")),
        ["link:css"] = new("link", new("rel", "stylesheet"), Href),
        ["link:print"] = new("link", new("rel", "stylesheet"), Href, new("media", "print")),
        ["link:favicon"] = new("link", new("rel", "icon"), Href),
        ["link:touch"] = new("link", new("rel", "apple-touch-icon"), Href),
        ["link:manifest"] = new("link", new("rel", "manifest"), Href),
        ["link:rss"] = new("link", new("rel", "alternate"), new("type", "application/rss+xml"), new("title", "RSS"), Href),
        ["link:atom"] = new("link", new("rel", "alternate"), new("type", "application/atom+xml"), new("title", "Atom"), Href),
        ["inp"] = new("input", new("type", null), Name, Id),
        ["input:hidden"] = Typed("input", "hidden", Name),
        ["input:submit"] = Typed("input", "submit", new EmmetAttribute("value", null)),
        ["input:reset"] = Typed("input", "reset", new EmmetAttribute("value", null)),
        ["input:button"] = Typed("input", "button", new EmmetAttribute("value", null)),
        ["input:image"] = Typed("input", "image", new("src", null), new("alt", null)),
    };

    private static readonly Dictionary<string, string> Short = new()
    {
        ["btn:s"] = "button:submit", ["button:s"] = "button:submit",
        ["btn:r"] = "button:reset", ["button:r"] = "button:reset",
        ["btn:b"] = "button:button", ["button:b"] = "button:button",
        ["btn:d"] = "button:disabled", ["button:d"] = "button:disabled",
        ["link:mf"] = "link:manifest",
        ["input:h"] = "input:hidden", ["input:t"] = "input:text", ["input:p"] = "input:password", ["input:c"] = "input:checkbox", ["input:r"] = "input:radio",
        ["input:f"] = "input:file", ["input:s"] = "input:submit", ["input:i"] = "input:image", ["input:b"] = "input:button", ["input:btn"] = "input:button",
    };

    static EmmetShorthands()
    {
        foreach (var type in (string[])["text", "search", "email", "url", "password", "date", "datetime-local", "month", "week", "time", "tel", "number", "color", "checkbox", "radio", "range", "file"])
            All[$"input:{type}"] = Typed("input", type, Name, Id);
    }

    public static Shorthand? Find(string name) => All.GetValueOrDefault(Short.GetValueOrDefault(name, name));

    /// <summary>Those with a colon that a name can still become.</summary>
    public static IEnumerable<string> StartingWith(string name) => All.Keys.Where(key => key.Contains(':') && key.StartsWith(name, StringComparison.Ordinal)).Order();

    /// <summary>Whether a colon is part of the abbreviation, and not of a text or of C#.</summary>
    public static bool CanStartWith(string name) => Short.ContainsKey(name) || StartingWith(name).Any();

    private static Shorthand Typed(string tag, string type, params EmmetAttribute[] others) => new(tag, [new("type", type), .. others]);

    /// <summary>With a stop after what's there already.</summary>
    private static EmmetAttribute Filled(string name, string start) => new(name, start + EmmetWriter.Stop);
}
