# Changelog

## 1.3.0 - 2026-12-31 - Working spreadsheet exporter

- Connected all six export datasets to PostgreSQL using explicit read-only projections, with search, typed sorting, status and date filters, a live snapshot, refresh and record counts.
- Added real CSV (UTF-8 BOM, semicolon/comma options) and Excel (.xlsx) export with typed monetary/date cells, text identifiers, frozen headers and filters.
- Exclude private columns unless individually selected; re-query only opted-in sensitive fields and protect CSV text from formula injection.
- Added the native save dialog, overwrite confirmation, cancellation, validated file names, atomic writes and clear loading/error/empty states.
- Updated Home and sidebar version to v1.3.0 from the project version; added repeatable synthetic file, isolated PostgreSQL and UI regression checks.

## 1.2.0 - 2026-12-31 - Spreadsheet export design preview

- Added a navigable, responsive export prototype with fictional datasets, format and column selection, filters, live sample preview, and privacy opt-in. Actual database reads and file creation remain disabled in this version.
- Added a Home quick-access card and navigation for Spreadsheet export.

## 1.1.0 - 2026-12-31 - Contracts, history and products

- Implemented contract and product creation, editing, search, validation and confirmed deletion.
- Linked contracts to existing contractor profiles; added active/upcoming and archive filters.
- Connected history, date/search filters, CSV export and persistent contract activity logging.
- Replaced placeholder connection badges with live module connection counts.
- Centralised the application version in the .csproj and display it consistently on Home and the sidebar.

## 1.0.0 - 2026-12-31 - Contractor management

- Connected the contractor directory and create, edit, and delete workflows to PostgreSQL using Entity Framework Core.
- Added optional tax identifier and billing address details, directory filtering, input validation, and duplicate-profile checks.
- Added explicit deletion confirmation and restricted the Contracts foreign key to protect linked contracts.
- Added the original schema migration and the additive ContractorBillingAndSafeDelete migration, preserving existing Clients and contractor-related data.
- Updated setup documentation and verified the Release build, database CRUD smoke tests, and Avalonia view initialisation.
