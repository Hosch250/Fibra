// Runs in the page. Times from an event until the page has changed and its layout is done.
export function installMeasuring() {
  const element = selector => document.querySelector(selector);

  // Most updates are done when the event returns. If not, each later change of the page is looked at.
  const until = (isDone, step) => new Promise((resolve, reject) => {
    if (isDone()) return resolve();
    setTimeout(() => reject(new Error(`This never ended: ${step}`)), 15_000);
    const observer = new MutationObserver(() => {
      if (!isDone()) return;
      observer.disconnect();
      resolve();
    });
    observer.observe(document, { subtree: true, childList: true, characterData: true, attributes: true });
  });

  window.measure = async ({ click, type, done }) => {
    const target = element(click ?? type);
    const isDone = new Function("before", `return ${done}`);
    const before = { text: target.textContent, first: element("td")?.textContent, output: element("output")?.textContent };
    const start = performance.now();
    if (click) target.click();
    else {
      target.value += "x";
      target.dispatchEvent(new InputEvent("input", { bubbles: true, data: "x", inputType: "insertText" }));
    }
    await until(() => isDone(before), done);
    const changed = performance.now();
    document.body.getBoundingClientRect();
    const end = performance.now();
    // Effects and what else was put off run now, so that they don't count for the next step.
    await new Promise(resolve => requestAnimationFrame(() => setTimeout(resolve, 20)));
    return { update: changed - start, total: end - start };
  };

  // The elements, classes and text, without the comments that Blazor needs, and the space between elements.
  window.describe = node => node.nodeType === Node.TEXT_NODE
    ? (node.data.trim() || !["app", "table"].includes(node.parentNode.id || node.parentNode.localName) ? node.data : "")
    : node.nodeType !== Node.ELEMENT_NODE ? ""
    : `<${node.localName}${node.className ? ` ${node.className}` : ""}${node.value ? ` ${node.value}` : ""}>${[...node.childNodes].map(window.describe).join("")}</>`;
}
