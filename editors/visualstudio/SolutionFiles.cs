using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace Fibra.VisualStudio;

internal static class SolutionFiles
{
    /// <summary>Whether any project in the solution has them. Others don't need a server.</summary>
    public static bool HasCsxm()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        var solution = (IVsSolution)Package.GetGlobalService(typeof(SVsSolution));
        var any = Guid.Empty;
        if (ErrorHandler.Failed(solution.GetProjectEnum((uint)__VSENUMPROJFLAGS.EPF_LOADEDINSOLUTION, ref any, out var projects))) return false;
        var next = new IVsHierarchy[1];
        while (projects.Next(1, next, out var count) == VSConstants.S_OK && count == 1)
            if (next[0] is IVsProject4 project && ErrorHandler.Succeeded(project.ContainsFileEndingWith(".csxm", out var has)) && has != 0) return true;
        return false;
    }
}
