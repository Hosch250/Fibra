# Fibra, React and Blazor compared

The same small app in each: a long table, a form with 200 fields, and a deep tree. Fibra and Blazor share their data code, and React has the same in JavaScript. The script checks that all pages have the same elements and text.

Run this from the root of the repo. It needs Node, and `npm ci` in `tests/browser` for Playwright:

```
dotnet publish benchmarks/FibraBench -o artifacts/benchmarks/Fibra
dotnet publish benchmarks/BlazorBench -o artifacts/benchmarks/Blazor
npm ci --prefix benchmarks/ReactBench
npm run build --prefix benchmarks/ReactBench
node benchmarks/run.mjs
```

- `node benchmarks/run.mjs swap` only measures the steps with "swap" in their name.
- `FIBRA_BROWSER=msedge` (or `chrome`) uses an installed browser.
- `ROUNDS=4` measures longer. The default takes about two minutes.
- `node benchmarks/profile.mjs swap` shows where the time of one step goes.

## What the numbers mean

- **Times** go from the click until the page has changed, as the median. The line at the end has the lowest and highest, and the time with layout. Differences under 10% are noise, so compare runs on the same computer, with nothing else running.
- **All skip rows that haven't changed:** Fibra with `[Memo]`, React with `memo`, and Blazor with `ShouldRender`.
- **All are published as they usually are:** Fibra and Blazor trimmed, and not compiled ahead of time (AOT). React in its production version, minified.
- **.NET gets faster while it runs,** because it compiles code that runs often. Typing takes 4 ms after a few keys, and 2 ms after 40.
- **Start** has no network in it, because the files come from the same computer. The download size tells what a slow connection adds.
- **Memory** is JavaScript's and, except in React, .NET's together, without the browser's own for the elements.

## Results

Measured on 2026-12-31 with `ROUNDS=3`, .NET 11.0.1, React 19.3.1, Edge 159, Windows 11 and an Intel Core i7-13700F. Fibra is the state after 0.5.0, with names sent once per commit.

| | Fibra | React | Blazor |
|---|---|---|---|
| Create 1,000 rows | 31.2 ms | 6.3 ms | 28.7 ms |
| Replace 1,000 rows | 29.4 ms | 10.1 ms | 33.2 ms |
| Append 1,000 rows to 1,000 | 25.2 ms | 5.0 ms | 30.7 ms |
| Change every tenth of 1,000 rows | 3.4 ms | 0.9 ms | 6.7 ms |
| Select one of 1,000 rows | 1.6 ms | 0.5 ms | 4.4 ms |
| Swap 2 of 1,000 rows | 2.5 ms | 4.2 ms | 4.1 ms |
| Remove one of 1,000 rows | 2.5 ms | 0.8 ms | 4.3 ms |
| Clear 1,000 rows | 5.9 ms | 3.9 ms | 6.1 ms |
| Create 10,000 rows | 210.7 ms | 153.8 ms | 469.8 ms |
| Type into one of 200 fields | 3.3 ms | 0.6 ms | 2.7 ms |
| Change one leaf of a tree of 2,047 | 0.5 ms | 0.4 ms | 1.3 ms |
| Change all 1,024 leaves of the tree | 13.4 ms | 2.4 ms | 18.8 ms |
| Download, compressed | 1.77 MB | 0.06 MB | 2.48 MB |
| Start, from this computer | 179 ms | 37 ms | 296 ms |
| Memory at the start | 36.7 MB | 2.0 MB | 43.8 MB |
| Memory after all steps with rows | 155.1 MB | 19.2 MB | 192.5 MB |

### Sending names once per commit

Fibra before and after this change, on the same day and computer. The two builds took turns, so this shows the difference better than comparing two runs of the table above. Each number is the median of 24 samples.

| | Before | After | |
|---|---|---|---|
| Create 1,000 rows | 30.3 ms | 27.0 ms | −11% |
| Replace 1,000 rows | 31.4 ms | 28.3 ms | −10% |
| Append 1,000 rows to 1,000 | 26.7 ms | 25.0 ms | −6% |
| Type into one of 200 fields | 4.4 ms | 3.5 ms | −20% |

- The change also stores each element's id on the element instead of in a `WeakMap`, and checks for the most common kinds of element first.
- Typing varies more than the others, so its number is less certain.
- The other steps didn't change by more than the noise. Creating 10,000 rows wasn't part of this comparison.
