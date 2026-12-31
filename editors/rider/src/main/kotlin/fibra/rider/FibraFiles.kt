package fibra.rider

import com.intellij.openapi.application.PathManager
import com.intellij.openapi.util.IconLoader
import com.intellij.openapi.vfs.VirtualFile
import java.nio.file.Path

/** What the plugin brings along, and the files it is for. */
internal object FibraFiles {
    val icon = IconLoader.getIcon("/icons/fibra.svg", FibraFiles::class.java)

    /** Has the plugin's JAR in "lib". Asking Rider for the plugin itself takes internal API, which JetBrains Marketplace refuses. */
    private val folder: Path get() = checkNotNull(PathManager.getJarForClass(FibraFiles::class.java)).parent.parent
    val server: Path get() = folder.resolve("server/Fibra.LanguageServer.dll")
    val textMateBundle: Path get() = folder.resolve("textmate")

    fun isCsxm(file: VirtualFile?) = file?.extension.equals("csxm", ignoreCase = true)

    /** A CSS file whose classes and animations are constants in C#. Rider keeps its own support for them. */
    fun isStyles(file: VirtualFile?) = file?.name.orEmpty().endsWith(".module.css", ignoreCase = true)

    fun isCSharp(file: VirtualFile?) = file?.extension.equals("cs", ignoreCase = true)
}
