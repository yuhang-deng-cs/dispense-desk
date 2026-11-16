# Debugging log

Problems found while building DispenseDesk, how each was tracked down, and the test that stops it coming
back. Each entry follows the same shape: symptom, how to reproduce it, root cause, fix, regression test.

---

## Case 1: Characterization test reports a difference at $0.03

**Symptom.** The first run of the VB.NET vs C# parity tests failed:
`Differs at 0.03: legacy 0.0500000000000000027755575616`.
Also failing: GST at $0.06, and line totals for 1 x $0.01.

**Investigation.** The failures started at the smallest inputs and were everywhere, which pointed at the
test rather than the port: a real porting bug would fail on a pattern of inputs, not on nearly all of them.
The legacy function returned `0.05` (a `Double`), the port returned `0.05m`, and the test cast the
legacy value with `(decimal)`.

**Root cause.** `0.05` has no exact binary representation. The nearest `Double` is
0.05000000000000000277..., and since .NET Core 3.0 the `double` to `decimal` conversion keeps those
digits. So `0.05m != (decimal)0.05d`.

**Fix.** Compare legacy amounts at the cents they represent (`Math.Round((decimal)d, 2)`). That is what
the legacy UI displayed, so it is the behaviour users actually saw.

**Regression test.** [`LegacyParityTests.Cents`](../tests/DispenseDesk.Tests/Legacy/LegacyParityTests.cs).

**Lesson.** When a comparison test fails on almost every input, check the comparison first.

---

## Case 2: Prescription list not refreshed after dispensing

**Symptom.** After dispensing, the dispensed script still showed "Ready" and the Dispense button stayed
enabled, so it looked like the same supply could be dispensed twice. The database was correct
(`SuppliesDispensed` had gone up, and a second attempt was refused).

**Reproduce.** `DispenseViewModelTests.Choosing_a_patient_and_dispensing_shows_the_label_and_refreshes_the_list`
loads a patient's prescriptions, dispenses one, and checks the row is no longer dispensable.

**Root cause.** After dispensing, the view model reloaded the list only `if (SelectedPatient is not null)`.
The list can be loaded for a patient without `SelectedPatient` being set (the test does exactly that,
and so would a "recent patients" shortcut), so the reload was skipped and the grid showed stale data.

**Fix.** The view model remembers which patient's prescriptions it loaded (`_loadedPatientId`) and
reloads that list. The UI state no longer depends on how the list was opened.

**Regression test.** [`ViewModelTests.cs`](../tests/DispenseDesk.Tests/ViewModels/ViewModelTests.cs).

---

## Case 3: Expired stock can be picked in the morning (UTC vs local date)

**The trap.** Expiry checks compare a batch's expiry date with "today". If "today" is taken from
`DateTime.UtcNow`, then in Brisbane (UTC+10) the UTC date is still *yesterday* until 10:00am. A batch
that expired yesterday then passes the check every morning, and first-expiry-first-out picks it first
because it has the earliest date.

**Reproduce.** Fix the clock at 08:00 Brisbane time on 17 Nov with a batch that expired on 16 Nov.
At that moment the UTC date is 16 Nov, so a UTC-based check considers the batch still in date.

**Fix.** All date logic goes through `TimeProvider.LocalToday()`
([`TimeProviderExtensions.cs`](../src/DispenseDesk.Domain/TimeProviderExtensions.cs)). Services take a
`TimeProvider` from dependency injection, so tests can fix both the instant and the time zone.
Timestamps are still stored in UTC (`*Utc` columns) and converted for display and for "today's takings".

**Regression test.** [`TimeZoneRegressionTests.cs`](../tests/DispenseDesk.Tests/Regression/TimeZoneRegressionTests.cs):
the 8am case, the late-evening case, and a check that `LocalToday()` differs from the UTC date at 8am.

---

## Case 4: Dates shown as 06-12-2026 on one PC

**Symptom.** Screenshots taken on a PC with a Chinese Windows locale showed `exp 06-12-2026` and a
Chinese date picker placeholder, while unit tests showed `06/12/2026`.

**Root cause.** In a .NET format string, `/` is not a literal: it means "the current culture's date
separator". `$"{date:dd/MM/yyyy}"` therefore depends on the machine. WPF also chooses date picker text
from the UI culture.

**Fix.** Text that is stored, printed or asserted (labels, receipts, audit messages, error messages) is
formatted with `CultureInfo.InvariantCulture` ([`AuDate.Format`](../src/DispenseDesk.Domain/AuDate.cs)).
The WPF app pins its culture to `en-AU` at startup, since it is an Australian pharmacy application.

**Regression test.** Label and receipt tests assert exact `dd/MM/yyyy` text, and CI runs them on Linux
with a different default culture.

---

## Case 5: Two tills sell the last units at the same time

**The risk.** Terminal A and terminal B both load a product showing 2 in stock. Both sell 2. Without
protection the second save silently overwrites the first ("last write wins"), and stock is wrong.

**Reproduce deterministically.** Races are hard to reproduce with threads and sleeps.
[`SimulateOtherTerminal`](../tests/DispenseDesk.Tests/Support/SimulateOtherTerminal.cs) is an EF Core
`SaveChangesInterceptor` that runs a SQL `UPDATE` (as if from another till) immediately before our
`SaveChanges`. The race happens at exactly the same point on every test run.

**Fix.** Optimistic concurrency. `Product`, `StockBatch` and `Prescription` have an integer `Version`
configured as a concurrency token; the DbContext increments it on every update. EF adds
`WHERE Version = @original` to the `UPDATE`, sees zero rows affected, and throws
`DbUpdateConcurrencyException`. The service turns that into a clear message. Because the sale is one
`SaveChanges` (one transaction), nothing is partly saved. An integer token was chosen over SQL Server
`rowversion` so the behaviour is identical on SQLite (demo and tests) and SQL Server.

**Regression tests.** `SaleServiceTests.Stock_changed_by_another_terminal_rolls_back_the_whole_sale` and
`DispenseServiceTests.Same_script_dispensed_at_two_terminals_only_succeeds_once`. As a last line of
defence, a database `CHECK (Quantity >= 0)` constraint rejects negative stock even if application code
has a bug (`SqlServerTests.Check_constraint_stops_negative_stock_even_if_code_has_a_bug`).

---

## Case 6: Repeat dispense fails with "Not enough in-date stock"

**Symptom.** `General_patient_repeat_pays_general_co_payment` failed with
`Not enough in-date stock: need 30, have 25`.

**Root cause.** Not a code bug: the demo data had 25 atorvastatin tablets (to show the "below reorder
level" warning) but the script is for 30 per supply. The error message gave both numbers, which made
the cause obvious straight away.

**Fix.** Demo stock raised to 40 and the reorder level to 60, so the product is still flagged for
reordering and can still be dispensed.
