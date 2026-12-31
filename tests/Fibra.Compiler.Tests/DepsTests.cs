namespace Fibra.Compiler.Tests;

/// <summary>CSX1003, React's exhaustive-deps.</summary>
public class DepsTests
{
    [Theory]
    [InlineData("UseEffect(() => Show(id), [|[]|]);")]
    [InlineData("UseEffect(() => Show(id), [|Deps.Once|]);")]
    [InlineData("UseLayoutEffect(() => { Show(id); return () => { }; }, [|[user]|]);")]
    [InlineData("UseEffect(() => Show(user.Name), [|[user.Id]|]);")]
    [InlineData("var x = UseMemo(() => count + 1, [|[id]|]); Show(x);")]
    [InlineData("var f = UseCallback((int n) => n + count, [|[]|]); Show(f);")]
    [InlineData("UseEffect(async token => { await Task.Delay(id, token); }, [|[]|]);")]
    [InlineData("UseEffect(() => Show(x: id), [|[]|]);")]
    [InlineData("var x = UseTask(async cancel => { await Task.Delay(id, cancel); return id; }, [|Deps.Once|]); Show(x);")]
    [InlineData("var query = UseRef<Query<int, int>>(); var x = UseTask((data, _) => data.Get(query.Current!, id), [|Deps.Once|]); Show(x);")]
    [InlineData("var (last, run, isRunning) = UseActionState<int, int>((n, i) => Task.FromResult(n + i), 0); UseEffect(() => Show(isRunning), [|[]|]);")]
    [InlineData("var (shown, show) = UseOptimistic(id); UseEffect(() => Show(shown), [|[]|]);")]
    [InlineData("UseEffect(() => Helpers.Rename(id: id, name: \"a\"), [|[]|]);")]
    [InlineData("var b = UseMemo(() => <Badge text={user.Name}/>, [|[]|]); Show(b);")]
    public Task Reports_what_is_left_out(string body) => Expect(body, "CSX1003");

    [Theory]
    [InlineData("UseEffect(() => Show(id), [id]);")]
    [InlineData("UseEffect(() => Show(id), Deps.None);")]
    [InlineData("UseEffect(() => Show(user.Name), [user]);")]
    [InlineData("UseEffect(() => Show(user.Name), [user.Name]);")]
    [InlineData("UseEffect(() => { var own = 1; setCount(own); dispatch(1); box.Current = 2; }, []);")]
    [InlineData("const int fixedValue = 1; UseEffect(() => Show(fixedValue), []);")]
    [InlineData("UseEffect(() => setCount(c => c + 1), Deps.Once);")]
    [InlineData("var onTick = UseEffectEvent(() => Show(id)); UseEffect(() => onTick(), []);")]
    [InlineData("var (last, run, isRunning) = UseActionState<int, int>((n, i) => Task.FromResult(n + i), 0); UseEffect(() => { run(1); }, []);")]
    [InlineData("var (shown, show) = UseOptimistic(id); UseEffect(() => show(1), []);")]
    [InlineData("UseEffect(() => Show(x: 1), []);")]
    [InlineData("var x = UseTask(() => Task.FromResult(id), [id]); Show(x);")]
    [InlineData("UseEffect(() => Show(new User(Id: id, Name: \"a\")), [id]);")]
    [InlineData("UseEffect(() => { User other = new(Name: \"a\", Id: 1); Show(other); }, []);")]
    [InlineData("var b = UseMemo(() => <Badge text=\"a\" key=\"b\">c</Badge>, []); Show(b);")]
    public Task Accepts_complete_and_stable_deps(string body) => Expect(body);

    /// <summary>Only Fibra's own Ref is the same on every render.</summary>
    [Fact]
    public async Task A_type_with_the_name_of_one_of_Fibra_is_not_stable()
    {
        var result = await Harness.Compile(new()
        {
            ["Ref.cs"] = "namespace Acme.Fibra;\npublic record Ref(int Id);",
            ["A.csxm"] = "Node A(int id) { var other = new Acme.Fibra.Ref(id); UseEffect(() => Console.Write(other), []); return null; }",
        });
        Assert.Equal("CSX1003", Assert.Single(result.Diagnostics).Id);
    }

    private static Task Expect(string body, params string[] ids) => Harness.Expect($$"""
        record User(int Id, string Name);
        static class Helpers { public static void Show(object? x) { } public static void Rename(int id, string name) { } }
        Node Badge(string text, Children children = default) => <b>{text}{children}</b>;
        Node A(int id, User user) {
          var (count, setCount) = UseState(0);
          var (sum, dispatch) = UseReducer((int s, int a) => s + a, 0);
          var box = UseRef(0);
          {{body.Replace(" Show(", " Helpers.Show(")}}
          return <p>{count}{sum}</p>;
        }
        """, ids);
}
