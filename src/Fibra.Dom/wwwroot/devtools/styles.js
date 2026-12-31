export const styles = new CSSStyleSheet();
styles.replaceSync(`
:host { all: initial; }
* { box-sizing: border-box; }
[hidden] { display: none !important; }
button { font: inherit; color: inherit; border: 0; background: none; cursor: pointer; }
:focus-visible { outline: 2px solid #7ab0f5; outline-offset: -2px; }

.open, .panel, .outline { position: fixed; z-index: 2147483647; font: 13px/1.5 system-ui, sans-serif; }
.open { right: 12px; bottom: 12px; padding: 3px 10px; border-radius: 6px; background: #24272e; color: #dfe2e7; opacity: .75; }
.open:hover, .open:focus-visible { opacity: 1; }

.panel { inset: auto 0 0; display: grid; grid-template: auto minmax(0, 1fr) / minmax(0, 2fr) minmax(0, 3fr);
  background: #1b1d22; color: #dfe2e7; border-top: 1px solid #0b0c0e; color-scheme: dark; }
.grip { position: absolute; inset: -4px 0 auto; height: 8px; cursor: ns-resize; touch-action: none; }
header { grid-column: 1 / -1; display: flex; align-items: center; gap: 4px; padding: 4px 10px; background: #24272e; }
header b { margin-right: auto; }
header button { padding: 4px 10px; border-radius: 5px; color: #bcc2cc; }
header button:hover { background: #333842; }
header button[aria-pressed=true] { background: #294a75; color: #fff; }

.tree { overflow: auto; border-right: 1px solid #353a44; font-family: ui-monospace, Consolas, monospace; cursor: default; }
.space { position: relative; }
.row { position: absolute; left: 0; right: 0; height: 22px; padding-right: 10px; display: flex; gap: 8px; align-items: center; white-space: nowrap; }
.row:hover { background: #282c34; }
.row[aria-selected=true] { background: #294a75; }
.row .name { flex-shrink: 0; }
.row i { overflow: hidden; text-overflow: ellipsis; font-style: normal; color: #a5acb8; }
.row u { margin-left: auto; text-decoration: none; color: #a5acb8; }
.row.hot u { color: #ff9dbb; }
.tag { padding: 0 5px; border: 1px solid #5b6270; border-radius: 4px; color: #bcc2cc; font: 11px/15px system-ui, sans-serif; }

.details { overflow: auto; padding: 10px 16px 18px; }
h1 { margin: 0; font: 600 16px ui-monospace, Consolas, monospace; }
h2 { margin: 14px 0 4px; font-size: 13px; font-weight: 600; color: #aeb4bf; }
.why, .tip { margin: 0; padding: 8px 12px; border-radius: 6px; list-style: none; overflow-wrap: anywhere; }
.why { background: #3b2530; }
.why p { margin: 0; font-family: ui-monospace, Consolas, monospace; }
.tip { margin-top: 6px; background: #2b3140; }
dl { display: grid; grid-template-columns: fit-content(40%) minmax(0, 1fr); gap: 3px 16px; margin: 0; font-family: ui-monospace, Consolas, monospace; }
dt { color: #c9a9f0; overflow-wrap: anywhere; }
dd { margin: 0; overflow-wrap: anywhere; }
small { margin-left: 8px; color: #a5acb8; font: 12px system-ui, sans-serif; }
.string { color: #a7d49b; }
.number { color: #f0c27b; }

.outline { pointer-events: none; border: 2px solid #1c6dd0; background: #1c6dd01a; }
.outline span { position: absolute; left: -2px; bottom: 100%; padding: 0 6px; background: #1c6dd0; color: #fff; white-space: nowrap; }
.outline span.inside { bottom: auto; top: 0; }

@media (max-width: 640px) {
  .panel { grid-template: auto minmax(0, 2fr) minmax(0, 3fr) / minmax(0, 1fr); }
  .tree { border-right: 0; border-bottom: 1px solid #353a44; }
}
`);
