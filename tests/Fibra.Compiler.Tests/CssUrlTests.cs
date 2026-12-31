using Fibra.Compiler.Css;

namespace Fibra.Compiler.Tests;

public class CssUrlTests
{
    [Theory]
    [InlineData("a { b: url(x.png) }", "url(x.png)", "x.png")]
    [InlineData("a { b: URL( 'x y.png' ) c }", "URL( 'x y.png' )", "x y.png")]
    [InlineData("a { b: url(\"x).png\") }", "url(\"x).png\")", "x).png")]
    [InlineData(@"a { b: url(x\).png) }", @"url(x\).png)", "x).png")]
    [InlineData("@import url(x.css);", "url(x.css)", "x.css")]
    [InlineData("a { b: url()", "url()", "")]
    [InlineData("a { b: url(x", "url(x", "x")]
    [InlineData("a { b: url('x", "url('x", "x")]
    public void Finds_addresses(string css, string written, string address)
    {
        var url = Assert.Single(CssUrl.In(css));
        Assert.Equal((written, address), (css.Substring(url.Start, url.Length), url.Address));
    }

    [Theory]
    [InlineData("/* url(x) */ a { b: 'url(x)' }")]
    [InlineData("a { b: my-url(x) curl(x) url }")]
    [InlineData("")]
    public void Finds_none(string css) => Assert.Empty(CssUrl.In(css));

    [Theory]
    [InlineData("img/a.png")]
    [InlineData("./img/../img/a.png?v=1#b")]
    [InlineData("img/a%2Epng")]
    [InlineData("/img/none.png")]
    [InlineData("//example.com/none.png")]
    [InlineData(@"\\example.com\none.png")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("https://example.com/none.png")]
    [InlineData("C:/none.png")]
    [InlineData("#gradient")]
    [InlineData("_content/Lib/none.png")]
    [InlineData("")]
    public void Leaves_right_addresses_and_those_from_elsewhere(string address) => Assert.Null(ErrorOf(address));

    [Theory]
    [InlineData("none.png", "There's no 'wwwroot/none.png'.")]
    [InlineData("next.png", "move it to wwwroot")]
    [InlineData("../img/a.png", "leaves the app's folder")]
    [InlineData("img/../../a.png", "leaves the app's folder")]
    // Nothing outside of the two folders is looked at, such as a computer in the network.
    [InlineData("%5C%5Cexample.com%5Cx.png", "There's no 'wwwroot/example.com/x.png'.")]
    [InlineData("a/%2E%2E/%2E%2E/%2E%2E/x.png", "leaves the app's folder")]
    [InlineData("<|>\0", "There's no")]
    public void Finds_wrong_addresses(string address, string error) => Assert.Contains(error, ErrorOf(address));

    private static string? ErrorOf(string address) => new CssUrl(address, 0, 0).FindError("app", "app/Pages", path =>
    {
        Assert.True(path.StartsWith("app/wwwroot/", StringComparison.Ordinal) || path.StartsWith("app/Pages/", StringComparison.Ordinal), path);
        Assert.DoesNotContain("..", path);
        return path is "app/wwwroot/img/a.png" or "app/Pages/next.png";
    });
}
