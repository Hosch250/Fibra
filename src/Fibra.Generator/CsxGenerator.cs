using System.Text;
using Fibra.Compiler;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.Generator;

/// <summary>Lowers every .csxm file of a project to C# (spec 6.2).</summary>
[Generator]
public sealed class CsxGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var files = context.AdditionalTextsProvider
            .Where(file => file.Path.EndsWith(".csxm", StringComparison.OrdinalIgnoreCase));

        var settings = context.AnalyzerConfigOptionsProvider.Select((options, _) => ProjectSettings.Read(options.GlobalOptions));

        var parseOptions = context.ParseOptionsProvider.Select((options, _) => (CSharpParseOptions)options);

        var declarations = files.Combine(settings).Combine(parseOptions).Select((input, cancel) =>
        {
            var ((file, project), options) = input;
            return FileDeclarations.Find(Text(file, cancel), file.Path, project.DefaultNamespace(file.Path), options, withParameters: !project.HasSignaturesOnly);
        });
        var ownComponents = declarations.SelectMany((found, _) => found.Components).Collect();
        context.RegisterSourceOutput(ownComponents.Combine(settings).Select((both, _) => !both.Right.SplitsLazy && both.Left.Any(c => c.IsLazy)), (output, loadsOnDemand) =>
        {
            if (loadsOnDemand) output.AddSource("LazyAssembly.g.cs", Lowering.LazyAssemblyCode);
        });

        var types = FindTypes(context, declarations);
        var components = ownComponents.Combine(types).Select((both, _) => new ComponentIndex(both.Left).WithDelegates(both.Right))
            .Combine(context.CompilationProvider.Select((compilation, _) => LibraryComponents.Find(compilation)))
            .Select((both, _) => both.Left.Concat(both.Right));

        var clashes = types.Select((all, _) => NameClashes.Find(all));
        var isDebugLibrary = context.CompilationProvider.Select((compilation, _) =>
            compilation.Options is { OptimizationLevel: OptimizationLevel.Debug, OutputKind: OutputKind.DynamicallyLinkedLibrary });
        var inputs = files.Combine(components).Combine(clashes).Combine(settings).Combine(parseOptions).Combine(isDebugLibrary);
        context.RegisterSourceOutput(inputs, (output, input) =>
        {
            var (((((file, index), clashed), project), options), isDebugLibrary) = input;
            Generate(output, file, new(
                file.Path, project.DefaultNamespace(file.Path), index,
                project.HasSignaturesOnly ? Bodies.None : Bodies.Valid, options)
            {
                Clashes = clashed, SplitsLazy = project.SplitsLazy, WritesPlaces = project.HasDevTools, IsDebugLibrary = isDebugLibrary,
            }, project);
        });
    }

    /// <summary>All of the project, from .csxm and .cs files.</summary>
    private static IncrementalValueProvider<IEnumerable<DeclaredType>> FindTypes(IncrementalGeneratorInitializationContext context, IncrementalValuesProvider<FileDeclarations> declarations)
    {
        var csharpTypes = context.SyntaxProvider.CreateSyntaxProvider(
            (node, _) => node is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax,
            (found, _) => DeclaredType.From(found.Node, found.Node.SyntaxTree.FilePath)).Where(type => type is not null);
        return declarations.SelectMany((found, _) => found.Types).Collect().Combine(csharpTypes.Collect())
            .Select((both, _) => both.Left.Concat(both.Right.Select(type => type!)));
    }

    private static void Generate(SourceProductionContext output, AdditionalText file, LoweringOptions options, ProjectSettings project)
    {
        var source = file.GetText(output.CancellationToken) ?? SourceText.From("");
        var result = Lowering.Lower(source.ToString(), options);
        output.Report(result.Diagnostics, file.Path, source);
        output.AddSource(project.HintName(file.Path), SourceText.From(result.Code, Encoding.UTF8));
    }

    private static string Text(AdditionalText file, CancellationToken cancel) => file.GetText(cancel)?.ToString() ?? "";
}
