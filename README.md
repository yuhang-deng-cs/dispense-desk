# DispenseDesk

[![CI](https://github.com/yuhang-deng-cs/dispense-desk/actions/workflows/ci.yml/badge.svg)](https://github.com/yuhang-deng-cs/dispense-desk/actions/workflows/ci.yml)

A Windows desktop **pharmacy point-of-sale and dispensing** application in **C# / .NET, WPF (MVVM),
Entity Framework Core and SQL Server**, with a legacy **VB.NET** module migrated to C# under
characterization tests.

![Point of sale](docs/images/pos.png)

## Review the migration

Compare the [VB.NET calculation](src/DispenseDesk.Legacy/LegacyPosCalc.vb) with the [parity tests](tests/DispenseDesk.Tests/Legacy/LegacyParityTests.cs). Those cases capture compatibility with the legacy implementation. For the expected business rules, inspect the [pricing tests](tests/DispenseDesk.Tests/Domain/PricingTests.cs) separately. Follow a checkout through [SaleService](src/DispenseDesk.Core/SaleService.cs).

This is an educational simulation with AI-generated code. Use synthetic data only.

## What it does

**Point of sale**
- Barcode scan or name search; scanning the same item again increases the quantity
- GST-inclusive pricing, GST per line (GST-free medicines vs taxable retail items), line discounts
- Australian **cash rounding** to 5c (card payments are charged to the cent), change, tax-invoice receipt
- Prescription-only (S4/S8) items are refused at the till; Pharmacist Only (S3) items need a pharmacist's initials

**Dispensing**
- Patient search, prescriptions on file with the reason any script cannot be dispensed
- Script validity (12 months, 6 months for S8), original + repeats tracking
- Stock picked **first-expiry-first-out** across batches, never from an expired batch; batch numbers
  recorded per dispense (for recalls)
- PBS co-payment: general or concession cap, or the dispensed price if lower; private scripts at retail
- Dispensing label preview (patient, medicine, directions, supply x of y, days supply, prescriber)

**Inventory and audit**
- Stock on hand (in-date vs expired), reorder warnings, batches expiring within 90 days
- Receive stock by batch/expiry, write off expired stock
- Audit log of every sale, dispense and stock movement, and today's takings

| Dispense | Inventory |
|---|---|
| ![Dispense](docs/images/dispense.png) | ![Inventory](docs/images/inventory.png) |

## Engineering highlights

- **Legacy migration with proof.** [`LegacyPosCalc.vb`](src/DispenseDesk.Legacy/LegacyPosCalc.vb) is the frozen
  VB.NET original. [Characterization tests](tests/DispenseDesk.Tests/Legacy/LegacyParityTests.cs) run it and the
  C# port side by side over ~145,000 inputs. The only differences allowed are three documented bug fixes
  (banker's rounding on half-cent discounts, `CInt` rounding in days supply, a label formatting bug).
  See **[docs/MIGRATION.md](docs/MIGRATION.md)**, which also lists the VB.NET to C# pitfalls checked.
- **Debugging, written down.** **[docs/DEBUGGING.md](docs/DEBUGGING.md)** records the real problems found while
  building this: a floating-point false alarm in the test harness, a stale view after dispensing, a UTC
  vs local date trap that would sell expired stock before 10am, culture-dependent dates, and a two-till
  race. Each has a regression test.
- **Concurrency.** Optimistic concurrency tokens on stock, products and prescriptions. A race between
  two tills is reproduced *deterministically* in tests with an EF Core `SaveChangesInterceptor`.
- **Testable MVVM.** View models live in a separate project with no WPF reference
  (CommunityToolkit.Mvvm), so every screen's behaviour is unit tested on any OS. The WPF project contains
  only XAML views and startup.
- **Real databases in tests.** Integration tests use SQLite in memory (real SQL, constraints, concurrency
  tokens) rather than EF's InMemory provider. CI also runs them against **SQL Server 2022** in a container
  through the checked-in **EF Core migrations**, and fails if the model has changes with no migration.
- **Desktop-app EF Core.** `IDbContextFactory` with a short-lived context per operation instead of one
  long-lived context (which would serve stale rows and grow for hours), `decimal(18,2)` money,
  unique/check constraints, indexes.
- **Time is injected.** Services take a `TimeProvider`, so expiry and "today" logic is tested at exact
  instants and in a fixed time zone.

## Architecture

```
DispenseDesk.Wpf            WPF views (XAML), app startup, DI host, en-AU culture, crash logging
   |
DispenseDesk.Presentation   View models (CommunityToolkit.Mvvm). No WPF dependency -> unit tested
   |
DispenseDesk.Core           Application services: Sale, Dispense, Inventory, Catalog, Activity
   |
DispenseDesk.Data           EF Core DbContext, mappings, SQL Server migrations, demo seed data
   |
DispenseDesk.Domain         Entities + pure business rules: pricing, GST, cash rounding,
                            script validity, FEFO batch allocation, PBS charges, labels

DispenseDesk.Legacy (VB.NET)  Frozen original pricing module, used only by characterization tests
```

Business rules sit in `Domain` as plain static functions with no database access, so most logic is tested
without any I/O. Services in `Core` load data, call the rules, and save everything in one `SaveChanges`
(one transaction), including the audit entry.

## Running it

Requirements: Windows, [.NET SDK 11](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/DispenseDesk.Wpf
```

The first start creates a SQLite database in `%LOCALAPPDATA%\DispenseDesk` and loads fictitious demo data
(patients, prescribers, prescriptions, stock with one expired and one soon-to-expire batch). Try:

- POS: scan `9300001000011` (paracetamol) twice, add the salbutamol inhaler (S3) and see the pharmacist prompt
- Dispense: Olivia Bennett's amoxicillin takes stock from two batches and skips the expired one;
  Liam Nguyen's old atorvastatin script is refused as expired

**SQL Server.** Edit `src/DispenseDesk.Wpf/appsettings.json`:

```json
"Database": {
  "Provider": "SqlServer",
  "ConnectionString": "Server=(localdb)\\MSSQLLocalDB;Database=DispenseDesk;Trusted_Connection=True;TrustServerCertificate=True"
}
```

The app applies the EF Core migrations on startup. To change the schema:

```powershell
dotnet tool restore
dotnet ef migrations add <Name> --project src/DispenseDesk.Data
```

## Tests

```powershell
dotnet test tests/DispenseDesk.Tests
```

104 tests: domain rules, legacy parity, services against SQLite, view models, regression tests.
The SQL Server tests run when `DISPENSEDESK_SQLSERVER` holds a connection string (CI sets it) and are
skipped otherwise.

| Folder | Covers |
|---|---|
| `Domain/` | pricing, GST, cash rounding, script validity, FEFO allocation, PBS charges, labels |
| `Legacy/` | VB.NET vs C# characterization tests |
| `Services/` | checkout, dispensing, inventory, audit, concurrency, against a real SQLite database |
| `ViewModels/` | screen behaviour: scanning, live totals, S3 approval, dispensing, receiving stock |
| `Regression/` | the UTC vs local date bug |
| `SqlServer/` | migrations and end-to-end flows on SQL Server |

## Scope and disclaimer

A portfolio project. All people, prescribers, products and barcodes are fictitious. PBS, GST and
prescription rules are simplified (for example, state-specific rules, PBS safety net, authority scripts
and electronic prescriptions are not modelled), and co-payment amounts are configuration values.
Not for clinical or commercial use.

## License

MIT
