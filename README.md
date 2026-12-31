A proof of concept locally hosted Simple Invoicing and Customer Creator (SICC), built with Avalonia UI (.NET 9) and PostgreSQL via Entity Framework Core.

Project board: https://trello.com/b/1GgJVwFY/project-agenda

## Current Features

- **Home** — Overview of available sections and upcoming workflow stages.
- **Clients** (connected to PostgreSQL via `AppDbContext.Clients`):
  - Add new clients with live 19% estimated tax preview (supports `.` and `,` decimal separators).
  - Look up clients with an explicit **By ID** / **By PESEL** mode selector to prevent numeric collisions between the two fields.
  - Edit existing records with automatic tax recalculation and an inline delete confirmation step.
  - In-page status banner for validation, database errors, and action confirmations.
- **Contractors** (contact profiles connected to PostgreSQL; remaining workflows pending):
  - **Contractor Details** — matches the `Contractors` table (`Name`, `Company`, `Email`, `PhoneNumber`).
  - **Contracts** — matches the `Contracts` table (`ContractorID`, `ContractNumber`, `StartDate`, `EndDate`, `Value`, `IsActive`).
  - **Contracts History** — filter bar and archive table layout with placeholder spreadsheet export action.
  - **Products** — matches the `Products` table (`Company`, `ProductName`, `SuggestedPrice`, `Comment`).

## Contractor database migration

After backing up an existing database, run `dotnet ef database update` from the `Project SICC` project directory. The `ContractorBillingAndSafeDelete` migration adds nullable billing fields to the existing Contractors table and restricts deletion when Contracts reference a contractor. It preserves existing Clients, Contractors, Contracts and Products records. The prior AddNewTables migration must already be applied on an existing schema.

## Planned Features

- Wire up PostgreSQL CRUD for `Contracts` and `Products`.
- Export database records to spreadsheets.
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
