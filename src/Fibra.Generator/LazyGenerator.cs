using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Fibra.Generator;

/// <summary>
/// For each [Lazy] component in a referenced project, writes a proxy with the same name and props (spec 5.11). The
/// project's code only names the proxy, so nothing loads the component's assembly before the component renders.
/// </summary>
[Generator]
public sealed class LazyGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // The code itself flows through the pipeline, so nothing is generated again until it differs.
        var proxies = context.CompilationProvider.SelectMany((compilation, _) => LibraryComponents.LazyProxies(compilation));
        context.RegisterSourceOutput(proxies, (output, proxy) =>
            output.AddSource(proxy.Name + ".lazy.g.cs", SourceText.From(proxy.Code, Encoding.UTF8)));
    }
}
