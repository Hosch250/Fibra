package fibra.rider.test

import com.intellij.openapi.actionSystem.IdeActions
import com.intellij.openapi.command.undo.UndoManager
import com.intellij.openapi.fileEditor.FileDocumentManager
import com.intellij.openapi.fileEditor.FileEditorManager
import com.intellij.openapi.ui.DialogWrapper
import fibra.rider.runningClient
import kotlinx.coroutines.delay
import java.awt.Component
import java.awt.Container
import java.awt.Window
import javax.swing.JLabel
import javax.swing.JTextField
import javax.swing.Timer
import javax.swing.text.JTextComponent

/** Renames that start in a .cs file. They save it, so the tests bring it back. The first test only works before a .csxm file is open. */
internal val csharpRenameTests = mapOf<String, suspend TestEditor.() -> Unit>(
    "the language server starts with a .cs file" to {
        show("Todos.cs")
        until("the language server", 60) { runningClient(project) != null }
    },
    "a rename in a .cs file changes .csxm files too, and undoes as one" to {
        open("TodoItem.csxm")
        val markup = document
        check("todo.Text" in text) { text }
        show("Todos.cs")
        val original = text
        moveTo("string Te|xt")
        answerWith("Body")
        act(IdeActions.ACTION_RENAME)
        until("the .cs file") { "string Body" in text }
        check("todo.Body" in markup.text && "todo.Text" !in markup.text) { markup.text }
        delay(3000)
        try {
            UndoManager.getInstance(project).undo(FileEditorManager.getInstance(project).selectedEditor)
            expect(text, original)
            check("todo.Text" in markup.text) { markup.text }
        } finally {
            if (text != original) replace(0, text.length, original)
            FileDocumentManager.getInstance().saveAllDocuments()
        }
    },
    "Rider renames what no .csxm file has" to {
        open("TodoItem.csxm")
        show("Todos.cs")
        moveTo("class To|dos")
        var isOurs: Boolean? = null
        answer { isOurs = it.isOurs(); it.close(DialogWrapper.CANCEL_EXIT_CODE) }
        act(IdeActions.ACTION_RENAME)
        until("a dialog") { isOurs != null }
        expect(isOurs, false)
    },
)

/** The dialog keeps the test from going on, so this has to be there before it. */
internal fun answerWith(name: String) = answer { dialog ->
    check(dialog.isOurs()) { "Rider asked for the name." }
    dialog.contentPane.all().filterIsInstance<JTextField>().first().text = name
    dialog.close(DialogWrapper.OK_EXIT_CODE)
}

private fun answer(act: (DialogWrapper) -> Unit): Timer = Timer(100) { event ->
    val dialog = Window.getWindows().filter { it.isShowing }.firstNotNullOfOrNull { window ->
        (window as? Container)?.all()?.firstNotNullOfOrNull { DialogWrapper.findInstance(it) }?.takeIf { it.title == "Rename" }
    } ?: return@Timer
    (event.source as Timer).stop()
    act(dialog)
}.apply { start() }

/** Both have the same title. */
private fun DialogWrapper.isOurs() = contentPane.all().any { it is JTextComponent && ".csxm" in it.text || it is JLabel && ".csxm" in it.text.orEmpty() }

internal fun Container.all(): Sequence<Component> = sequenceOf<Component>(this) + components.asSequence().flatMap { if (it is Container) it.all() else sequenceOf(it) }
