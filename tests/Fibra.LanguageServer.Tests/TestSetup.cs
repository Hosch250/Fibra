using System.Runtime.CompilerServices;
using Fibra.LanguageServer.Packages;

namespace Fibra.LanguageServer.Tests;

internal static class TestSetup
{
    /// <summary>Tests leave the user's folder alone.</summary>
    [ModuleInitializer]
    public static void UseTempFolder() => SourceFiles.Folder = Path.Combine(Path.GetTempPath(), "fibra-tests", "sources");
}
