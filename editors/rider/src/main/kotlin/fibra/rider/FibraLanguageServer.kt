package fibra.rider

import com.intellij.openapi.editor.Document
import com.intellij.openapi.fileEditor.FileDocumentManager
import com.intellij.openapi.project.Project
import com.intellij.platform.lsp.api.LspClient
import com.intellij.platform.lsp.api.LspClientManager
import com.intellij.platform.lsp.api.LspServerState
import org.eclipse.lsp4j.Location
import org.eclipse.lsp4j.Position
import org.eclipse.lsp4j.TextDocumentIdentifier
import org.eclipse.lsp4j.TextDocumentPositionParams
import org.eclipse.lsp4j.jsonrpc.services.JsonRequest
import org.eclipse.lsp4j.services.LanguageServer
import java.util.concurrent.CompletableFuture

/** The protocol, and the requests that aren't in it. */
internal interface FibraLanguageServer : LanguageServer {
    /** What to insert after the ">" that was just typed. */
    @JsonRequest("fibra/closeTag")
    fun closeTag(params: TextDocumentPositionParams): CompletableFuture<String?>

    /** All uses of a symbol in a .cs file. Null when only .cs files have them. */
    @JsonRequest("fibra/references")
    fun references(params: AllReferencesParams): CompletableFuture<AllReferences?>
}

/** @property unsaved Nothing, because the files are saved before this. */
internal class AllReferencesParams(val textDocument: TextDocumentIdentifier, val position: Position, val unsaved: List<Any> = emptyList())
internal class AllReferences(val symbol: String, val references: List<Reference>)
internal class Reference(val location: Location, val line: List<CodePart>)
internal class CodePart(val text: String, val isReference: Boolean)

internal fun runningClient(project: Project): LspClient? =
    LspClientManager.getInstance(project).getClients(FibraIntegrationProvider::class.java).firstOrNull { it.state == LspServerState.Running }

internal fun LspClient.paramsAt(document: Document, offset: Int): TextDocumentPositionParams? {
    val file = FileDocumentManager.getInstance().getFile(document) ?: return null
    val line = document.getLineNumber(offset)
    return TextDocumentPositionParams(getDocumentIdentifier(file), Position(line, offset - document.getLineStartOffset(line)))
}
