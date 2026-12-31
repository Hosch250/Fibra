import { memo, useCallback, useState } from "react";
import { changeEveryTenth, createRows, remove, swap } from "./rows.js";

/** A long table whose rows are created, changed, moved and removed. */
export function RowsPage() {
  const [rows, setRows] = useState([]);
  const [selected, setSelected] = useState(0);
  const onSelect = useCallback(id => setSelected(id), []);
  const onRemove = useCallback(id => setRows(rows => remove(rows, id)), []);

  return (
    <>
      <button id="create" onClick={() => setRows(createRows(1_000))}>Create 1,000</button>
      <button id="create-many" onClick={() => setRows(createRows(10_000))}>Create 10,000</button>
      <button id="append" onClick={() => setRows([...rows, ...createRows(1_000)])}>Append 1,000</button>
      <button id="change" onClick={() => setRows(changeEveryTenth(rows))}>Change every tenth</button>
      <button id="swap" onClick={() => setRows(swap(rows))}>Swap two</button>
      <button id="clear" onClick={() => setRows([])}>Clear</button>
      <table>
        <tbody>{rows.map(row => <RowView key={row.id} row={row} isSelected={row.id === selected} onSelect={onSelect} onRemove={onRemove}/>)}</tbody>
      </table>
    </>
  );
}

const RowView = memo(({ row, isSelected, onSelect, onRemove }) => (
  <tr className={isSelected ? "selected" : null}>
    <td>{row.id}</td>
    <td><a onClick={() => onSelect(row.id)}>{row.label}</a></td>
    <td><button onClick={() => onRemove(row.id)}>Remove</button></td>
  </tr>
));
