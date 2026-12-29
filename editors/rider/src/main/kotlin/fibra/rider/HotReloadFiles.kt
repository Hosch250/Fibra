package fibra.rider

import com.intellij.openapi.fileTypes.FileType
import com.intellij.openapi.fileTypes.FileTypeManager
import com.intellij.openapi.project.Project
import com.intellij.openapi.vfs.VirtualFile
import com.intellij.util.ThreeState
import com.jetbrains.rider.debugger.access.RiderEncWritingAccessProvider
import com.jetbrains.rider.debugger.dialogs.DotNetHotReloadFileTypeProvider
import org.jetbrains.plugins.textmate.TextMateFileType

// Rider applies the edits in a file to the running app when it knows both the type of the file and the file itself.

/** The type that .csxm files have in Rider. */
internal class CsxmHotReloadType : DotNetHotReloadFileTypeProvider {
    override val fileType: FileType get() = TextMateFileType.INSTANCE
}

/** Found by its name, so that the plugin also works without Rider's CSS plugin. That one accepts the files themselves. */
internal class CssHotReloadType : DotNetHotReloadFileTypeProvider {
    override val fileType: FileType get() = FileTypeManager.getInstance().getFileTypeByExtension("css")
}

internal class CsxmHotReloadFiles(project: Project) : RiderEncWritingAccessProvider(project) {
    override fun isSupportedFile(file: VirtualFile) = FibraFiles.isCsxm(file)

    /** Rider would lock the files while it debugs an app that can't be changed. */
    override fun isReadonly(file: VirtualFile) = ThreeState.UNSURE
}
