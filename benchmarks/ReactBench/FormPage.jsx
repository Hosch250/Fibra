import { useState } from "react";

const createFields = () => Array.from({ length: 200 }, (_, i) => `Value ${i + 1}`);
const countLetters = fields => fields.reduce((sum, field) => sum + field.length, 0);

/** One component with many fields, so each key renders all of them again. */
export function FormPage() {
  const [fields, setFields] = useState(createFields);
  return (
    <form>
      <output>{countLetters(fields)}</output>
      {fields.map((field, i) => (
        <label key={i}>Field {i + 1} <input value={field} onChange={e => setFields(fields.with(i, e.target.value))}/></label>
      ))}
    </form>
  );
}
