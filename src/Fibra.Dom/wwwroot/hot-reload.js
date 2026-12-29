// Starts what changes the code of the running app, for tools that don't have .NET do that. Only Rider makes the app load this.

/**
 * .NET 11 starts its agent when the tool answers a request that Rider doesn't know yet. Without the agent, Rider's script on
 * the page drops the changes. It looks for the agent where Blazor had it before.
 */
export async function startAgent(runtime) {
  try {
    const assembly = await runtime.getAssemblyExports("Microsoft.DotNet.HotReload.WebAssembly.Browser");
    const agent = assembly.Microsoft.DotNet.HotReload.WebAssembly.Browser.WebAssemblyHotReload;
    await agent.InitializeAsync(document.baseURI);
    globalThis.Blazor ??= {
      _internal: {
        applyHotReloadDeltas: (deltas, loggingLevel) => JSON.parse(agent.ApplyHotReloadDeltas(JSON.stringify(deltas), loggingLevel) || "[]"),
        getApplyUpdateCapabilities: () => agent.GetApplyUpdateCapabilities() ?? "",
      },
    };
  } catch (error) {
    console.debug("Fibra: hot reload isn't available.", error);
  }
}
