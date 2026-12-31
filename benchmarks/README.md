# Fibra and Blazor compared

The same small app in both: a long table, a form with 200 fields, and a deep tree. They share their data code, and the script checks that both pages have the same elements and text.

Run this from the root of the repo. It needs Node, and `npm ci` in `tests/browser` for Playwright:

```
dotnet publish benchmarks/FibraBench -o artifacts/benchmarks/Fibra
dotnet publish benchmarks/BlazorBench -o artifacts/benchmarks/Blazor
node benchmarks/run.mjs
```

- `node benchmarks/run.mjs swap` only measures the steps with "swap" in their name.
- `FIBRA_BROWSER=msedge` (or `chrome`) uses an installed browser.
- `ROUNDS=4` measures longer. The default takes about 80 seconds.
- `node benchmarks/profile.mjs swap` shows where the time of one step goes.

## What the numbers mean

- **Times** go from the click until the page has changed, as the median. The line at the end has the lowest and highest, and the time with layout. Differences under 10% are noise, so compare runs on the same computer, with nothing else running.
- **Both skip rows that haven't changed:** Fibra with `[Memo]`, and Blazor with `ShouldRender`.
- **Both are published as they are by default:** trimmed, and not compiled ahead of time (AOT).
- **Start** has no network in it, because the files come from the same computer. The download size tells what a slow connection adds.
- **Memory** is JavaScript's and .NET's together, without the browser's own for the elements.

## Results

Measured on 2026-12-31 with `ROUNDS=3`, .NET 11.0.1, Edge 159, Windows 11 and an Intel Core i7-13700F. Fibra is the state after 0.5.0 that this folder was added with.

| | Fibra | Blazor |
|---|---|---|
| Create 1,000 rows | 31.1 ms | 27.8 ms |
| Replace 1,000 rows | 30.8 ms | 31.6 ms |
| Append 1,000 rows to 1,000 | 25.9 ms | 29.5 ms |
| Change every tenth of 1,000 rows | 3.7 ms | 6.5 ms |
| Select one of 1,000 rows | 1.8 ms | 4.3 ms |
| Swap 2 of 1,000 rows | 3.0 ms | 4.1 ms |
| Remove one of 1,000 rows | 2.3 ms | 3.8 ms |
| Clear 1,000 rows | 6.0 ms | 5.0 ms |
| Create 10,000 rows | 250.0 ms | 472.6 ms |
| Type into one of 200 fields | 3.9 ms | 3.1 ms |
| Change one leaf of a tree of 2,047 | 0.6 ms | 1.8 ms |
| Change all 1,024 leaves of the tree | 13.2 ms | 17.9 ms |
| Download, compressed | 1.77 MB | 2.48 MB |
| Start, from this computer | 173 ms | 295 ms |
| Memory at the start | 36.7 MB | 43.8 MB |
| Memory after all steps with rows | 156.5 MB | 192.5 MB |
