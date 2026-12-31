package fibra.rider.test

import com.intellij.openapi.actionSystem.IdeActions
import kotlinx.coroutines.delay

/** In .module.css files. */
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
