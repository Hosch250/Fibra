package fibra.rider

import com.intellij.openapi.project.Project
import com.intellij.openapi.vfs.VirtualFile
import com.intellij.xdebugger.XSourcePosition
import com.intellij.xdebugger.breakpoints.XBreakpointHandler
import com.intellij.xdebugger.breakpoints.XLineBreakpoint
import com.jetbrains.rider.debugger.DotNetDebugProcess
import com.jetbrains.rider.debugger.breakpoint.DotNetLineBreakpointProperties
import com.jetbrains.rider.debugger.breakpoint.DotNetLineBreakpointType
import com.jetbrains.rider.debugger.breakpoint.IDotNetSupportedBreakpointHandlerFactory
import org.jetbrains.concurrency.Promise
import org.jetbrains.concurrency.resolvedPromise

/**
 * Breakpoints in .csxm files. Rider asks its C# side where a breakpoint can go, which doesn't know these files.
 * So this takes every line, and the debugger moves the breakpoint to the next code when the app starts.
 */
internal class CsxmBreakpointType : DotNetLineBreakpointType("fibra-line", "Fibra Line Breakpoints") {
    override fun canPutAt(file: VirtualFile, line: Int, project: Project) = FibraFiles.isCsxm(file)

    override fun computeVariants(project: Project, sourcePosition: XSourcePosition): List<DotNetBreakpointVariant> = emptyList()

    override fun computeVariantsAsync(project: Project, position: XSourcePosition): Promise<List<XLineBreakpointVariant>> =
        resolvedPromise(emptyList())

    override fun isCreationOfDefaultBreakpointVariantAllowed() = true
}

/** Rider gives the debugger only the breakpoints of the types it has a handler for. */
internal class CsxmBreakpointHandlerFactory : IDotNetSupportedBreakpointHandlerFactory {
    override fun createHandler(debugProcess: DotNetDebugProcess): XBreakpointHandler<*> = CsxmBreakpointHandler(debugProcess)
}

private class CsxmBreakpointHandler(private val debugProcess: DotNetDebugProcess) :
    XBreakpointHandler<XLineBreakpoint<DotNetLineBreakpointProperties>>(CsxmBreakpointType::class.java) {

    override fun registerBreakpoint(breakpoint: XLineBreakpoint<DotNetLineBreakpointProperties>) =
        debugProcess.breakpointsManager.registerLineBreakpoint(breakpoint)

    override fun unregisterBreakpoint(breakpoint: XLineBreakpoint<DotNetLineBreakpointProperties>, temporary: Boolean) =
        debugProcess.breakpointsManager.unregisterLineBreakpoint(breakpoint)
}
