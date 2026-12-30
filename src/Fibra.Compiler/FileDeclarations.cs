using System.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace Fibra.Compiler;

/// <summary>What a file declares that matters for the other files of its project.</summary>
public sealed record FileDeclarations(IReadOnlyList<ComponentSignature> Components, IReadOnlyList<DeclaredType> Types)
{
    /// <summary>
    /// For the <see cref="ComponentIndex"/> and the <see cref="NameClashes"/> of the whole project. It runs for every
    /// edit, besides the lowering, so it leaves out what's in markup: that doesn't declare anything.
    /// </summary>
    /// <param name="withParameters">Whether to fill in <see cref="ComponentSignature.Parameters"/>.</param>
    public static FileDeclarations Find(string source, string path, string defaultNamespace, CSharpParseOptions? parseOptions = null, bool withParameters = false)
    {
        var code = TopLevelCode.Parse(WithoutMarkup(source, parseOptions), parseOptions);
        var space = code.Namespace?.Name.ToString() ?? defaultNamespace;
        var components = code.Members.Select(ComponentDeclaration.From).OfType<ComponentDeclaration>().ToList();
        var types = code.Members.Select(m => DeclaredType.From(m, path, space)).OfType<DeclaredType>()
            .Concat(components.Select(c => new DeclaredType(space, c.Name, c.TypeParameters?.Parameters.Count ?? 0, DeclaredType.Component, path)));
        return new([.. components.Select(c => withParameters ? c.Signature with { Parameters = c.Parameters } : c.Signature)], [.. types]);
    }

    /// <summary>With an expression in the place of each element.</summary>
    private static string WithoutMarkup(string source, CSharpParseOptions? options)
    {
        var code = new StringBuilder();
        foreach (var part in Parser.Parse(source, options).Code.Parts)
        {
            if (part is MarkupElement element) code.Append(element.Previous is null ? " null " : " ");
            else code.Append(source, part.Span.Start, part.Span.Length);
        }
        return code.ToString();
    }
}
