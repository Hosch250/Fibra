package fibra.rider

import com.intellij.openapi.editor.Document
import com.intellij.openapi.editor.Editor
import com.intellij.openapi.fileEditor.FileDocumentManager
import com.intellij.openapi.project.Project
import com.intellij.platform.ide.progress.runWithModalProgressBlocking
import com.intellij.platform.lsp.api.LspClient
import org.eclipse.lsp4j.DidChangeWatchedFilesParams
import org.eclipse.lsp4j.FileChangeType
import org.eclipse.lsp4j.FileEvent
import org.eclipse.lsp4j.TextDocumentPositionParams
import org.eclipse.lsp4j.jsonrpc.ResponseErrorException
import org.eclipse.lsp4j.services.LanguageServer
import java.util.concurrent.CompletableFuture

/** Asks the language server about the name at the caret in a .cs file. Null when it's Rider's to answer. */
internal fun <T : Any> askAboutCSharp(project: Project, editor: Editor, ask: (LanguageServer, TextDocumentPositionParams) -> CompletableFuture<T?>): T? {
    if (!FibraFiles.isCSharp(FileDocumentManager.getInstance().getFile(editor.document))) return null
    val client = runningClient(project) ?: return null
    val at = client.paramsAt(editor.document, editor.caretModel.offset) ?: return null
    client.save(FileDocumentManager.getInstance().unsavedDocuments.toList())
    return try {
        runWithModalProgressBlocking(project, "Looking for uses in .csxm files") { client.sendRequest { ask(it, at) } }
    } catch (_: ResponseErrorException) {
        // A problem in the server shouldn't keep the user from what Rider can do.
        null
    }
}

/** The server reads .cs and CSS files from the disk. Rider would tell it later. */
internal fun LspClient.save(documents: List<Document>) {
    val files = FileDocumentManager.getInstance()
    val changed = documents.mapNotNull { document ->
        files.getFile(document)?.takeUnless(FibraFiles::isCsxm)?.also { files.saveDocument(document) }
    }
    if (changed.isEmpty()) return
    val events = changed.map { FileEvent(getDocumentIdentifier(it).uri, FileChangeType.Changed) }
    sendNotification { it.workspaceService.didChangeWatchedFiles(DidChangeWatchedFilesParams(events)) }
}
