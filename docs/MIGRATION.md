# Migrating the legacy VB.NET pricing module to C#

The original point-of-sale pricing and label routines were written in VB.NET
([`src/DispenseDesk.Legacy/LegacyPosCalc.vb`](../src/DispenseDesk.Legacy/LegacyPosCalc.vb)).
They were ported to C# in [`DispenseDesk.Domain`](../src/DispenseDesk.Domain). This note explains how the
port was checked and which behaviour changed on purpose.

## Approach

1. **Freeze the legacy code.** The VB.NET module stays in its own project, unchanged, and the app no longer
   calls it. It exists only so tests can call it.
2. **Write characterization tests first.** Before trusting the port, the tests in
   [`LegacyParityTests.cs`](../tests/DispenseDesk.Tests/Legacy/LegacyParityTests.cs) feed the *same inputs*
   to both versions over large grids:
   - every cash amount from $0.00 to $500.00 (50,001 values) for cash rounding and GST
   - about 45,000 line combinations of price x quantity x discount %
   - quantities 1-200 against common doses per day for "days supply"
3. **Classify every difference.** A difference is either a bug in the port (fix the port) or a bug in the
   legacy code that we choose to fix (document it below and make the test assert the *specific* allowed
   difference). Nothing else is allowed through: an unexplained difference fails the build.
4. **Port with the right types.** Money is `decimal`, never `double`. Rounding modes are explicit.

The point of step 3 is that "the new code gives different answers" is not automatically wrong, but every
difference must be a decision someone made, not an accident.

## Intentional changes

| # | Area | Legacy behaviour | New behaviour | Why |
|---|------|------------------|---------------|-----|
| M1 | Line discount | `Math.Round(price * qty * pct / 100, 2)` on `Double`. A discount of exactly half a cent, e.g. $4.25 less 10% = $0.425, became **$0.42**. | `decimal` and `MidpointRounding.AwayFromZero`: **$0.43**. | `Math.Round` defaults to banker's rounding (half to even), and `0.425` is not exactly representable as a `Double` anyway (it is stored as 0.42499999...). Customers and the shelf ticket expect half a cent to round up. |
| M2 | Days supply on the label | `CInt(qty / dosesPerDay)`. `CInt` rounds half to even, so 7 tablets at 2/day printed **4 days** while 5 tablets at 2/day printed **2 days**. | Round **down** to whole days: 3 days and 2 days. | A label must not claim a supply lasts longer than it does, and the old result was inconsistent for the same fraction. |
| M3 | Patient name on the label | `UCase(lastName) & ", " & Left(firstName, 1) & "."` printed **"SMITH, ."** when the first name was blank. | Prints **"SMITH"**. | Cosmetic bug on a printed label. |

Everything else (cash rounding to 5c, GST as 1/11 of the GST-inclusive amount, line totals without a
half-cent discount) matches the legacy output exactly across the full grids above.

## VB.NET to C# pitfalls checked during the port

These are the differences that silently change behaviour if code is translated line by line:

| VB.NET | Looks like | But | C# equivalent |
|--------|------------|-----|---------------|
| `CInt(2.5)` | truncation | rounds **half to even** (2.5 -> 2, 3.5 -> 4) | `(int)Math.Round(x, MidpointRounding.ToEven)` if the old behaviour is really wanted; `(int)x` truncates |
| `Math.Round(x, 2)` | normal rounding | banker's rounding in **both** languages | pass `MidpointRounding.AwayFromZero` explicitly |
| `a / b` with Integers | integer division | always floating point division in VB | VB's integer division is `a \ b` |
| `And` / `Or` | `&&` / `\|\|` | **not** short-circuit; both sides run | `AndAlso` / `OrElse` are the short-circuit forms |
| `Left(s, 1)`, `Mid(s, 1, 3)`, `UCase(s)` | `Substring` | treat `Nothing` as `""`, and `Mid` is 1-based | null-check explicitly; `Substring` is 0-based and throws on null |
| `s = Nothing` / `s = ""` | null check | `"" = Nothing` is **True** in VB | `string.IsNullOrEmpty(s)` |
| `Date` default (`Nothing`) | null | it is `#1/1/0001#`, a real date | `DateOnly?` / `DateTime?` |
| `Option Strict Off` | - | allows implicit narrowing and late binding | C# never does; the legacy project now sets `Option Strict On` |
| Arrays `Dim a(5)` | 5 elements | **6** elements (upper bound, not length) | `new T[6]` |

## Test harness gotcha

The first parity run failed at **$0.03**: legacy `RoundCash(0.03)` returned the `Double` 0.05, but
`(decimal)0.05d` is `0.0500000000000000027755575616`, not `0.05m`. The port was right; the comparison
was wrong. The tests now compare legacy results at the cents they represent (`Math.Round((decimal)d, 2)`),
which is what the legacy screen and receipt displayed. See [DEBUGGING.md](DEBUGGING.md), case 1.
