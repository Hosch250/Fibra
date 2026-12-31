using System.Runtime.InteropServices;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using StreamJsonRpc;

namespace Fibra.VisualStudio;

/// <summary>
/// Visual Studio's C# support renames in .cs files, and doesn't know the .csxm files. But it tells the projects before and
/// after each rename, and they tell this, for which Fibra.pkgdef registers it. The server then renames in the other files.
/// </summary>
[Guid("0E2F9D55-6D0B-4C0B-8C39-6F2E3B1A7D42"), ComVisible(true)]
public sealed class CSharpRenames : IVsRefactorNotify
{
    /// <summary>The rename that the server has changes for. Each project with a changed file tells about the same one.</summary>
    private (string Symbol, string NewName)? _prepared;

    public int OnBeforeGlobalSymbolRenamed(IVsHierarchy pHier, uint itemid, uint cRQNames, string[] rglpszRQName, string lpszNewName, out Array? prgAdditionalCheckoutVSITEMIDs)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        prgAdditionalCheckoutVSITEMIDs = null;
        if (cRQNames != 1 || _prepared == (rglpszRQName[0], lpszNewName) || PathOf(pHier) is not { } project || !SolutionFiles.HasCsxm()) return VSConstants.S_OK;
        _prepared = null;
        // Visual Studio shows the message of an exception, and asks whether to rename in the .cs files anyway.
        if (!Client.IsReady)
        {
            Client.LoadAsync().FileAndForget("fibra/load");
            throw new InvalidOperationException("The .csxm files won't change, because the Fibra language server is still starting. To rename there too, try again in a moment.");
        }
        try
        {
            ThreadHelper.JoinableTaskFactory.Run("Fibra", async (progress, cancel) =>
            {
                progress.Report(new("Looking for uses in .csxm files", null, null, isCancelable: true));
                if (await Client.RenamingAsync(rglpszRQName[0], lpszNewName, project, cancel)) _prepared = (rglpszRQName[0], lpszNewName);
            }, TimeSpan.FromSeconds(1));
        }
        catch (OperationCanceledException) { throw new InvalidOperationException("The .csxm files won't change, because looking for uses in them was cancelled."); }
        catch (RemoteInvocationException error) { throw new InvalidOperationException(error.Message); }
        return VSConstants.S_OK;
    }

    public int OnGlobalSymbolRenamed(IVsHierarchy pHier, uint itemid, uint cRQNames, string[] rglpszRQName, string lpszNewName)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (cRQNames != 1 || _prepared != (rglpszRQName[0], lpszNewName)) return VSConstants.S_OK;
        _prepared = null;
        Client.RenamedAsync(lpszNewName).FileAndForget("fibra/renamed");
        return VSConstants.S_OK;
    }

    private static FibraLanguageClient Client => ((IComponentModel)Package.GetGlobalService(typeof(SComponentModel))).GetService<FibraLanguageClient>();

    private static string? PathOf(IVsHierarchy hierarchy)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        return hierarchy is IVsProject project && ErrorHandler.Succeeded(project.GetMkDocument(VSConstants.VSITEMID_ROOT, out var path)) ? path : null;
    }

    // Only renames matter here.
    public int OnBeforeReorderParams(IVsHierarchy pHier, uint itemid, string lpszRQName, uint cParamIndexes, uint[] rgParamIndexes, out Array? prgAdditionalCheckoutVSITEMIDs) => Ignore(out prgAdditionalCheckoutVSITEMIDs);
    public int OnReorderParams(IVsHierarchy pHier, uint itemid, string lpszRQName, uint cParamIndexes, uint[] rgParamIndexes) => VSConstants.S_OK;
    public int OnBeforeRemoveParams(IVsHierarchy pHier, uint itemid, string lpszRQName, uint cParamIndexes, uint[] rgParamIndexes, out Array? prgAdditionalCheckoutVSITEMIDs) => Ignore(out prgAdditionalCheckoutVSITEMIDs);
    public int OnRemoveParams(IVsHierarchy pHier, uint itemid, string lpszRQName, uint cParamIndexes, uint[] rgParamIndexes) => VSConstants.S_OK;
    public int OnBeforeAddParams(IVsHierarchy pHier, uint itemid, string lpszRQName, uint cParams, uint[] rgszParamIndexes, string[] rgszRQTypeNames, string[] rgszParamNames, out Array? prgAdditionalCheckoutVSITEMIDs) => Ignore(out prgAdditionalCheckoutVSITEMIDs);
    public int OnAddParams(IVsHierarchy pHier, uint itemid, string lpszRQName, uint cParams, uint[] rgszParamIndexes, string[] rgszRQTypeNames, string[] rgszParamNames) => VSConstants.S_OK;

    private static int Ignore(out Array? additional)
    {
        additional = null;
        return VSConstants.S_OK;
    }
}
