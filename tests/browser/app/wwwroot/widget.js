// A module for the tests of JsComponent. It shows what it gets.
export async function mount(element, props, host) {
  window.isMounting = true;
  await window.mayMount; // a promise, when a test wants to hold it here
  if (props.name === "broken") throw new Error("The widget is broken");
  const show = props => { element.querySelector("p").textContent = `${props.name} ${props.data?.constructor.name} ${props.data?.join(" ")}`; };
  element.innerHTML = "<p></p><button>Send</button>";
  element.querySelector("button").onclick = () => {
    host.send("sent", { text: "é", data: new Uint8Array([7, 8, 255]), missing: undefined });
    host.send("ignored");
  };
  show(props);
  window.widgets = (window.widgets ?? 0) + 1;
  return {
    update: show,
    unmount() {
      window.widgets--;
      window.wasOnPage = element.isConnected;
    },
    commands: {
      double: async bytes => new Uint8Array(bytes.map(byte => byte * 2)).buffer,
      fail() { throw new Error("The command failed"); },
    },
  };
}
