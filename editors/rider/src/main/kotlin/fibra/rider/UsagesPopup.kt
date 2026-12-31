package fibra.rider

import com.intellij.openapi.editor.Editor
import com.intellij.openapi.ui.popup.JBPopupFactory
import com.intellij.ui.ColoredListCellRenderer
import com.intellij.ui.SimpleTextAttributes
import javax.swing.JList

/** The usages at the caret, to go to one. */
internal object UsagesPopup {
    fun show(editor: Editor, symbol: String, usages: List<FoundUsage>) {
        usages.singleOrNull()?.let { return it.usage.navigate(true) }
        JBPopupFactory.getInstance().createPopupChooserBuilder(usages)
            .setTitle("${usages.size} Usages of $symbol")
            .setRenderer(Row())
            .setNamerForFiltering { found -> found.place + found.line.joinToString("") { it.text } }
            .setItemChosenCallback { it.usage.navigate(true) }
            .createPopup().showInBestPositionFor(editor)
    }

    private val FoundUsage.place get() = "${usage.file?.name}:${usage.line + 1}  "

    private class Row : ColoredListCellRenderer<FoundUsage>() {
        override fun customizeCellRenderer(list: JList<out FoundUsage>, found: FoundUsage, index: Int, selected: Boolean, hasFocus: Boolean) {
            icon = found.usage.file?.fileType?.icon
            append(found.place, SimpleTextAttributes.GRAYED_ATTRIBUTES)
            for (part in found.line) append(part.text, if (part.isReference) SimpleTextAttributes.REGULAR_BOLD_ATTRIBUTES else SimpleTextAttributes.REGULAR_ATTRIBUTES)
        }
    }
}
