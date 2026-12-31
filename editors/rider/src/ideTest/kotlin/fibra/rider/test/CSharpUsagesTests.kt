package fibra.rider.test

import com.intellij.openapi.actionSystem.IdeActions
import com.intellij.openapi.fileEditor.FileEditorManager
import com.intellij.openapi.ui.popup.util.PopupUtil
import com.intellij.usages.UsageViewManager
import com.intellij.usages.rules.UsageInFile
import fibra.rider.FoundUsage
import java.awt.Window
import javax.swing.JList

/** Find Usages and Show Usages that start in a .cs file. */
internal val csharpUsagesTests = mapOf<String, suspend TestEditor.() -> Unit>(
    "Find Usages in a .cs file has the lines of .csxm files" to {
        val found = findUsages("record To|do(")
        check("TodoItem.csxm" in found && "Todos.cs" in found) { found }
        // Rider's own has generated code.
        check("#line" !in found) { found }
    },
    "Find Usages is Rider's when no .csxm file has any" to {
        val found = findUsages("Change(Todo To|do)")
        check(".csxm" !in found) { found }
    },
    "Show Usages in a .cs file goes to a .csxm file" to {
        open("TodoItem.csxm")
        show("Todos.cs")
        moveTo("string Te|xt")
        act("ShowUsages")
        until("the popup") { popup() != null }
        val list = popup()!!
        list.selectedIndex = (0..<list.model.size).first { (list.model.getElementAt(it) as FoundUsage).usage.file?.name == "TodoItem.csxm" }
        PopupUtil.getPopupContainerFor(list)!!.closeOk(null)
        until("the .csxm file") { FileEditorManager.getInstance(project).selectedEditor?.file?.name == "TodoItem.csxm" }
    },
)

private suspend fun TestEditor.findUsages(marked: String): String {
    open("TodoItem.csxm")
    show("Todos.cs")
    moveTo(marked)
    val before = UsageViewManager.getInstance(project).selectedUsageView
    act(IdeActions.ACTION_FIND_USAGES)
    val view = { UsageViewManager.getInstance(project).selectedUsageView?.takeIf { it != before } }
    until("the usages", 60) { view()?.let { !it.isSearchInProgress && it.usages.isNotEmpty() } == true }
    return view()!!.usages.joinToString("\n") { "${(it as? UsageInFile)?.file?.name}: ${it.presentation.plainText}" }
}

private fun popup(): JList<*>? = Window.getWindows().filter { it.isShowing }
    .firstNotNullOfOrNull { window -> window.all().filterIsInstance<JList<*>>().firstOrNull { it.model.size > 0 && it.model.getElementAt(0) is FoundUsage } }
