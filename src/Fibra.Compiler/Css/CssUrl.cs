namespace Fibra.Compiler.Css;

/// <summary>The address in a "url(…)" (spec 5.12). Fibra.Build compiles this file too.</summary>
/// <param name="Start">Where the "url(" starts in the file.</param>
public sealed record CssUrl(string Address, int Start, int Length)
{
    /// <summary>The code of the warning.</summary>
    public const string MissingFile = "CSX0403";

    public static IEnumerable<CssUrl> In(string css)
    {
        for (var i = 0; i < css.Length;)
        {
            var end = CssTokens.End(css, i);
            if (CssTokens.IsNameStart(css, i) && CssTokens.EndOfName(css, i) is var open && open < css.Length && css[open] == '('
                && css[i..open].Equals("url", StringComparison.OrdinalIgnoreCase))
            {
                // With quotes, it's an ordinary function, whose arguments the token doesn't have.
                if (end == open) end = Math.Min(CssTokens.ClosingParenthesis(css, open) + 1, css.Length);
                yield return new(AddressIn(css[(open + 1)..end]), i, end - i);
            }
            i = end;
        }
    }

    /// <summary>
    /// The file that has to be in wwwroot, because the bundle is there. Null for an address that isn't checked: one with a
    /// scheme, one from the root of the server, a part of the page, and one in another library.
    /// </summary>
    public string? File
    {
        get
        {
            var path = Address.Split('?', '#')[0];
            if (path == "" || path[0] is '/' or '\\' || path.Split('/')[0].Contains(':') || path.StartsWith("_content/", StringComparison.Ordinal)) return null;
            return Uri.UnescapeDataString(path);
        }
    }

    /// <summary>What's wrong with an address. Null when nothing is.</summary>
    /// <param name="cssFolder">The folder of the CSS file, in which people often look for the image.</param>
    /// <param name="exists">Whether there's a file with this path.</param>
    public string? FindError(string projectFolder, string cssFolder, Func<string, bool> exists)
    {
        if (File is not { } file) return null;
        if (LeavesFolder(file)) return $"'{Address}' leaves the app's folder. Addresses in CSS count from wwwroot, not from the CSS file.";
        var path = string.Join("/", CssFiles.Parts(file));
        // Not with Path.Combine, which throws for some characters on .NET Framework, where Visual Studio builds.
        if (exists($"{projectFolder}/wwwroot/{path}")) return null;
        var isNextToCss = exists($"{cssFolder}/{path}");
        return $"There's no 'wwwroot/{path}'. Addresses in CSS count from wwwroot, not from the CSS file."
            + (isNextToCss ? " The file next to the CSS isn't part of the app, so move it to wwwroot." : "");
    }

    private static bool LeavesFolder(string file)
    {
        var depth = 0;
        foreach (var part in file.Split('/', '\\'))
        {
            if (part == "..") depth--;
            else if (part is not ("" or ".")) depth++;
            if (depth < 0) return true;
        }
        return false;
    }

    private static string AddressIn(string text)
    {
        text = (text.EndsWith(")", StringComparison.Ordinal) ? text[..^1] : text).Trim();
        if (text != "" && text[0] is '"' or '\'') text = text.Trim(text[0]);
        return CssTokens.Unescape(text);
    }
}
