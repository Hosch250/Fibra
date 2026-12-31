using System.Reflection;
using Examples;

namespace Fibra.Testing.Tests;

/// <summary>The examples on the documentation site, in docs/site/examples. The build checks that they compile.</summary>
public class DocsExamplesTests
{
    /// <summary>Those that can render by themselves. The others are inside of these.</summary>
    public static TheoryData<string> Examples => [.. Components.Where(c => Create(c).GetParameters().All(p => p.IsOptional)).Select(c => c.FullName!)];

    private static IEnumerable<Type> Components => typeof(Api).Assembly.GetTypes().Where(t => t.IsDefined(typeof(ComponentAttribute)));

    [Theory]
    [MemberData(nameof(Examples))]
    public async Task Each_renders_without_warnings_also_after_its_buttons_are_clicked(string name)
    {
        var create = Create(typeof(Api).Assembly.GetType(name)!);
        var screen = new TestScreen();
        screen.StubModule("./map.js").OnCommand("zoomIn", _ => null);

        Node example = (Element)create.Invoke(null, [.. create.GetParameters().Select(p => p.DefaultValue is DBNull ? Type.Missing : p.DefaultValue)])!;
        screen.Render(Router.Create(example)); // the hooks of Routing need it
        await screen.WaitFor(() => Assert.DoesNotContain("Loading…", screen.ToString()));
        foreach (var button in screen.QueryAllByRole("button")) button.Click();

        Assert.NotEmpty(screen.ToString());
        Assert.Empty(screen.Warnings);
    }

    private static MethodInfo Create(Type component) => component.GetMethod("Create")!;
}
