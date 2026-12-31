using Fibra.Compiler.Css;

namespace Fibra.Compiler.Tests;

public class CssModuleTests
{
    /// <summary>The class names and @keyframes get the suffix "+", so that the expected text shows which were found.</summary>
    [Theory]
    [InlineData(".a { color: red }", ".a+ { color: red }")]
    [InlineData(".a.b > .c:hover,.d::before{}", ".a+.b+ > .c+:hover,.d+::before{}")]
    [InlineData("li.a, #id.b, *.c, [x].d {}", "li.a+, #id.b+, *.c+, [x].d+ {}")]
    [InlineData(":is(.a, :not(.b)) {}", ":is(.a+, :not(.b+)) {}")]
    [InlineData(".-a, .--b, ._c, .é {}", ".-a+, .--b+, ._c+, .é+ {}")]
    [InlineData(@".md\:flex, .\31 0 {}", @".md\:flex+, .\31 0+ {}")]
    public void Selectors(string css, string expected) => Expect(css, expected);

    [Theory]
    [InlineData(".a { .b & {} &.c {} > .d { .e {} } color: red; .f {} }", ".a+ { .b+ & {} &.c+ {} > .d+ { .e+ {} } color: red; .f+ {} }")]
    [InlineData(".a { a:hover .b {} }", ".a+ { a:hover .b+ {} }")]
    [InlineData("@media (min-width: 1.5px) { .a {} }", "@media (min-width: 1.5px) { .a+ {} }")]
    [InlineData("@container card (width > .5em) { .a {} }", "@container card (width > .5em) { .a+ {} }")]
    [InlineData("@scope (.a) to (.b) { .c {} }", "@scope (.a+) to (.b+) { .c+ {} }")]
    [InlineData("@supports selector(.a > .b) { .c {} }", "@supports selector(.a+ > .b+) { .c+ {} }")]
    public void Nested_rules_and_at_rules(string css, string expected) => Expect(css, expected);

    [Theory]
    [InlineData("@layer base.reset, x; @layer base.reset { .a {} }", "@layer base.reset, x; @layer base.reset { .a+ {} }")]
    [InlineData("@import 'x.css' layer(a.b); .a {}", "@import 'x.css' layer(a.b); .a+ {}")]
    [InlineData("@keyframes k { 12.5% { top: .5px } to {} }", "@keyframes k+ { 12.5% { top: .5px } to {} }")]
    [InlineData("/* .x { */ .a /* .y */ {}", "/* .x { */ .a+ /* .y */ {}")]
    [InlineData(".a { content: '} .x {'; } .b {}", ".a+ { content: '} .x {'; } .b+ {}")]
    [InlineData(@"[t='\'.x'].a {}", @"[t='\'.x'].a+ {}")]
    [InlineData(".a { background: url(img/x.y.png;{) } .b {}", ".a+ { background: url(img/x.y.png;{) } .b+ {}")]
    [InlineData(".a { background: url('x.png}') } .b {}", ".a+ { background: url('x.png}') } .b+ {}")]
    [InlineData(".a { background: url( data:a/*b ) } .b {}", ".a+ { background: url( data:a/*b ) } .b+ {}")]
    [InlineData(".a { filter: progid:Some.Filter(x.y) }", ".a+ { filter: progid:Some.Filter(x.y) }")]
    [InlineData(":root { --x: { .y {} }; --z: .5; } .a {}", ":root { --x: { .y {} }; --z: .5; } .a+ {}")]
    public void Other_dots_stay(string css, string expected) => Expect(css, expected);

    [Theory]
    [InlineData("animation: 1s spin", "animation: 1s spin+")]
    [InlineData("ANIMATION-NAME: spin", "ANIMATION-NAME: spin+")]
    [InlineData("animation-name: 'spin', \"s\"", "animation-name: 'spin+', \"s+\"")]
    [InlineData("-webkit-animation: spin 1s !important", "-webkit-animation: spin+ 1s !important")]
    [InlineData("animation: spin 1s, s .5s -1s, page 2s", "animation: spin+ 1s, s+ .5s -1s, page 2s")]
    [InlineData("animation: /* spin */ sp\\69n 1s", "animation: /* spin */ sp\\69n+ 1s")]
    [InlineData("animation: SPIN 1s", "animation: SPIN 1s")]
    [InlineData("animation: ease-in 1s, 1s ease-in ease-in", "animation: ease-in 1s, 1s ease-in ease-in+")]
    [InlineData("animation-name: ease-in", "animation-name: ease-in+")]
    [InlineData("animation: 1s steps(2, s) spin", "animation: 1s steps(2, s) spin+")]
    [InlineData("animation: var(--spin, spin 1s) 2s", "animation: var(--spin, spin+ 1s) 2s")]
    [InlineData("animation: var(--a, var(--b, spin)) s", "animation: var(--a, var(--b, spin+)) s+")]
    [InlineData("animation-name: if(style(--s: spin): spin; media(s) and (x: s): none; else: s), s", "animation-name: if(style(--s: spin): spin+; media(s) and (x: s): none; else: s+), s+")]
    [InlineData("animation: IF(else:spin 1s ease-in) ease-in", "animation: IF(else:spin+ 1s ease-in) ease-in")]
    [InlineData("animation-name: if(else: :global(spin); s: var(--x, s))", "animation-name: if(else: spin; s: var(--x, s+))")]
    [InlineData("animation: var(--spin) s", "animation: var(--spin) s+")]
    [InlineData("animation: :global(spin) 1s", "animation: spin 1s")]
    [InlineData("--spin: spin; transition: spin 1s; will-change: s", "--spin: spin; transition: spin 1s; will-change: s")]
    public void Animations(string declarations, string expected)
    {
        const string before = "@keyframes ease-in {} @-webkit-keyframes 'spin' {}", after = "@media print { @keyframes s { to {} } }";
        Expect($"{before} .a {{ {declarations} }} {after}",
            $"@keyframes ease-in+ {{}} @-webkit-keyframes 'spin+' {{}} .a+ {{ {expected} }} @media print {{ @keyframes s+ {{ to {{}} }} }}");
    }

    [Theory]
    [InlineData("@keyframes :global(spin) {} .a { animation: spin 1s }", "@keyframes spin {} .a+ { animation: spin 1s }")]
    [InlineData("@keyframes important {} .a { animation: important 1s !important }", "@keyframes important+ {} .a+ { animation: important+ 1s !important }")]
    [InlineData("@property --spin { syntax: '*' } @font-face { src: spin }", "@property --spin { syntax: '*' } @font-face { src: spin }")]
    public void Other_at_rules_and_global_animations_stay(string css, string expected) => Expect(css, expected);

    [Theory]
    [InlineData(":global(.x) .a {}", ".x .a+ {}")]
    [InlineData(".a:global(.x:not(.y)), .b {}", ".a+.x:not(.y), .b+ {}")]
    [InlineData(".a { :global(.x) & {} }", ".a+ { .x & {} }")]
    [InlineData(":global-ish(.a) {}", ":global-ish(.a+) {}")]
    public void Global_names_stay(string css, string expected) => Expect(css, expected);

    [Theory]
    [InlineData(".a { composes: b; color: red }", ".a+ {  color: red }")]
    [InlineData(".a { color: red; COMPOSES: b c from './x.module.css' }", ".a+ { color: red; }")]
    [InlineData(".a { --composes: b; composes-x: b }", ".a+ { --composes: b; composes-x: b }")]
    public void Composes_is_not_for_browsers(string css, string expected) => Expect(css, expected);

    [Theory]
    [InlineData(".a { composes: b c }", "a: b c")]
    [InlineData(".a, .b { composes: c /* x */ d ; }", "a: c d; b: c d")]
    [InlineData(".a { composes: b from \"./x.module.css\", c from global, d }", "a: b(./x.module.css) c(global) d")]
    [InlineData(".a { composes: from from global }", "a: from(global)")]
    [InlineData(".a { composes: b } .a { composes: c }", "a: b c")]
    [InlineData("@layer x { .a { @layer y { composes: b } } }", "a: b")]
    [InlineData(".a.b { composes: c }", "error 7")]
    [InlineData(".a, p { composes: c }", "error 8")]
    [InlineData(".a { &:hover { composes: c } }", "error 15")]
    [InlineData(".a { @media print { composes: c } }", "error 20")]
    [InlineData(":global(.a) { composes: c }", "error 14")]
    [InlineData("p { } composes: c;", "error 6")]
    [InlineData(".a { composes: }", "error 5")]
    [InlineData(".a { composes: 1b }", "error 5")]
    [InlineData(".a { composes: b from }", "error 5")]
    [InlineData(".a { composes: b from x }", "error 5")]
    [InlineData(".a { composes: b from global c }", "error 5")]
    [InlineData(".a { composes: b,, c }", "a: b c; error 5")]
    public void Compositions(string css, string expected)
    {
        var module = new CssModule(css);
        var found = module.Compositions.Select(c => $"{c.Key}: {string.Join(" ", c.Value.Select(part => part.Name.Name + (part.Source is null ? "" : $"({part.Source.Path ?? "global"})")))}");
        Assert.Equal(expected, string.Join("; ", found.Concat(module.WrongCompositions.Select(wrong => $"error {wrong.Start}"))));
    }

    /// <summary>As while typing. It mustn't throw or loop.</summary>
    [Fact]
    public void Every_beginning_of_a_file_is_accepted()
    {
        const string css = "@scope (.a) { .b\\31 :global(.c, 'd\\'') { x: url( \"e\" ) url(f\\)g); --h: {i} } } /* j */ .k"
            + " { -webkit-animation: 'l' 1s, var(--m, l) steps(2), :global(n) \\6c, if(style(--x: (l)): l; else: 'l') !important } @-webkit-keyframes 'l' {} @keyframes :global(n) {} .o, .p { composes: q r from \"s\\75\", t from global } @keyframes l";
        for (var length = 0; length <= css.Length; length++) Assert.StartsWith(css[..Math.Min(length, 9)], new CssModule(css[..length]).AddSuffix(""));
    }

    [Theory]
    [InlineData(@"md\:flex", "md:flex")]
    [InlineData(@"\31 0", "10")]
    [InlineData(@"\1F600x", "😀x")]
    [InlineData(@"\0", "\uFFFD")]
    public void Escapes(string written, string name) => Assert.Equal(name, Assert.Single(new CssModule($".{written} {{}}").Classes).Name);

    [Fact]
    public void A_suffix_depends_on_the_project_and_the_path_within_it()
    {
        var suffix = CssFiles.Suffix("App", CssFiles.RelativePath(@"C:\src\App\", @"c:\src\App\Pages\A.module.css"));
        Assert.Matches("^_[0-9a-z]{6}$", suffix);
        Assert.Equal(suffix, CssFiles.Suffix("App", CssFiles.RelativePath("/home/app", "/home/app/Pages/A.module.css")));
        Assert.NotEqual(suffix, CssFiles.Suffix("App", "A.module.css"));
        Assert.NotEqual(suffix, CssFiles.Suffix("Lib", "Pages/A.module.css"));
    }

    [Theory]
    [InlineData("/home/app/Pages/A.csxm", "Pages/A.csxm")]
    [InlineData("/home/app/Pages/../A.csxm", "A.csxm")]
    // MSBuild leaves the dots in the path of a linked file.
    [InlineData("/home/app/../Shared/A.csxm", "A.csxm")]
    [InlineData("/home/apple/A.csxm", "A.csxm")]
    public void Files_from_outside_the_project_count_as_at_its_root(string path, string relative) =>
        Assert.Equal(relative, CssFiles.RelativePath("/home/app/", path));

    private static void Expect(string css, string expected) => Assert.Equal(expected, new CssModule(css).AddSuffix("+"));
}
