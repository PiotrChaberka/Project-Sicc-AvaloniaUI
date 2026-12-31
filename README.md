A proof of concept locally hosted Simple Invoicing and Customer Creator (SICC), built with Avalonia UI (.NET 9) and PostgreSQL via Entity Framework Core.

Project board: https://trello.com/b/1GgJVwFY/project-agenda

## Versioning

SICC follows semantic versioning: increment the patch for fixes, the minor version for backward-compatible features, and the major version for breaking changes. Set the version in the project file and record each milestone in CHANGELOG.md before committing.

## Current Features

- **Home** — Overview of available sections and upcoming workflow stages.
- **Clients** (connected to PostgreSQL via `AppDbContext.Clients`):
  - Add new clients with live 19% estimated tax preview (supports `.` and `,` decimal separators).
  - Look up clients with an explicit **By ID** / **By PESEL** mode selector to prevent numeric collisions between the two fields.
  - Edit existing records with automatic tax recalculation and an inline delete confirmation step.
  - In-page status banner for validation, database errors, and action confirmations.
- **Contractors** (four database-backed modules, with connection counts displayed on the Home and Contractors pages):
  - **Contractor Details** - create, filter, edit and safely delete contact profiles with optional tax and billing details.
  - **Contracts** - create, filter, edit, archive, reactivate and delete agreements linked to contractors.
  - **Contracts History** - filter archived/expired agreements by dates, status and search, export filtered rows to CSV, and review persistent contract activity.
  - **Products** - create, filter, edit and delete supplier products and services with suggested prices and optional comments.

## Contractor database migration

After backing up an existing database, run `dotnet ef database update` from the `Project SICC` project directory. The `ContractorBillingAndSafeDelete` migration adds nullable billing fields to the existing Contractors table and restricts deletion when Contracts reference a contractor. It preserves existing Clients, Contractors, Contracts and Products records. The prior AddNewTables migration must already be applied on an existing schema. The subsequent ContractActivityLog migration creates the audit table, retaining event records even when their contract is deleted.

## Planned Features

- Spreadsheet export UI is available as a design preview (fictional records only): dataset, CSV/XLSX format, filters, selected columns and sensitivity warning. Database integration and actual file generation are pending design approval.
- Generate downloadable invoices (*faktura*) populated from database records.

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
