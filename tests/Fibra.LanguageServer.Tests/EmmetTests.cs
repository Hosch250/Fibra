using Fibra.LanguageServer.Features.Emmet;

namespace Fibra.LanguageServer.Tests;

public class EmmetTests
{
    private const string Card = "Node Card(string title = \"\", Children children = default) => <p/>;\n";

    private static async Task<Protocol.CompletionItem?> OfferAsync(params (string, string)[] files) =>
        (await (await TestWorkspace.CreateAsync(files)).CompleteAsync()).SingleOrDefault(i => i.Detail == "Emmet");

    /// <summary>The snippet for an abbreviation in a fragment.</summary>
    private static async Task<string?> ExpandAsync(string abbreviation) =>
        (await OfferAsync(("Test.csxm", $"{Card}Node A() => (\n  <>\n    {abbreviation}$$\n  </>\n);")))?.TextEdit!.NewText;

    [Theory]
    [InlineData("div", "<div>$0</div>")]
    [InlineData("br", "<br/>")]
    [InlineData("Card", "<Card/>")]
    [InlineData("p{Hi there}", "<p>Hi there</p>")]
    [InlineData("p.a.b-c#d", "<p className=\"a b-c\" id=\"d\">$0</p>")]
    [InlineData(".a", "<div className=\"a\">$0</div>")]
    [InlineData("a", "<a href=\"$1\">$0</a>")]
    [InlineData("a[href=\"#\"]{Home}", "<a href=\"#\">Home</a>")]
    [InlineData("a[href=# title='x y']{Home}", "<a href=\"#\" title=\"x y\">Home</a>")]
    [InlineData("label[for=x]", "<label htmlFor=\"x\">$0</label>")]
    [InlineData("input[disabled name onChange={e => F(e)}]", "<input type=\"$1\" disabled name=\"$0\" onChange={e => F(e)\\}/>")]
    [InlineData("ul>li*3", "<ul>\n\t<li>$1</li>\n\t<li>$2</li>\n\t<li>$0</li>\n</ul>")]
    [InlineData("ul>.x$*2{Item $}", "<ul>\n\t<li className=\"x1\">Item 1</li>\n\t<li className=\"x2\">Item 2</li>\n</ul>")]
    [InlineData("p>.x", "<p>\n\t<div className=\"x\">$0</div>\n</p>")]
    [InlineData("p>a{x}", "<p><a href=\"$0\">x</a></p>")]
    [InlineData("section>h2+p", "<section>\n\t<h2>$1</h2>\n\t<p>$0</p>\n</section>")]
    [InlineData("ul>li>b{x}^li{y}", "<ul>\n\t<li><b>x</b></li>\n\t<li>y</li>\n</ul>")]
    [InlineData("div>(h2{a}>i{b})*2+p{c}", "<div>\n\t<h2>\n\t\ta\n\t\t<i>b</i>\n\t</h2>\n\t<h2>\n\t\ta\n\t\t<i>b</i>\n\t</h2>\n\t<p>c</p>\n</div>", "<div>\n\t<h2>a<i>b</i></h2>\n\t<h2>a<i>b</i></h2>\n\t<p>c</p>\n</div>")]
    [InlineData("table>.r>.c", "<table>\n\t<tr className=\"r\">\n\t\t<td className=\"c\">$0</td>\n\t</tr>\n</table>")]
    [InlineData("h$*2{x}", "<h1>x</h1>\n<h2>x</h2>")]
    [InlineData("i{$@-}*2", "<i>2</i>\n<i>1</i>")]
    [InlineData("i{$@5}*2", "<i>5</i>\n<i>6</i>")]
    [InlineData("Card[title=x]>p{y}", "<Card title=\"x\">\n\t<p>y</p>\n</Card>")]
    [InlineData("input:email", "<input type=\"email\" name=\"$1\" id=\"$0\"/>")]
    [InlineData("input:t[name=x].y", "<input className=\"y\" type=\"text\" id=\"$0\" name=\"x\"/>")]
    [InlineData("form:post>btn:s{Send}", "<form method=\"post\"><button type=\"submit\">Send</button></form>")]
    [InlineData("ul>li*2>a:link", "<ul>\n\t<li><a href=\"https://$1\">$2</a></li>\n\t<li><a href=\"https://$3\">$0</a></li>\n</ul>")]
    [InlineData("p>lorem4", "<p>Lorem ipsum dolor sit.</p>")]
    [InlineData("p*2>lorem3", "<p>Lorem ipsum dolor.</p>\n<p>Sit amet, consectetur.</p>")]
    [InlineData("lorem5", "Lorem ipsum dolor sit amet.")]
    [InlineData("ul>lorem2.x*2", "<ul>\n\t<li className=\"x\">Lorem ipsum.</li>\n\t<li className=\"x\">Dolor sit.</li>\n</ul>")]
    [InlineData("div>h2{x}+lorem2", "<div>\n\t<h2>x</h2>\n\tLorem ipsum.\n</div>")]
    public async Task Expansions(string abbreviation, string expected, string? alternative = null) =>
        Assert.Contains(await ExpandAsync(abbreviation), new[] { expected, alternative }.OfType<string>());

    /// <summary>Not in a file, because "$$" is the caret there.</summary>
    [Fact]
    public void More_than_one_dollar_pads_the_number() =>
        Assert.Equal("<i>01</i>\n<i>02</i>", new EmmetWriter(_ => true, _ => null).Write(EmmetParser.Parse("i{$$}*2")!, null, isExpression: false)!.Value.Snippet);

    [Theory]
    [InlineData("ul>")]
    [InlineData("ul>li*")]
    [InlineData("ul>li*0")]
    [InlineData("nothing")]
    [InlineData("ul>nothing")]
    [InlineData("Missing")]
    [InlineData("(ul>li")]
    [InlineData("p[a=\"x]")]
    [InlineData("p..x")]
    [InlineData("div*1001")]
    [InlineData("div*100>p*100")]
    [InlineData("div*99999999999")]
    [InlineData("lorem0")]
    [InlineData("lorem99999999999")]
    [InlineData("p*1000>lorem")]
    [InlineData("lorem>b")]
    [InlineData("div:x")]
    [InlineData("note:")]
    public async Task Not_an_abbreviation(string text) => Assert.Null(await ExpandAsync(text));

    [Theory]
    [InlineData("Node A() => ul>li$$;")]
    [InlineData("Node A() => .x$$;")]
    [InlineData("Node A() {\n  return p{x}$$;\n}")]
    [InlineData("Node A(bool b) => b ? <p/> : p{x}$$;")]
    [InlineData("Node A(int[] b) => <p>{b.Select(x => i.x$$)}</p>;")]
    [InlineData("Node A(int[] b) => <p>{b.Select(x=>i.x$$)}</p>;")]
    [InlineData("Node A() => <div>ul$$</div>;")]
    [InlineData("Node A() => <div className=\"x\">ul>li$$</div>;")]
    [InlineData("Node A() => <div><p/>p{x}$$<p/></div>;")]
    public async Task Offered(string source) => Assert.NotNull(await OfferAsync(("Test.csxm", source)));

    [Theory]
    [InlineData("Node A() => <p>This is a$$</p>;")]
    [InlineData("Node A() => <p>\n  p$$ values\n</p>;")]
    [InlineData("Node A() => <p title=\"ul>li$$\"/>;")]
    [InlineData("Node A() => <p ul$$/>;")]
    [InlineData("Node A() => <ul$$/>;")]
    [InlineData("Node A() {\n  // ul>li$$\n  return <p/>;\n}")]
    [InlineData("Node A() => <p>{\"ul>li$$\"}</p>;")]
    [InlineData("Node A(string a) => <p>{a.b$$}</p>;")]
    [InlineData("Node A(int a, int b) => <p title={(a>b$$)}/>;")]
    [InlineData("Node A(int[] c) => <p>{c.Select(p => p.b$$)}</p>;")]
    [InlineData("Node A(int x) => <p>{x\n.b$$}</p>;")]
    [InlineData("Node A() => p$$;")]
    [InlineData("Node A() => lorem$$;")]
    [InlineData("Node A() => (lorem)$$;")]
    [InlineData("Node A(Func<int, Node> f) => <p>{f(link:$$)}</p>;")]
    [InlineData("Node A(Func<int, Node> f) => <p>{f(a:link$$)}</p>;")]
    [InlineData("Node A() => <p>\n  The input:$$\n</p>;")]
    [InlineData("Node A() => <p>{i$$}</p>;")]
    public async Task Not_offered(string source) => Assert.Null(await OfferAsync(("Test.csxm", source)));

    [Fact]
    public async Task Shorthands_are_listed_as_their_name_is_typed()
    {
        var workspace = await TestWorkspace.CreateAsync("Node A() => <div>p>input:$$</div>;");
        var all = (await workspace.CompleteAsync(':')).Select(i => i.Label).ToList();
        Assert.Contains("p>input:email", all);
        Assert.DoesNotContain("p>input:t", all);
        await workspace.ChangeAsync("Test.csxm", "Node A() => <div>p>input:da$$</div>;");
        var list = await workspace.CompletionListAsync();
        Assert.True(list.IsIncomplete);
        Assert.Equal(["p>input:date", "p>input:datetime-local"], list.Items.Where(i => i.Detail == "Emmet").Select(i => i.Label));
    }

    [Fact]
    public async Task Several_elements_in_CSharp_get_a_fragment() =>
        Assert.Equal("<>\n\t<p>a</p>\n\t<p>b</p>\n</>", (await OfferAsync(("Test.csxm", "Node A() => p{a}+p{b}$$;")))!.TextEdit!.NewText);

    [Fact]
    public async Task The_element_around_it_decides_what_is_left_out() =>
        Assert.Equal("<li className=\"x\">$0</li>", (await OfferAsync(("Test.csxm", "Node A() => <ul>.x$$</ul>;")))!.TextEdit!.NewText);

    [Theory]
    [InlineData("li.TodoItem", "<li className={TodoItemStyles.TodoItem\\}>$0</li>")]
    [InlineData("li.TodoItem.is-done.other", "<li className={\\$\"{TodoItemStyles.TodoItem\\} {TodoItemStyles.IsDone\\} other\"\\}>$0</li>")]
    [InlineData("li.other", "<li className=\"other\">$0</li>")]
    public async Task Classes_of_the_css_file_become_constants(string abbreviation, string expected) => Assert.Equal(expected, (await OfferAsync(
        ("TodoItem.csxm", $"Node TodoItem() => <ul>{abbreviation}$$</ul>;"), ("TodoItem.module.css", ".TodoItem { &.is-done {} }")))!.TextEdit!.NewText);

    [Fact]
    public async Task Triggers_other_than_letters_only_offer_an_abbreviation()
    {
        var workspace = await TestWorkspace.CreateAsync("Node A() => <ul>li*3$$</ul>;");
        Assert.Equal(["li*3"], (await workspace.CompleteAsync('3')).Select(i => i.Label));
        await workspace.ChangeAsync("Test.csxm", "Node A(int a1) => <ul>{a1$$}</ul>;");
        Assert.Empty(await workspace.CompleteAsync('1'));
    }
}
