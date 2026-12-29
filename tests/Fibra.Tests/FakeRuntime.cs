namespace Fibra.Tests;

/// <summary>Each test overrides what it needs of the browser.</summary>
internal class FakeRuntime : IJsRuntime
{
    public virtual IJsObject CreateFormData(IJsObject form, IJsObject? submitter) => throw new NotSupportedException();
    public virtual Task<byte[]> ReadBytesAsync(IJsObject blob) => throw new NotSupportedException();
    public virtual IJsObject CreateBlob(byte[] content, string type) => throw new NotSupportedException();
    public virtual Task<IJsObject> ImportAsync(string address) => throw new NotSupportedException();
    public virtual Task<IJsComponent> MountAsync(IJsObject module, IJsObject element, JsMessage props, Action<string, JsMessage> onEvent) => throw new NotSupportedException();
    public virtual IJsObject Global(string name) => throw new NotSupportedException();
    public virtual Action Listen(IJsObject target, string eventType, Action<IJsObject> listener, ListenOptions options) => throw new NotSupportedException();
    public virtual Action RequestFrame(Action<double> callback) => throw new NotSupportedException();
    public virtual IJsObject New(string type, params object?[] arguments) => throw new NotSupportedException();
    public virtual Action Schedule(string function, Action callback, double milliseconds) => throw new NotSupportedException();
    public virtual IJsObject CreateObserver(string type, Action<IJsObject> callback, double threshold) => throw new NotSupportedException();
}
