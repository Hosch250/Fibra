using System.Collections.Immutable;
using System.Text;
using Fibra.Compiler;
using Fibra.Compiler.Css;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.Generator;

/// <summary>For each .module.css file, writes a class with the names in it (spec 5.12). Fibra.Build writes the CSS that matches.</summary>
[Generator]
public sealed class StylesGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var files = context.AdditionalTextsProvider.Where(file => CssFiles.IsModule(file.Path));
        var settings = context.AnalyzerConfigOptionsProvider.Select((options, _) => ProjectSettings.Read(options.GlobalOptions));

        // For "composes". Most edits don't change these, and then the other files aren't written again.
        var classes = files.Select((file, cancel) => new CssClasses(file.Path, new(file.GetText(cancel)?.ToString() ?? ""))).Collect()
            .WithComparer(SameItems.Instance);

        context.RegisterSourceOutput(files.Combine(settings).Combine(classes), (output, input) =>
        {
            var ((file, project), classes) = input;
            var source = file.GetText(output.CancellationToken) ?? SourceText.From("");
            var (code, diagnostics) = StylesWriter.Write(file.Path, source.ToString(), project, classes);
            output.Report(diagnostics, file.Path, source);
            output.AddSource(project.HintName(file.Path), SourceText.From(code, Encoding.UTF8));
        });
    }

    private sealed class SameItems : IEqualityComparer<ImmutableArray<CssClasses>>
    {
        public static SameItems Instance { get; } = new();
        public bool Equals(ImmutableArray<CssClasses> first, ImmutableArray<CssClasses> second) => first.SequenceEqual(second);
        public int GetHashCode(ImmutableArray<CssClasses> classes) => classes.Length;
    }
}
