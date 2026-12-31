package fibra.rider

import com.intellij.openapi.application.ApplicationManager
import com.intellij.openapi.project.DumbService
import com.intellij.openapi.project.Project
import com.intellij.openapi.util.Computable
import com.intellij.openapi.vfs.VirtualFile
import com.intellij.platform.lsp.api.LspClient
import com.intellij.platform.lsp.api.LspClientManager
import com.intellij.platform.lsp.api.LspIntegrationProvider
import com.intellij.platform.lsp.api.LspIntegrationProvider.LspClientStarter
import com.intellij.platform.lsp.api.lsWidget.LspClientWidgetItem
import com.intellij.psi.search.FilenameIndex

/** Starts the language server with the first .csxm file, or .cs or .module.css file next to those, and shows it in the status bar. */
internal class FibraIntegrationProvider : LspIntegrationProvider {
    override fun fileOpened(project: Project, file: VirtualFile, clientStarter: LspClientStarter) {
        val needsServer = FibraFiles.isCsxm(file) || (FibraFiles.isCSharp(file) || FibraFiles.isStyles(file)) && hasCsxm(project)
        if (needsServer) clientStarter.ensureClientStarted(FibraClientDescriptor(project))
    }

    /** A rename in these files needs the server (see RenameInAllFiles), and it takes a while to load the projects. */
    private fun hasCsxm(project: Project): Boolean {
        val dumb = DumbService.getInstance(project)
        if (!dumb.isDumb) return ApplicationManager.getApplication().runReadAction(Computable { FilenameIndex.getAllFilesByExt(project, "csxm").isNotEmpty() })
        // Asks for the open files again.
        dumb.runWhenSmart { LspClientManager.getInstance(project).startClientsIfNeeded(FibraIntegrationProvider::class.java) }
        return false
    }

    override fun createWidgetItem(lspClient: LspClient, currentFile: VirtualFile?) =
        LspClientWidgetItem(lspClient, currentFile, FibraFiles.icon, FibraConfigurable::class.java)
}
