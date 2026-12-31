export function mount(element, props, host) {
  const map = createMap(element, props.place); // of the library
  map.onclick = e => host.send("click", { x: e.x, y: e.y });
  return {
    update(props) { map.show(props.place); },
    unmount() { map.destroy(); },
    commands: { zoomIn() { map.zoom++; } },
  };
}
