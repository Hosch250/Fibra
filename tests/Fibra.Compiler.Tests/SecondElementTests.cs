namespace Fibra.Compiler.Tests;

/// <summary>Several elements where there's room for one are one clear error (spec 3.1).</summary>
public class SecondElementTests
{
    [Fact]
    public Task After_an_element_that_is_returned() => Harness.Expect("""
        Node Counter(string label, int start = 0) {
          var (count, setCount) = UseState(start);

          return (
            <button type="button" onClick={() => setCount(count + 1)}>
              {label}
            </button>
            [|<span|]>You clicked the button '{count}' times</span>
          );
        }
        """, "CSX0010");

    [Theory]
    [InlineData("<b/>[|<i|]/>")]
    [InlineData("<b/> [|<i|]/> <p/> <br/>")]
    [InlineData("<b/> /* and */ [|<i|]/>")]
    [InlineData("<b/> // and\n [|<i|]/>")]
    [InlineData("<></> [|<|]>text</>")]
    [InlineData("true ? <b/> [|<i|]/> : null")]
    [InlineData("<p>{true ? <b/> [|<i|]/> : null}</p>")]
    [InlineData("<p title=\"a\"/> [|<ul|]>{new[] { 1 }.Select(n => <li key={n}/>)}</ul>")]
    public Task Anywhere(string markup) => Harness.Expect($"Node A() => {markup};", "CSX0010");

    [Fact]
    public Task Each_place_has_its_own_error() => Harness.Expect(
        "Node A() => <p>{true ? <b/> [|<i|]/> : null}{true ? <b/> [|<i|]/> : null}</p>;", "CSX0010", "CSX0010");

    [Fact]
    public Task What_comes_after_them_is_still_known() =>
        Harness.Expect("Node A() => <b/> [|<B|]/>;\nNode B() => <p/>;", "CSX0010");
}
