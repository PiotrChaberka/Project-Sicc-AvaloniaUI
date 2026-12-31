# Changelog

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
