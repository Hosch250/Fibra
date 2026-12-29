// The JavaScript side of JsComponent: runs modules, and converts what goes to them and back. See JsModuleHost.cs.

// A message is JSON with {"$bytes": index} in the place of each byte array, and the arrays themselves next to it.

function read(json, bytes) {
  return bytes.length === 0 ? JSON.parse(json) : JSON.parse(json, (_, value) => (value?.$bytes === undefined ? value : bytes[value.$bytes]));
}

/** The arrays are at indexes of a plain object, because .NET would copy a real array. */
function write(value) {
  const message = { length: 0 };
  // What JSON doesn't have, such as undefined or a function, is null.
  message.json = JSON.stringify(value, (_, item) => {
    const bytes = toBytes(item);
    if (!bytes) return item;
    message[message.length] = bytes;
    return { $bytes: message.length++ };
  }) ?? "null";
  return message;
}

function toBytes(value) {
  if (value instanceof ArrayBuffer) return new Uint8Array(value);
  return ArrayBuffer.isView(value) ? new Uint8Array(value.buffer, value.byteOffset, value.byteLength) : null;
}

export const componentImports = {
  importModule: address => import(new URL(address, document.baseURI)),

  async mount(module, element, json, bytes, onEvent) {
    if (typeof module.mount !== "function") throw new Error("A module for a JsComponent must export a function called mount.");
    const host = { send: (name, data) => onEvent(name, write(data)) };
    // In an object of its own, because .NET has one reference per object, and a module can return the same one twice.
    return { component: (await module.mount(element, read(json, bytes), host)) ?? {} };
  },
  update: ({ component }, json, bytes) => { component.update?.(read(json, bytes)); },
  async call({ component }, name, json, bytes) {
    if (typeof component.commands?.[name] !== "function") throw new Error(`The module of this JsComponent has no command "${name}".`);
    return write(await component.commands[name](...read(json, bytes)));
  },
  unmount: ({ component }) => { component.unmount?.(); },
};
