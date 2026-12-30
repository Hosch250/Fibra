namespace Fibra.Compiler.Css;

public enum CssNameKind { Class, Keyframes }

/// <summary>A name that is unique to its .module.css file, at one of the places that have it.</summary>
/// <param name="Name">With its escapes resolved, and without the dot of a class or the quotes of a string.</param>
public sealed record CssName(CssNameKind Kind, string Name, int Start, int Length);
