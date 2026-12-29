using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Fibra.Browser;

namespace Fibra;

/// <summary>Runs the modules of JsComponent. The other side is wwwroot/components.js.</summary>
[SupportedOSPlatform("browser")]
internal static partial class JsModuleHost
{
    public static async Task<IJsObject> ImportAsync(string address) => new JsHandle(await JsImport(address));

    public static async Task<IJsComponent> MountAsync(IJsObject module, IJsObject element, JsMessage props, Action<string, JsMessage> onEvent) =>
        new Component(await JsMount(JsHandle.ToNative(module), JsHandle.ToNative(element), props.Json, [.. props.Bytes],
            (name, message) => onEvent(name, Read(message))));

    private sealed class Component(JSObject native) : IJsComponent
    {
        public void Update(JsMessage props) => JsUpdate(native, props.Json, [.. props.Bytes]);
        public async Task<JsMessage> CallAsync(string command, JsMessage arguments) =>
            Read(await JsCall(native, command, arguments.Json, [.. arguments.Bytes]));

        public void Unmount()
        {
            JsUnmount(native);
            native.Dispose();
        }
    }

    private static JsMessage Read(JSObject message)
    {
        using (message)
        {
            var bytes = new byte[message.GetPropertyAsInt32("length")][];
            for (var i = 0; i < bytes.Length; i++) bytes[i] = message.GetPropertyAsByteArray(i.ToString(CultureInfo.InvariantCulture))!;
            return new(message.GetPropertyAsString("json")!, bytes);
        }
    }

    [JSImport("importModule", "fibra-components")]
    private static partial Task<JSObject> JsImport(string address);

    [JSImport("mount", "fibra-components")]
    private static partial Task<JSObject> JsMount(JSObject module, JSObject element, string json, [JSMarshalAs<JSType.Array<JSType.Any>>] object[] bytes,
        [JSMarshalAs<JSType.Function<JSType.String, JSType.Object>>] Action<string, JSObject> onEvent);

    [JSImport("update", "fibra-components")]
    private static partial void JsUpdate(JSObject component, string json, [JSMarshalAs<JSType.Array<JSType.Any>>] object[] bytes);

    [JSImport("call", "fibra-components")]
    private static partial Task<JSObject> JsCall(JSObject component, string command, string json, [JSMarshalAs<JSType.Array<JSType.Any>>] object[] bytes);

    [JSImport("unmount", "fibra-components")]
    private static partial void JsUnmount(JSObject component);
}
