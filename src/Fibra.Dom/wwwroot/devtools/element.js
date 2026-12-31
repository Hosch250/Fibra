/** Makes an element. Text is always set as text, because it comes from the app. */
export function element(tag, properties, ...children) {
  const node = document.createElement(tag);
  Object.assign(node, properties);
  node.append(...children.filter(child => child != null));
  return node;
}
