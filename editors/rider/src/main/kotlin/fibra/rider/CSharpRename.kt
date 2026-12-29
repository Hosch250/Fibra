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
import org.eclipse.lsp4j.DidChangeWatchedFilesParams
import org.eclipse.lsp4j.FileChangeType
import org.eclipse.lsp4j.FileEvent
import org.eclipse.lsp4j.PrepareRenameParams
import org.eclipse.lsp4j.RenameParams
import org.eclipse.lsp4j.WorkspaceEdit
import org.eclipse.lsp4j.jsonrpc.ResponseErrorException

/**
 * Renames that start in a .cs file, and change .csxm files too. The language server is asked first, and says no when no .csxm
 * or CSS file has the name. Then Rider renames as always.
 *
 * Rider's own action asks no one else, so this goes around it, for the shortcut and for all menus.
 */
internal class CSharpRename private constructor(rider: AnAction) : AnActionWrapper(rider) {
    override fun actionPerformed(e: AnActionEvent) {
        val project = e.project
        val editor = e.getData(CommonDataKeys.EDITOR)
        val name = if (project != null && editor != null) findName(project, editor) else null
        if (name == null) return super.actionPerformed(e)
        val old = name.document.getText(name.range)
        val new = Messages.showInputDialog(project, "Rename '$old' in .cs and .csxm files to:", "Rename", null, old, null) ?: return
        if (new != old) rename(name, new)
    }

    private class Name(val client: LspClient, val document: Document, val range: TextRange, val params: PrepareRenameParams)

    /** Null when it's Rider's to rename. */
    private fun findName(project: Project, editor: Editor): Name? {
        if (!FibraFiles.isCSharp(FileDocumentManager.getInstance().getFile(editor.document))) return null
        val client = runningClient(project) ?: return null
        val at = client.paramsAt(editor.document, editor.caretModel.offset) ?: return null
        val params = PrepareRenameParams(at.textDocument, at.position)
        client.save(FileDocumentManager.getInstance().unsavedDocuments.toList())
        val found = try {
            runWithModalProgressBlocking(project, "Looking for uses in .csxm files") { client.sendRequest { it.textDocumentService.prepareRename(params) } }
        } catch (_: ResponseErrorException) {
            // A problem in the server shouldn't keep the user from renaming.
            null
        }
        return found?.second?.range?.let { getRangeInDocument(editor.document, it) }?.let { Name(client, editor.document, it, params) }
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

    /** The server reads .cs and CSS files from the disk. Rider would tell it later. */
    private fun LspClient.save(documents: List<Document>) {
        val files = FileDocumentManager.getInstance()
        val changed = documents.mapNotNull { document ->
            files.getFile(document)?.takeUnless(FibraFiles::isCsxm)?.also { files.saveDocument(document) }
        }
        if (changed.isEmpty()) return
        val events = changed.map { FileEvent(getDocumentIdentifier(it).uri, FileChangeType.Changed) }
        sendNotification { it.workspaceService.didChangeWatchedFiles(DidChangeWatchedFilesParams(events)) }
    }

    companion object {
        /** Not when Rider starts, because it replaces the action itself when it opens the first solution. */
        fun install() {
            val actions = ActionManager.getInstance()
            val rename = actions.getAction(IdeActions.ACTION_RENAME)
            if (rename !is CSharpRename) actions.replaceAction(IdeActions.ACTION_RENAME, CSharpRename(rename))
        }
    }
}
