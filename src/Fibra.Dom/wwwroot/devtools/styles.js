export const styles = new CSSStyleSheet();
styles.replaceSync(`
:host { all: initial; }
* { box-sizing: border-box; }
[hidden] { display: none !important; }
button { font: inherit; color: inherit; border: 0; background: none; cursor: pointer; }
:focus-visible { outline: 2px solid #7ab0f5; outline-offset: -2px; }

.open, .panel, .outline, .highlight { position: fixed; z-index: 2147483647; font: 13px/1.5 system-ui, sans-serif; }
.open { right: 12px; bottom: 12px; padding: 3px 10px; border-radius: 6px; background: #24272e; color: #dfe2e7; opacity: .75; }
.open:hover, .open:focus-visible { opacity: 1; }

.panel { inset: auto 0 0; display: grid; grid-template: auto minmax(0, 1fr) / minmax(0, 2fr) minmax(0, 3fr);
  background: #1b1d22; color: #dfe2e7; border-top: 1px solid #0b0c0e; color-scheme: dark; }
.grip { position: absolute; inset: -4px 0 auto; height: 8px; cursor: ns-resize; touch-action: none; }
header { grid-column: 1 / -1; display: flex; flex-wrap: wrap; align-items: center; gap: 4px; padding: 4px 10px; background: #24272e; }
header b { margin-right: 10px; }
header i { flex: 1; }
header button { padding: 4px 10px; border-radius: 5px; color: #bcc2cc; }
select { font: inherit; padding: 3px 6px; border: 1px solid #5b6270; border-radius: 5px; background: #1b1d22; color: #bcc2cc; }
header button:hover { background: #333842; }
header button[aria-pressed=true] { background: #294a75; color: #fff; }

.list { overflow: auto; cursor: default; }
.tree, .left { border-right: 1px solid #353a44; }
.tree { font-family: ui-monospace, Consolas, monospace; }
.space { position: relative; }
.row { position: absolute; left: 0; right: 0; padding-right: 10px; display: flex; gap: 8px; align-items: center; white-space: nowrap; }
.row:hover { background: #282c34; }
.row[aria-selected=true] { background: #294a75; }
.tree .row { height: 22px; }
.tree .name { flex-shrink: 0; }
.row i { overflow: hidden; text-overflow: ellipsis; font-style: normal; color: #a5acb8; }
.row u { margin-left: auto; text-decoration: none; color: #a5acb8; }
.row.hot u { color: #ff9dbb; }
.tag { padding: 0 5px; border: 1px solid #5b6270; border-radius: 4px; color: #bcc2cc; font: 11px/15px system-ui, sans-serif; }

.left, .right { display: grid; grid-template-rows: auto minmax(0, 1fr); }
.left .list { grid-row: 2; }
.hint { margin: 0; padding: 10px 16px; color: #bcc2cc; }
.updates .row { height: 28px; padding-left: 12px; }
.updates .number { min-width: 24px; color: #a5acb8; }
.trigger { flex: 1; overflow: hidden; text-overflow: ellipsis; }
.time { text-align: right; font-variant-numeric: tabular-nums; }
.summary { padding: 0 16px; }
.summary h1 { margin-top: 10px; }
.summary p { margin: 4px 0 8px; color: #aeb4bf; }
.bars .row { height: 46px; padding: 3px 16px; display: grid; grid-template-columns: minmax(0, 14em) minmax(0, 1fr) 60px; gap: 0 10px; }
.bars .name { overflow: hidden; text-overflow: ellipsis; font-family: ui-monospace, Consolas, monospace; }
.bars small { grid-column: 1 / -1; margin: 0; overflow: hidden; text-overflow: ellipsis; }
.bars small .tag { margin-right: 6px; }
.bar { height: 10px; min-width: 2px; border-radius: 0 4px 4px 0; background: #e0698f; }
.bar.unneeded { background: none; border: 1px solid #a5acb8; }

.details { overflow: auto; padding: 10px 16px 18px; }
h1 { margin: 0; font: 600 16px ui-monospace, Consolas, monospace; }
.details > a, .details > button { padding: 0; color: #7ab0f5; text-decoration: underline; }
h2 { margin: 14px 0 4px; font-size: 13px; font-weight: 600; color: #aeb4bf; }
.why, .tip { margin: 0; padding: 8px 12px; border-radius: 6px; list-style: none; overflow-wrap: anywhere; }
.why { background: #3b2530; }
.why p { margin: 0; font-family: ui-monospace, Consolas, monospace; }
.tip { margin-top: 6px; background: #2b3140; }
dl { display: grid; grid-template-columns: fit-content(40%) minmax(0, 1fr); gap: 3px 16px; margin: 0; font-family: ui-monospace, Consolas, monospace; }
dt { color: #c9a9f0; overflow-wrap: anywhere; }
dd { margin: 0; overflow-wrap: anywhere; }
small { margin-left: 8px; color: #a5acb8; font: 12px system-ui, sans-serif; }
dd input, dd textarea { font: inherit; padding: 0 4px; border: 1px solid #5b6270; border-radius: 4px; background: #131519; max-width: 100%; }
dd input:not([type]), dd textarea { field-sizing: content; min-width: 6em; }
dd input[type=checkbox] { margin: 0; vertical-align: -2px; }
dd select { padding: 0 2px; }
dd [aria-invalid=true] { border-color: #ff8f8f; }
.error { margin: 2px 0 4px; color: #ff8f8f; font: 13px/1.5 system-ui, sans-serif; }
.string { color: #a7d49b; }
.number { color: #f0c27b; }

.outline { pointer-events: none; border: 2px solid #1c6dd0; background: #1c6dd01a; }
.highlight { pointer-events: none; border: 2px solid #d6336c; }
.highlight span { background: #d6336c; }
.outline span { background: #1c6dd0; }
.outline span, .highlight span { position: absolute; left: -2px; bottom: 100%; padding: 0 6px; color: #fff; white-space: nowrap; }
.outline .inside, .highlight .inside { bottom: auto; top: 0; }

@media (max-width: 640px) {
  .panel { grid-template: auto minmax(0, 2fr) minmax(0, 3fr) / minmax(0, 1fr); }
  .tree, .left { border-right: 0; border-bottom: 1px solid #353a44; }
}
`);
