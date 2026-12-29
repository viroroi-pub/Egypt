# Khufu ramp simulation results

Selected Unity test runs from 26-28 December 2026. Each model links to its original CSV and TXT exports. These tests were collected during development. The archived [v1.0.19 release](https://doi.org/10.5281/zenodo.25731449) provides project context. Individual exports do not identify their generating commit.

**Read the tables by course count.** Times are working years under each run's own calendar and hauling assumptions. Feasible and Spurred use different calendars and payload rules. A direct ranking would require matched settings.

## 205 courses

| Run | Courses | Blocks | Min/year | Stone fixed | Stone adaptive | With fill fixed | With fill adaptive |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| [Integrated (IER)](IER/) | 205 | 2,286,729 | 187,200 | 16.555 | 19.765 | 16.597 | 19.832 |
| [Feasible](Feasible/) | 205 | 2,286,729 | 153,000 | 15.231 | 23.197 | 17.508 | 25.832 |
| [Spurred](Spurred/) | 205 | 2,286,729 | 144,000 | 17.344 | 17.344 | 19.342 | 19.342 |
| [ZigZag](ZigZag/) | 205 | 2,286,729 | 187,200 | 54.522 | 60.851 | 55.594 | 62.332 |
| [Lehner](Lehner/) | 205 | 2,286,729 | 187,200 | 49.950 | 63.452 | 59.790 | 76.468 |
## 100 courses

| Run | Courses | Blocks | Min/year | Stone fixed | Stone adaptive | With fill fixed | With fill adaptive |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| [Straight](Straight/) | 100 | 1,968,734 | 187,200 | 42.067 | 47.219 | 57.046 | 62.304 |
| [Spiral, one ramp](Spiral-1R/) | 100 | 1,968,734 | 187,200 | 42.067 | 48.351 | 43.275 | 49.879 |
| [Spiral, four ramps](Spiral-4R/) | 100 | 1,968,734 | 187,200 | 14.023 | 16.118 | 15.592 | 18.112 |
| [Dunham, four ramps](Dunham/) | 100 | 1,968,734 | 187,200 | 14.218 | 16.533 | 15.020 | 17.515 |
| [Houdin](Houdin/) | 100 | 1,968,734 | 187,200 | 42.067 | 46.454 | 45.333 | 49.560 |
## Partial tests

| Run | Courses | Blocks | Min/year | Stone fixed | Stone adaptive | With fill fixed | With fill adaptive |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| [Arnold](Arnold/) | 51 | 1,291,360 | 187,200 | 27.593 | 27.440 | n/a | n/a |
| [Stephen, earlier test](Stephen-44-A/) | 44 | 1,165,005 | 187,200 | 24.893 | 24.391 | n/a | n/a |
| [Stephen, later test](Stephen-44-B/) | 44 | 1,167,311 | 187,200 | 24.943 | 24.440 | n/a | n/a |

## How the totals were calculated

- **Stone** sums the fixed or adaptive minutes in each headway CSV and divides by working minutes per year. Course counts come from the exported rows, starting at zero. The two Stephen tests cover 44 courses despite the earlier filename.
- **With fill** includes the reported auxiliary costs. For Straight, Spiral and IER the final cumulative totals already include stone transport. For Feasible, Spurred, ZigZag and Lehner the auxiliary totals are added to stone time once. Removal schedules detail costs already included. The partial tests lack complete auxiliary timing.
- **Houdin** combines Straight rows 0-56, including its embankment, with Internal rows 57-99. The first 57 Internal rows have zero transported blocks.
- CSV files use semicolons. The ZigZag row file was renamed from `pyramid_row._zigzagcsv` to `pyramid_row_zigzag.csv` for readability. All exported file contents are unchanged.
