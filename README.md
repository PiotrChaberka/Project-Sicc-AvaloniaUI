A proof of concept locally hosted Simple Invoicing and Customer Creator (SICC), built with Avalonia UI (.NET 9) and PostgreSQL via Entity Framework Core.

Project board: https://trello.com/b/1GgJVwFY/project-agenda

## Versioning

SICC follows semantic versioning: increment the patch for fixes, the minor version for backward-compatible features, and the major version for breaking changes. Set the version in the project file and record each milestone in CHANGELOG.md before committing.

## Current Features

- **Home** — Overview of available sections and upcoming workflow stages.
- **Clients** (connected to PostgreSQL via `AppDbContext.Clients`):
  - Add new clients with an editable percentage estimate or a custom tax amount (supports `.` and `,` decimal separators). The existing monetary fields keep their currency; the estimate is not a statutory tax computation.
  - Look up clients by ID or PESEL, or search business buyers by company name or applicable NIP. Business clients preserve optional contact names, email, phone and street address while adding company name, applicable NIP and optional billing address. No fictitious PESEL or personal name required.
  - Edit records without silently recalculating the stored tax amount; select percentage mode explicitly to recalculate. An inline confirmation protects deletion.
  - In-page status banner for validation, database errors, and action confirmations.
- **Contractors** (four database-backed modules, with connection counts displayed on the Home and Contractors pages):
  - **Contractor Details** - create, filter, edit and safely delete contact profiles with optional tax and billing details. Designate the operator's own Contractor as an issuer; other contractor profiles remain suppliers/non-issuers.
  - **Contracts** - create, filter, edit, archive, reactivate and delete agreements linked to contractors.
  - **Contracts History** - filter archived/expired agreements by dates, status and search, export filtered rows to CSV, and review persistent contract activity.
  - **Products** - create, filter, edit and delete supplier products and services with suggested prices and optional comments.

## Contractor database migration

After backing up an existing database, run `dotnet ef database update` from the `Project SICC` project directory. The `ContractorBillingAndSafeDelete` migration adds nullable billing fields to the existing Contractors table and restricts deletion when Contracts reference a contractor. It preserves existing Clients, Contractors, Contracts and Products records. The prior AddNewTables migration must already be applied on an existing schema. The subsequent ContractActivityLog migration creates the audit table, retaining event records even when their contract is deleted. BusinessClientsAndIssuerProfiles adds business-client identity fields and the issuer flag without altering existing profile data. SimplifiedSalesLedger adds four new tables and verified year-specific reference limits; existing records are preserved. ClientContactAndBillingDetails adds optional shared contact and billing fields.

## Spreadsheet export

- Open Spreadsheet export from Home or the sidebar. Select Clients, Contractors, Contracts, Contracts History, Contract Activity Log or Products.
- Pick CSV or Excel (.xlsx), filter/sort the live read-only snapshot, choose columns, and review the first eight matching rows. The export includes all matching rows, not just the preview.
- Private identifiers, contact/billing details, client financial values and free-text product comments require individual opt-in. The exported file is not encrypted; protect its destination and recipients.
- Excel is recommended for typed dates, monetary values and identifiers with leading zeroes. CSV uses UTF-8 BOM and comma or semicolon (decimal comma) separators; spreadsheet applications may auto-format CSV values. Formula-like CSV text is prefixed with an apostrophe to prevent execution.
- Choose Export file to open the local save dialog. Cancellation or write failures do not publish partial files; Refresh reloads the snapshot.

## Contractor invoices

- Open Contractors → Invoices; choose a designated own issuer, a contract active on the sale date, buyer Client, and one or more Products. Add lines with quantity, unit, net price and explicitly selected VAT code; the client income-tax estimate is not VAT.
- Save a draft and export a local Polish-language PDF preview. The app does not transmit to KSeF or issue structured invoices. Record documents already issued through the applicable external channel with their actual invoice number and KSeF reference where applicable, then export a local archive copy. See [official KSeF guidance](https://ksef.podatki.gov.pl/krok-po-kroku-jdg-i-msp/).
- Drafts can be edited/deleted; confirmed records retain historical identity, product and amount snapshots. Local exclusion of an erroneous record requires confirmation and reason and does not cancel a legally issued invoice. A matching legacy sale may be linked explicitly without changing or deleting its source.
- PDF generation uses QuestPDF 2026.9.2 under its Community licence for eligible users; verify [licensing](https://www.questpdf.com/license/community.html) before distributing commercially outside those terms.

## Simplified records

- In Contractors → Contractor Details, add or edit your own profile and check **Own invoice issuer (seller)**. Supplier profiles stay unmarked.
- In Clients, add a buyer as an individual or choose **Business / organization client**. A business does not require PESEL. Register your own business as an issuer, not as the purchaser.
- Open **Simplified records** from Home or navigation. Select the issuer and buyer, record the sale/entitlement date, description, amount due in PLN and optional unique document reference. Record individual payments by receipt date and amount separately.
- Select a calendar year, issuer, quarter and optional search; the directory is grouped by issuer ID and sorted by date. Export filtered rows directly as CSV or Excel. The report includes all matching rows, not just visible ones. Voided records are excluded by default, and if included their eligible due amount is zero.
- Quarterly cards show the amounts due across all issuer profiles of the single legal operator, even if a report is filtered. Payment dates do not move a sale into a different quarter; received amounts are shown separately. Client-profile revenue and supplier purchases are not included.
- The reference limit for unregistered activity is PLN 10,813.50 per calendar quarter in 2026 and PLN 11,137.50 in 2027. Exactly equal is not exceeded; an additional grosz is. Unknown years require a sourced configured limit. See [official guidance](https://biznes.gov.pl/pl/portal/00115) and [minimum wage](https://www.gov.pl/web/rodzina/minimalne-wynagrodzenie-za-prace). This is a manual bookkeeping register and reference warning, not a tax return, legal-status certification or automatic registration tool.
- Corrections require a reason and keep an audit history. Reverse erroneous receipts or void erroneous manual entries with confirmation; these are bookkeeping corrections, not automatic refunds. Linked profiles cannot be deleted while sales records reference them.
- Settings → Modules & navigation → Show unregistered activity tools controls visibility only; saved records, legal status and reference-limit settings are not changed.

## Planned Features

- Convert Simplified records to a read-only invoice-derived report and issuer-specific limit configuration; KSeF integration remains separate from local draft preparation and recording.
- A default-issuer selector can streamline future invoice creation. [Simplified records roadmap](https://trello.com/c/Lf7qYhxF).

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