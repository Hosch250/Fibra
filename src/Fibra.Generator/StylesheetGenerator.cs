using System.Text;
using Fibra.Compiler;
using Fibra.Compiler.Css;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.Generator;

/// <summary>In Debug builds, writes a class with the text of each CSS file next to the components, for hot reload (spec 6.5).</summary>
[Generator]
public sealed class StylesheetGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var files = context.AdditionalTextsProvider.Where(file => CssFiles.IsCss(file.Path));
        var settings = context.AnalyzerConfigOptionsProvider.Select((options, _) => ProjectSettings.Read(options.GlobalOptions));
        var isDebug = context.CompilationProvider.Select((compilation, _) => compilation.Options.OptimizationLevel == OptimizationLevel.Debug);

        context.RegisterSourceOutput(files.Combine(settings).Combine(isDebug), (output, input) =>
        {
            var ((file, project), isDebug) = input;
            if (!isDebug || project.HasSignaturesOnly) return;
            var css = file.GetText(output.CancellationToken)?.ToString() ?? "";
            output.AddSource(project.HintName(file.Path), SourceText.From(StylesheetWriter.Write(file.Path, css, project), Encoding.UTF8));
        });
    }
}
