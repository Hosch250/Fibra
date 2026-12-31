// What is measured: "steps" are timed, "prepare" isn't. "done" is JavaScript that tells when the page shows the result.
const rows = "document.getElementsByTagName('tr').length";
const clear = { click: "#clear", done: `${rows} === 0` };
const create = { click: "#create", done: `${rows} === 1000` };

export const scenarios = [
  { name: "Create 1,000 rows", page: "rows", prepare: [clear], step: create },
  { name: "Replace 1,000 rows", page: "rows", prepare: [clear, create], step: { click: "#create", done: `${rows} === 1000 && document.querySelector('td').textContent !== before.first` } },
  { name: "Append 1,000 rows to 1,000", page: "rows", prepare: [clear, create], step: { click: "#append", done: `${rows} === 2000` } },
  { name: "Change every tenth of 1,000 rows", page: "rows", prepare: [clear, create], step: { click: "#change", done: "document.querySelector('tr:nth-child(991) a').textContent.endsWith('!')" } },
  { name: "Select one of 1,000 rows", page: "rows", prepare: [clear, create], step: { click: "tr:nth-child(5) a", done: "document.querySelector('tr:nth-child(5)').className === 'selected'" } },
  { name: "Swap 2 of 1,000 rows", page: "rows", prepare: [clear, create], step: { click: "#swap", done: "document.querySelector('tr:nth-child(999) a').textContent === document.swapped" }, before: "document.swapped = document.querySelector('tr:nth-child(2) a').textContent" },
  { name: "Remove one of 1,000 rows", page: "rows", prepare: [clear, create], step: { click: "tr:nth-child(5) button", done: `${rows} === 999` } },
  { name: "Clear 1,000 rows", page: "rows", prepare: [clear, create], step: clear },
  { name: "Create 10,000 rows", page: "rows", slow: true, prepare: [clear], step: { click: "#create-many", done: `${rows} === 10000` } },
  { name: "Type into one of 200 fields", page: "form", prepare: [], step: { type: "label:nth-of-type(100) input", done: "document.querySelector('output').textContent !== before.output" } },
  { name: "Change one leaf of a tree of 2,047", page: "tree", prepare: [], step: { click: ".leaf", done: "document.querySelector('.leaf').textContent !== before.text" } },
  { name: "Change all 1,024 leaves of the tree", page: "tree", prepare: [], step: { click: "#change-all", done: "[...document.getElementsByClassName('leaf')].at(-1).textContent !== document.lastLeaf" }, before: "document.lastLeaf = [...document.getElementsByClassName('leaf')].at(-1).textContent" },
];
