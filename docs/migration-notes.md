# Migration notes

What changed between `/legacy` and `/modern`, and why. Both applications have the same features, business rules and
database schema.

## Overview

| Area | Legacy | Modern | Why |
|---|---|---|---|
| Runtime | .NET Framework 4.8, Windows only | .NET 10 | Supported long term, runs on Linux and in containers |
| Web | ASP.NET MVC 5, Razor pages | ASP.NET Core Web API | Separates the user interface from the rules, so other clients can use the same API |
| User interface | jQuery, Bootstrap 3 | Vue 3, TypeScript, Vite, Pinia, Vue Router | Typed components instead of hand-written DOM updates |
| Data access | EF6, synchronous | EF Core, asynchronous | Parameterised paging and typed set-based updates |
| Sign-in | Forms authentication ticket | Cookie authentication | Same idea, with claims instead of a custom ticket string |
| Errors | HTML error pages | Problem details (RFC 9457) for every error | One format that clients can rely on |
| Dependencies | Created in controllers | Built-in dependency injection | Services can be replaced and configured in one place |
| Configuration | `Web.config` | `appsettings.json` and environment variables | Works the same locally, in CI and in containers |
| Tests | Smoke test script over HTTP | xUnit integration tests on a real SQL Server | Rules are checked on every change |

## What stayed the same on purpose

- **The database schema.** The modern application maps the existing tables, so a real migration could run both
  applications side by side and move users step by step. There are no EF migrations; the scripts in `/database` own the
  schema.
- **The stock rule.** Checking and reducing stock is one conditional `UPDATE` inside the order's transaction. A separate
  check before the update would let simultaneous orders oversell. Products are always locked in id order to avoid
  deadlocks. The legacy application uses raw SQL for this, the modern one uses `ExecuteUpdateAsync`.
- **Optimistic concurrency on products.** Editing a product fails if it changed after the form was opened. Orders change
  the row version too, so an old form cannot overwrite a newer stock level.
- **Simple structure.** Controllers, services and a `DbContext`. There is no repository layer, CQRS or messaging,
  because an application of this size does not need them.

## Things that needed attention

### Passwords

The legacy application stores PBKDF2-SHA1 hashes with 1,000 iterations, written by `System.Web.Helpers.Crypto`. The
ASP.NET Core `PasswordHasher` can still verify this format. The modern application accepts the old hash once and replaces
it with a stronger one at that sign-in, so nobody has to reset a password.

The upgrade works in one direction: `Crypto` cannot read the new format. If both applications shared one database during
a gradual migration, the upgrade would have to wait until the legacy application is switched off.

### CSRF protection

MVC 5 writes a hidden field into each form and needs `[ValidateAntiForgeryToken]` on every action. A forgotten attribute
is a silent hole. In the modern API one middleware checks every request that can change data. The Vue client reads the
token from `/api/auth/csrf` and asks for a new one after signing in or out, because the token belongs to one user.

### Redirects and status codes

Forms authentication turns every 401 into a redirect to the login page. The legacy application needs its own attribute to
show 403 to signed-in users. The API answers with plain 401 and 403, and the client decides what to show.

### `MaxLength` on lists

On .NET Framework, `[MaxLength]` throws an `InvalidCastException` on a `List<T>` because it only supports strings and
arrays. This broke order creation while the legacy application was being written, so its limit is checked in the service.
On modern .NET the attribute works on lists.

### Paging

EF6 writes `Skip(n)` and `Take(n)` into the SQL text as constants, so SQL Server compiles and keeps a new plan for every
page it has not seen. EF Core sends parameters. EF6 can do the same with `Skip(() => n)`. In the benchmark this removed
about 1,300 cached plans but did not make the pages faster.

The shape of the order list query mattered more. EF Core picks the page first and then counts the items of those 20
orders. EF6 also counted the items of every order it skipped, so pages far into the list were slow. The legacy query now
picks the page first as well, which made it about 2.5 times as fast across the whole list. That gain did not need a
migration.

Parameters have a cost too: SQL Server reuses one plan for every page, and chooses it for the page requested first. That
plan can be a poor fit for the others. See [benchmarks.md](benchmarks.md#improving-the-legacy-order-list).

### Dates

The database stores UTC without marking it as such. The API marks the values, so JSON dates end in `Z` and browsers
convert them correctly.

### Server locale

Range checks on `decimal` parse their limits with the locale of the server, which fails or changes messages on some
machines. The API checks prices with a small attribute that does not depend on the locale. The legacy application sets a
fixed culture in `Web.config`.

## Visible differences

- Times are shown in the visitor's time zone. The legacy application shows UTC.
- An order can have at most 50 lines. The legacy application counts 50 different products instead.
- Search and page number are part of the address in both applications. In the modern one, saving a product also returns to
  the same search and page.
- On phones, tables become cards.

## Known limits of the demo

- No limit on failed sign-in attempts, and no screen for managing users.
- A role change takes effect at the next sign-in, because the role is stored in the cookie.
- The applications run on plain HTTP locally. In production, use HTTPS and secure cookies.
- The legacy application is new code written in the style of its time. It is not a real customer system.
