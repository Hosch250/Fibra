import { textOf } from "./details.js";
import { element } from "./element.js";
import { createList } from "./list.js";
import { throttle } from "./throttle.js";

const START = "Press Record, then use the app. Each update of the page is listed here, with what rendered for it.";
const WAIT = "Recording. Now use the app.";

/**
 * The tab with the recorded updates, and the renders of the selected one.
 * @param openComponent Shows a component in the other tab.
 */
export function createRenders({ ask, hover, openComponent }) {
  let updates = [], selected, renders = [], slowest = 0;
  const hint = element("p", { className: "hint" }, START);
  const summary = element("div", { className: "summary", role: "status" });
  const list = createList({ name: "updates", label: "Updates of the page", role: "listbox", itemRole: "option", rowHeight: 28, row: updateRow, select });
  const bars = createList({
    name: "bars", label: "Components that rendered", role: "listbox", itemRole: "option", rowHeight: 46, row: renderRow, select: selectRender,
    open(item) { if (!item.isGone) openComponent(item); },
    hover: item => hover(item?.isGone ? null : item),
  });

  const refresh = throttle(() => {
    const news = ask("DescribeUpdates", updates[0]?.number ?? 0);
    if (!news) return;
    updates = [...news.updates.reverse(), ...updates].filter(update => update.number >= news.first);
    if (updates.length) hint.hidden = true;
    showUpdates({ added: news.updates.length });
  });

  const showUpdates = options => list.show(updates, updates.findIndex(update => update.number === selected?.number), options);

  function select(update) {
    selected = update;
    renders = ask("DescribeRenders", update.number) ?? [];
    slowest = renders.reduce((most, item) => Math.max(most, item.time), 0);
    summary.replaceChildren(element("h1", {}, `Update ${update.number}`), element("p", {}, `${update.trigger}: ${countsOf(update)}`));
    bars.node.scrollTop = 0;
    selectRender(null);
    showUpdates({ scrolls: true });
  }

  function countsOf(update) {
    const unneeded = renders.filter(item => item.isUnneeded).length;
    return [`${update.count} ${update.count === 1 ? "component" : "components"}`, timeOf(update.time), ...(unneeded ? [`${unneeded} not needed`] : [])].join(", ");
  }

  function selectRender(item) {
    bars.show(renders, renders.indexOf(item), { scrolls: true });
  }

  function renderRow(item) {
    const bar = element("div", { className: item.isUnneeded ? "bar unneeded" : "bar" });
    // The browser's clock is coarse, so all can be 0.
    bar.style.width = `${slowest ? 100 * item.time / slowest : 0}%`;
    const cause = item.changes.map(textOf).join(" · ");
    return element("div", { title: item.isGone ? `${cause} It's gone from the page.` : cause },
      element("span", { className: "name" }, item.name, item.key && element("i", {}, ` key=${item.key}`), item.count > 1 ? ` ${item.count}×` : null),
      element("span", { className: "track" }, bar),
      element("span", { className: "time" }, timeOf(item.time)),
      element("small", {}, item.isUnneeded ? element("span", { className: "tag" }, "not needed") : null, cause));
  }

  function clear() {
    [updates, selected, renders] = [[], undefined, []];
    summary.replaceChildren();
    showUpdates();
    bars.show(renders, -1);
  }

  return {
    nodes: [element("div", { className: "left" }, hint, list.node), element("div", { className: "right" }, summary, bars.node)],
    show: () => refresh.now(),
    update: () => refresh.soon(),
    /** @param isRunning Whether .NET records already, from the first render on. */
    record(isOn, { isRunning = false } = {}) {
      if (isOn) clear();
      if (!isRunning) ask("Record", isOn);
      refresh.now();
      [hint.hidden, hint.textContent] = [updates.length > 0, isOn ? WAIT : START];
      if (!isOn && !selected && updates.length) select(updates[0]);
    },
  };
}

const updateRow = update => element("div", { title: `${update.trigger}. Rendered: ${update.count}` },
  element("span", { className: "number" }, `${update.number}`),
  element("span", { className: "trigger" }, update.trigger),
  element("span", { className: "time" }, timeOf(update.time)));

const timeOf = ms => ms < 0.05 ? "<0.1 ms" : `${ms.toFixed(1)} ms`;
