// The same as Shared/Row.cs.
const adjectives = ["pretty", "large", "tall", "short", "clean", "helpful", "odd", "quaint", "cheap", "fancy"];
const colors = ["red", "yellow", "blue", "green", "pink", "brown", "purple", "white", "black", "orange"];
const nouns = ["table", "chair", "house", "desk", "car", "pony", "cookie", "burger", "pizza", "mouse"];

let nextId = 1;

export function createRows(count) {
  const rows = new Array(count);
  for (let i = 0; i < count; i++) {
    const id = nextId++;
    rows[i] = { id, label: `${adjectives[id * 7 % 10]} ${colors[Math.floor(id / 10) % 10]} ${nouns[id * 3 % 10]}` };
  }
  return rows;
}

export const changeEveryTenth = rows => rows.map((row, i) => i % 10 === 0 ? { ...row, label: `${row.label} !` } : row);

/** The second row and the second to last. */
export function swap(rows) {
  const changed = rows.slice();
  [changed[1], changed[changed.length - 2]] = [changed[changed.length - 2], changed[1]];
  return changed;
}

export const remove = (rows, id) => rows.filter(row => row.id !== id);
