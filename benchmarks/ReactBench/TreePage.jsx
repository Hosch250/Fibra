import { useState } from "react";

const DEPTH = 10; // as in Shared/Tree.cs

/** A deep tree, where one leaf changes, or all of them. */
export function TreePage() {
  const [version, setVersion] = useState(0);
  return (
    <>
      <button id="change-all" onClick={() => setVersion(version + 1)}>Change all</button>
      <Branch depth={DEPTH} version={version}/>
    </>
  );
}

const Branch = ({ depth, version }) => depth === 0
  ? <Leaf version={version}/>
  : <div><Branch depth={depth - 1} version={version}/><Branch depth={depth - 1} version={version}/></div>;

function Leaf({ version }) {
  const [count, setCount] = useState(0);
  return <button className="leaf" onClick={() => setCount(count + 1)}>{count} {version}</button>;
}
