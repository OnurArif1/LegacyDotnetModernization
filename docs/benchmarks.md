# Benchmarks

Measured on 28 December 2026. In short: the modern application answered the product and order lists 1.6 to 2.6 times as
fast as the legacy one. Search improved only by 11 to 18 percent.

These numbers compare two complete applications, not two versions of .NET. See [Limits](#limits) before quoting them.

## Results

Each value is the median of five runs of five seconds. The first ten pages of each list were requested in turn, with 20
rows per page. Every response was checked, and none failed.

### One user

| Page | App | Requests/s | Median | p95 | Response size |
|---|---|---:|---:|---:|---:|
| Product list | Legacy | 159 | 4.8 ms | 10.1 ms | 8.9 kB |
| | Modern | 385 | 2.5 ms | 3.4 ms | 2.6 kB |
| Order list | Legacy | 154 | 5.9 ms | 9.0 ms | 12.1 kB |
| | Modern | 271 | 3.7 ms | 4.4 ms | 3.4 kB |
| Product search | Legacy | 31.8 | 31.3 ms | 34.2 ms | 7.9 kB |
| | Modern | 35.2 | 28.1 ms | 31.4 ms | 2.2 kB |

### 16 simultaneous users

| Page | App | Requests/s | Median | p95 | Response size |
|---|---|---:|---:|---:|---:|
| Product list | Legacy | 1,445 | 8.0 ms | 19.7 ms | 8.9 kB |
| | Modern | 3,727 | 4.0 ms | 5.5 ms | 2.6 kB |
| Order list | Legacy | 1,419 | 10.7 ms | 14.9 ms | 12.1 kB |
| | Modern | 2,279 | 6.6 ms | 9.5 ms | 3.4 kB |
| Product search | Legacy | 282 | 52.2 ms | 90.0 ms | 7.9 kB |
| | Modern | 332 | 46.5 ms | 78.4 ms | 2.2 kB |

All 60 runs are in [benchmark-results.csv](benchmark-results.csv).

## Pages far into the list

The main results only use the first ten pages. A second measurement jumped around 300 product pages and 1,250 order
pages. It was run twice: with the legacy application as it is, and with a temporary copy that sends the page position as
a parameter (`Skip(() => n)`). Requests per second with 16 users:

| List | Legacy | Modern | Legacy with parameters | Modern, same session |
|---|---:|---:|---:|---:|
| Products | 927 | 1,131 | 874 | 1,077 |
| Orders | 196 | 523 | 160 | 506 |

Two things stand out.

**Query plans.** EF6 writes the page position into the SQL text, so SQL Server compiled and kept a separate plan for
almost every page: 1,317 plans using about 188 MB. The modern application needed 18. With parameters, the legacy
application needed 18 as well, but it did **not** become faster. Most plans were already cached after the warm-up, so
this measurement shows the memory cost and not the cost of compiling.

**The order list.** The modern application is about 2.7 times as fast here because of the query that EF Core writes. It
picks the 20 orders first and then counts their items. EF6 counts items inside the paged query, so SQL Server also
counts them for every order it skips. On page 601 the execution plans show 12,020 counts for EF6 and 20 for EF Core.
Picking the page first in the legacy query should give the same benefit without a migration, but this was not measured.

Six runs with 16 users in the second session, three per application, reached only about half of the usual speed, probably
because something else was using the laptop. They are kept in the file and in the medians above, which makes the two
right-hand columns slightly too low.

Raw results: [as it is](benchmark-paging-original.csv) and [with parameters](benchmark-paging-parameterized.csv).

## Method

- **Applications:** both are Release builds. The legacy application ran in IIS Express with `debug="false"`, the modern
  one in Kestrel.
- **Data:** each application has its own database on the same SQL Server 2022 container. Both databases were rebuilt from
  the same script before the measurement, with 6,000 products, 25,000 orders and the same indexes.
- **Load:** k6 2.4.0 sent the same sequence of pages and search terms to both applications, as a signed-in user. Each
  virtual user sent its next request as soon as the previous one was answered.
- **Order:** every application and page was warmed up for five seconds first. The two applications took turns, and the
  order was swapped in every round.
- **Machine:** Intel Core Ultra 9 185H, 32 GB of memory, Windows 11 Pro, plugged in, with the Balanced power plan.

## Limits

- **The work is not identical.** The legacy application returns a finished HTML page. The API returns JSON, and the
  browser still has to turn it into a page. That browser time is not measured.
- **The web servers differ.** IIS Express is meant for development. The legacy application would run in full IIS in
  production, which was not measured.
- **Everything shared one laptop.** k6, SQL Server and the applications competed for the same processor, and there was no
  network in between.
- **Runs were short.** They say nothing about memory use or behaviour over hours.
- **Only reading was measured.** Creating and cancelling orders is covered by tests, not by benchmarks.

## Repeating it

Set up both applications as described in the [README](../README.md), and install k6 or put it in `.tools\k6`. The script
starts and stops both applications itself, so stop them first if they are running.

```powershell
.\scripts\build-legacy.ps1
.\scripts\publish-modern.ps1
.\scripts\benchmark.ps1
```

This **resets both databases** and overwrites `docs/benchmark-results.csv`. Use `-Output` to write to another file.

For the pages far into the list:

```powershell
.\scripts\benchmark.ps1 -Scenarios products-any-page, orders-any-page -Output docs\benchmark-paging-original.csv
```

For the version with parameters, copy the repository, change `Skip` and `Take` in the copy of `PagedList.cs` to
`Skip(() => skip).Take(() => pageSize)` with `using System.Data.Entity;`, build it, and pass its `StockOrders.Web`
folder as `-LegacyPath`.
