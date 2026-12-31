package fibra.rider

import com.intellij.openapi.actionSystem.ActionManager
import com.intellij.openapi.actionSystem.AnAction
import com.intellij.openapi.actionSystem.AnActionEvent
import com.intellij.openapi.actionSystem.AnActionWrapper
import com.intellij.openapi.actionSystem.CommonDataKeys
import com.intellij.openapi.actionSystem.IdeActions
import com.intellij.openapi.command.WriteCommandAction
import com.intellij.openapi.editor.Document
import com.intellij.openapi.editor.Editor
import com.intellij.openapi.fileEditor.FileDocumentManager
import com.intellij.openapi.project.Project
import com.intellij.openapi.ui.Messages
import com.intellij.openapi.util.TextRange
import com.intellij.platform.ide.progress.runWithModalProgressBlocking
import com.intellij.platform.lsp.api.LspClient
import com.intellij.platform.lsp.util.applyTextEdits
import com.intellij.platform.lsp.util.getRangeInDocument
import org.eclipse.lsp4j.PrepareRenameParams
import org.eclipse.lsp4j.RenameParams
import org.eclipse.lsp4j.WorkspaceEdit

/**
 * Renames that start in a .cs or .module.css file, and change .csxm files too. The language server is asked first, and says no
 * when it's a name of a .cs file that no .csxm or CSS file has. Then Rider renames as always.
 *
 * Rider's own action asks no one else, so this goes around it, for the shortcut and for all menus.
 */
internal class RenameInAllFiles private constructor(rider: AnAction) : AnActionWrapper(rider) {
    override fun actionPerformed(e: AnActionEvent) {
        val project = e.project
        val editor = e.getData(CommonDataKeys.EDITOR)
        val name = if (project != null && editor != null) findName(project, editor) else null
        if (name == null) return super.actionPerformed(e)
        val old = name.document.getText(name.range)
        val new = Messages.showInputDialog(project, "Rename '$old' in ${name.files} files to:", "Rename", null, old, null) ?: return
        if (new != old) rename(name, new)
    }

    private class Name(val client: LspClient, val document: Document, val range: TextRange, val params: PrepareRenameParams, val files: String)

    /** Null when it's Rider's to rename. */
    private fun findName(project: Project, editor: Editor): Name? {
        val file = FileDocumentManager.getInstance().getFile(editor.document)
        val files = if (FibraFiles.isCSharp(file)) ".cs and .csxm" else if (FibraFiles.isStyles(file)) ".css and .csxm" else return null
        val client = runningClient(project) ?: return null
        val params = client.paramsAt(editor.document, editor.caretModel.offset)?.let { PrepareRenameParams(it.textDocument, it.position) } ?: return null
        val found = askAboutName(project, editor) { server, _ -> server.textDocumentService.prepareRename(params) }
        return found?.second?.range?.let { getRangeInDocument(editor.document, it) }?.let { Name(client, editor.document, it, params, files) }
    }

    private fun rename(name: Name, new: String) {
        val params = RenameParams(name.params.textDocument, name.params.position, new)
        // The server itself tells the user when the name can't be used.
        val edit = runWithModalProgressBlocking(name.client.project, "Renaming") { name.client.sendRequest { it.textDocumentService.rename(params) } } ?: return
        name.client.apply(edit)
    }

    /** As one step, so that one undo brings back all files. */
    private fun LspClient.apply(edit: WorkspaceEdit) {
        val documents = edit.changes.mapNotNull { (uri, edits) ->
            descriptor.findFileByUri(uri)?.let(FileDocumentManager.getInstance()::getDocument)?.let { it to edits }
        }
        WriteCommandAction.writeCommandAction(project).withName("Rename").withGlobalUndo().run<RuntimeException> {
            for ((document, edits) in documents) applyTextEdits(document, edits)
        }
        save(documents.map { it.first })
    }

    companion object {
        /** Not when Rider starts, because it replaces the action itself when it opens the first solution. */
        fun install() {
            val actions = ActionManager.getInstance()
            val rename = actions.getAction(IdeActions.ACTION_RENAME)
            if (rename !is RenameInAllFiles) actions.replaceAction(IdeActions.ACTION_RENAME, RenameInAllFiles(rename))
        }
    }
}
