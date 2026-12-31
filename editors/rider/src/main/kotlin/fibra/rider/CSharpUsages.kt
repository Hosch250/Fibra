package fibra.rider

import com.intellij.openapi.actionSystem.ActionManager
import com.intellij.openapi.actionSystem.AnAction
import com.intellij.openapi.actionSystem.AnActionEvent
import com.intellij.openapi.actionSystem.AnActionWrapper
import com.intellij.openapi.actionSystem.CommonDataKeys
import com.intellij.openapi.actionSystem.IdeActions
import com.intellij.openapi.editor.Editor
import com.intellij.openapi.fileEditor.FileDocumentManager
import com.intellij.openapi.project.Project
import com.intellij.platform.lsp.util.getRangeInDocument
import com.intellij.psi.PsiManager
import com.intellij.usageView.UsageInfo
import com.intellij.usages.UsageInfo2UsageAdapter
import com.intellij.usages.UsageTarget
import com.intellij.usages.UsageViewManager
import com.intellij.usages.UsageViewPresentation
import org.eclipse.lsp4j.Location

/** With its line of code. */
internal class FoundUsage(val usage: UsageInfo2UsageAdapter, val line: List<CodePart>)

/**
 * Find Usages and Show Usages in a .cs file. Rider only knows the generated code of .csxm files. When one has a use, the
 * list comes from the language server. Otherwise, Rider searches as always.
 */
internal class CSharpUsages private constructor(rider: AnAction, private val show: (Editor, String, List<FoundUsage>) -> Unit) : AnActionWrapper(rider) {
    override fun actionPerformed(e: AnActionEvent) {
        val project = e.project
        val editor = e.getData(CommonDataKeys.EDITOR)
        if (project == null || editor == null || !FibraFiles.isCSharp(FileDocumentManager.getInstance().getFile(editor.document))) return super.actionPerformed(e)
        val found = askAboutName(project, editor) { server, at -> (server as FibraLanguageServer).references(AllReferencesParams(at.textDocument, at.position)) }
            ?: return super.actionPerformed(e)
        show(editor, found.symbol, found.references.mapNotNull { reference -> usageAt(project, reference.location)?.let { FoundUsage(it, reference.line) } })
    }

    private fun usageAt(project: Project, location: Location): UsageInfo2UsageAdapter? {
        val file = runningClient(project)?.descriptor?.findFileByUri(location.uri) ?: return null
        val document = FileDocumentManager.getInstance().getDocument(file) ?: return null
        val range = getRangeInDocument(document, location.range) ?: return null
        val psiFile = PsiManager.getInstance(project).findFile(file) ?: return null
        return UsageInfo2UsageAdapter(UsageInfo(psiFile, range.startOffset, range.endOffset))
    }

    companion object {
        /** For the same reason at the same time as [RenameInAllFiles.install]. */
        fun install() {
            install(IdeActions.ACTION_FIND_USAGES) { editor, symbol, usages -> showInWindow(editor.project!!, symbol, usages.map { it.usage }) }
            install("ShowUsages", UsagesPopup::show)
        }

        private fun install(id: String, show: (Editor, String, List<FoundUsage>) -> Unit) {
            val actions = ActionManager.getInstance()
            val rider = actions.getAction(id)
            if (rider !is CSharpUsages) actions.replaceAction(id, CSharpUsages(rider, show))
        }

        private fun showInWindow(project: Project, symbol: String, usages: List<UsageInfo2UsageAdapter>) {
            val presentation = UsageViewPresentation().apply {
                tabText = symbol
                searchString = symbol
            }
            UsageViewManager.getInstance(project).showUsages(UsageTarget.EMPTY_ARRAY, usages.toTypedArray(), presentation)
        }
    }
}
