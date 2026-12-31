package fibra.rider

import com.intellij.execution.configurations.GeneralCommandLine
import com.intellij.openapi.application.invokeLater
import com.intellij.openapi.project.Project
import com.intellij.openapi.vfs.VirtualFile
import com.intellij.platform.lsp.api.LspServerListener
import com.intellij.platform.lsp.api.ProjectWideLspClientDescriptor
import org.eclipse.lsp4j.InitializeResult

/** How to run the language server, and what to ask it. */
internal class FibraClientDescriptor(project: Project) : ProjectWideLspClientDescriptor(project, "Fibra") {
    override fun isSupportedFile(file: VirtualFile) = FibraFiles.isCsxm(file) || FibraFiles.isStyles(file)

    override fun getLanguageId(file: VirtualFile) = if (FibraFiles.isStyles(file)) "css" else "csxm"

    override fun createCommandLine(): GeneralCommandLine {
        val settings = FibraSettings.current
        return GeneralCommandLine(settings.dotnetPath.ifBlank { "dotnet" }, settings.serverPath.ifBlank { FibraFiles.server.toString() })
    }

    override val lsp4jServerClass = FibraLanguageServer::class.java

    override val lspCustomization = FibraCustomization()

    override val lspServerListener = object : LspServerListener {
        override fun serverInitialized(params: InitializeResult) = invokeLater {
            RenameInAllFiles.install()
            CSharpUsages.install()
        }
    }
}
