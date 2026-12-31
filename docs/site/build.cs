// Builds the documentation site into bin/site: dotnet run docs/site/build.cs
// Build Fibra.slnx first, because the API pages come from the assemblies and their XML comments.
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

const string GitHub = "https://github.com/Hosch250/Fibra";

var site = Folder();
var repo = Path.GetFullPath(Path.Combine(site, "..", ".."));
var (guide, api) = (Path.Combine(site, "obj", "guide"), Path.Combine(site, "obj", "api"));

WriteGuide();
Clear(api);
Clear(Path.Combine(site, "bin", "site")); // or pages that are gone would stay
Run("tool", "restore");
Run("docfx", "metadata", "docfx.json");
LinkSpec();
Run("docfx", "build", "docfx.json", "--warningsAsErrors");
File.Delete(Path.Combine(site, "bin", "site", "manifest.json")); // only for DocFX, and it names folders of this computer

// docs/guide.md stays one file, because it's read on GitHub too. Here, each of its parts is a page.
void WriteGuide()
{
    Clear(guide);
    var pages = Sections(File.ReadAllLines(Path.Combine(repo, "docs", "guide.md")));
    var pageOf = pages.SelectMany(page => page.Lines.Select(HeadingOf).OfType<string>().Select(heading => (heading, page)))
        .ToDictionary(x => Slug(x.heading), x => x.page.Name);

    foreach (var (name, lines) in pages)
        File.WriteAllLines(Path.Combine(guide, name + ".md"), Outside(lines, line => LinksOf(Regex.Replace(line, "^#(#+ )", "$1"))));
    File.WriteAllLines(Path.Combine(guide, "toc.yml"), pages.Select(page => $"- {{ name: \"{HeadingOf(page.Lines[0])}\", href: {page.Name}.md }}"));

    string LinksOf(string line) => Regex.Replace(line, @"\]\((#|\.\./)([^)]*)\)", link => link.Groups[1].Value == "#"
        ? pageOf.TryGetValue(link.Groups[2].Value, out var page) ? $"]({page}.md#{link.Groups[2]})" : throw new($"The guide has no heading #{link.Groups[2]}.")
        : $"]({GitHubAddress(link.Groups[2].Value)})");
}

// The parts of the guide, from one "## " to the next. The introduction before the first is for GitHub.
List<(string Name, List<string> Lines)> Sections(string[] guideLines)
{
    var pages = new List<(string Name, List<string> Lines)>();
    Outside(guideLines, line =>
    {
        if (line.StartsWith("## ")) pages.Add((Slug(line[3..]), []));
        return line;
    }, line => { if (pages.Count > 0) pages[^1].Lines.Add(line); });
    return pages;
}

// Comments such as "(spec 5.3)" become links to that part of the spec.
void LinkSpec()
{
    var headings = File.ReadLines(Path.Combine(repo, "SPEC.md")).Select(HeadingOf).OfType<string>()
        .Select(heading => (Match: Regex.Match(heading, @"^\d+(\.\d+)*"), heading)).Where(x => x.Match.Success)
        .ToDictionary(x => x.Match.Value, x => Slug(x.heading));
    foreach (var file in Directory.EnumerateFiles(api, "*.yml"))
        File.WriteAllText(file, Regex.Replace(File.ReadAllText(file), @"\(spec (\d+(?:\.\d+)*)\)", spec =>
            headings.TryGetValue(spec.Groups[1].Value, out var slug)
                ? $"([spec {spec.Groups[1]}]({GitHubAddress("SPEC.md#" + slug)}))"
                : throw new($"{Path.GetFileName(file)} names {spec.Value}, which the spec doesn't have.")));
}

string GitHubAddress(string path)
{
    var file = Path.Combine(repo, path.Split('#')[0]);
    if (!Path.Exists(file)) throw new($"The guide links to {path}, which doesn't exist.");
    return $"{GitHub}/{(Directory.Exists(file) ? "tree" : "blob")}/main/{path}";
}

// Changes the lines that aren't in a code block, where "#" isn't a heading.
static List<string> Outside(IEnumerable<string> lines, Func<string, string> change, Action<string>? each = null)
{
    var (result, isCode) = (new List<string>(), false);
    foreach (var line in lines)
    {
        var isFence = line.TrimStart().StartsWith("```");
        result.Add(isCode || isFence ? line : change(line));
        each?.Invoke(line);
        isCode ^= isFence;
    }
    return result;
}

static string? HeadingOf(string line) => Regex.Match(line, "^##+ (.+)$") is { Success: true } match ? match.Groups[1].Value : null;

// As GitHub makes them.
static string Slug(string heading) => Regex.Replace(heading.ToLowerInvariant(), @"[^\w\- ]", "").Replace(' ', '-');

static void Clear(string folder)
{
    if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    Directory.CreateDirectory(folder);
}

void Run(params string[] arguments)
{
    using var process = Process.Start(new ProcessStartInfo("dotnet", arguments) { WorkingDirectory = site })!;
    process.WaitForExit();
    if (process.ExitCode != 0) Environment.Exit(process.ExitCode);
}

static string Folder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
