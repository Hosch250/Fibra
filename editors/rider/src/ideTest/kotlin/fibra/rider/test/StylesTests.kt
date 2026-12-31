package fibra.rider.test

import com.intellij.openapi.actionSystem.IdeActions
import com.intellij.openapi.fileEditor.FileDocumentManager
import kotlinx.coroutines.delay

/** In .module.css files. A rename saves the files, so the test brings them back. */
internal val stylesTests = mapOf<String, suspend TestEditor.() -> Unit>(
    "errors in a CSS file show while typing" to {
        open("TodoItem.csxm")
        show("TodoItem.module.css")
        delay(2000)
        expect(problems().map { it.description }, emptyList())
        editor.caretModel.moveToOffset(text.length)
        type("\n.a-b {} .aB {}")
        until("the error") { problems().any { "already has the constant" in it.description.orEmpty() } }
        expect(problems().size, 1)
    },
    "a class renamed in the CSS file changes its constant" to {
        open("TodoItem.csxm")
        val markup = document
        show("TodoItem.module.css")
        val (styles, original, originalMarkup) = Triple(document, text, markup.text)
        moveTo("&.is-d|one")
        answerWith("is-finished")
        act(IdeActions.ACTION_RENAME)
        try {
            until("the constant") { "TodoItemStyles.IsFinished" in markup.text }
            check("&.is-finished span" in styles.text) { styles.text }
        } finally {
            replace(0, styles.textLength, original)
            show("TodoItem.csxm")
            replace(0, markup.textLength, originalMarkup)
            FileDocumentManager.getInstance().saveAllDocuments()
        }
    },
    // The server has nothing to say about it.
    "Rider still formats CSS files" to {
        open("TodoItem.csxm")
        show("TodoItem.module.css")
        val original = text
        replace(0, text.length, original.replace("  gap:", "      gap:"))
        act(IdeActions.ACTION_EDITOR_REFORMAT)
        until("the formatted text") { "\n      gap:" !in text }
    },
)
