A proof of concept locally hosted Simple Invoicing and Customer Creator (SICC), built with Avalonia UI (.NET 9) and PostgreSQL via Entity Framework Core.

Project board: https://trello.com/b/1GgJVwFY/project-agenda

## Versioning

SICC follows semantic versioning: increment the patch for fixes, the minor version for backward-compatible features, and the major version for breaking changes. Set the version in the project file and record each milestone in CHANGELOG.md before committing.

## Current Features

- **Home** — Overview of available sections and upcoming workflow stages.
- **Clients** (connected to PostgreSQL via `AppDbContext.Clients`):
  - Add new clients with an editable percentage estimate or a custom tax amount (supports `.` and `,` decimal separators). The existing monetary fields keep their currency; the estimate is not a statutory tax computation.
  - Look up clients by ID or PESEL, or search business buyers by company name or applicable NIP. Business clients do not require a fictitious PESEL or personal name.
  - Edit records without silently recalculating the stored tax amount; select percentage mode explicitly to recalculate. An inline confirmation protects deletion.
  - In-page status banner for validation, database errors, and action confirmations.
- **Contractors** (four database-backed modules, with connection counts displayed on the Home and Contractors pages):
  - **Contractor Details** - create, filter, edit and safely delete contact profiles with optional tax and billing details. Designate the operator's own Contractor as an issuer; other contractor profiles remain suppliers/non-issuers.
  - **Contracts** - create, filter, edit, archive, reactivate and delete agreements linked to contractors.
  - **Contracts History** - filter archived/expired agreements by dates, status and search, export filtered rows to CSV, and review persistent contract activity.
  - **Products** - create, filter, edit and delete supplier products and services with suggested prices and optional comments.

## Contractor database migration

After backing up an existing database, run `dotnet ef database update` from the `Project SICC` project directory. The `ContractorBillingAndSafeDelete` migration adds nullable billing fields to the existing Contractors table and restricts deletion when Contracts reference a contractor. It preserves existing Clients, Contractors, Contracts and Products records. The prior AddNewTables migration must already be applied on an existing schema. The subsequent ContractActivityLog migration creates the audit table, retaining event records even when their contract is deleted. BusinessClientsAndIssuerProfiles adds business-client identity fields and the issuer flag without altering existing profile data.

## Spreadsheet export

- Open Spreadsheet export from Home or the sidebar. Select Clients, Contractors, Contracts, Contracts History, Contract Activity Log or Products.
- Pick CSV or Excel (.xlsx), filter/sort the live read-only snapshot, choose columns, and review the first eight matching rows. The export includes all matching rows, not just the preview.
- Private identifiers, contact/billing details, client financial values and free-text product comments require individual opt-in. The exported file is not encrypted; protect its destination and recipients.
- Excel is recommended for typed dates, monetary values and identifiers with leading zeroes. CSV uses UTF-8 BOM and comma or semicolon (decimal comma) separators; spreadsheet applications may auto-format CSV values. Formula-like CSV text is prefixed with an apostrophe to prevent execution.
- Choose Export file to open the local save dialog. Cancellation or write failures do not publish partial files; Refresh reloads the snapshot.

## Planned Features

- Generate downloadable invoices (*faktura*) populated from database records.
- Settings can show/hide the optional module. Designate your own Contractor as an issuer and create a business buyer in Clients; issuer and buyer roles are already implemented. A future default-issuer selector can streamline invoice creation.
- Simplified records: [planned sales ledger and year-specific quarterly limits](https://trello.com/c/Lf7qYhxF). Filter and group eligible sales by the designated issuer contractor, separately tracking amounts due and payments received. Business buyers belong to Clients. CSV/XLSX exports will use those ledger records, not customer revenue or supplier costs. The 2027 unregistered-activity threshold is PLN 11,137.50 per calendar quarter; thresholds vary by year and apply only to unregistered activity.

## UI & Navigation Structure

- Shared dark matte palette, typography, spacing, and control styles live in `Project SICC/Assets/Styles.axaml`.
- Vector icons are defined in `Project SICC/Assets/Icons.axaml`.
- `ViewLocator` automatically resolves `*ViewModel` classes inheriting from `ViewModelBase` to their matching `*View` controls.
- To add a new sidebar tab, register its ViewModel in `MainWindowViewModel.Items`:
  ```csharp
  new ListItemTemplate(typeof(MyPageViewModel), "IconKey")
  // or with a custom label:
  new ListItemTemplate(typeof(MyPageViewModel), "My Page", "IconKey")
  ```


## Spreadsheet exporter regression checks

Run the file-format checks without a database:

```powershell
dotnet run --project tests/SpreadsheetExport.Checks/SpreadsheetExport.Checks.csproj -c Release
```

To also exercise the Settings UI without a database, set the local environment variable `SICC_SETTINGS_UI_CHECKS=1` before running the same command. The Settings tests use isolated temporary preference files; they never modify the application's actual preference.

For PostgreSQL and UI checks, prepare a uniquely named disposable empty database starting with `sicc_export_check_` and create the matching five-table schema using a schema-only dump. Set the `SICC_EXPORT_TEST_CONNECTION` environment variable to that disposable database's connection string locally (never commit it), then run the same command. The checks refuse a non-qualifying or nonempty database and insert only synthetic fixtures. Drop the disposable database afterwards. Never run these checks against the application database. The test runner verifies file contents, privacy projections, domain status mapping and UI interaction; the native file picker itself is an interactive operating-system dialog.