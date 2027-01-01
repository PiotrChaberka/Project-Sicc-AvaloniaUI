# Changelog

## 1.10.0 - 2027-01-01 - Invoice-derived quarterly reporting

- Replaced the independent manual sales-entry page with a read-only invoice-based Simplified records report. Each already-issued invoice header contributes its gross total once, grouped by own issuer Contractor and calendar quarter of the sale date, regardless of issue date or product-line count.
- Added issuer/year reference-limit configuration directly to Contractor Details using a single nullable JSON column, with verified 2026/2027 defaults, source and per-year reset. The report reads the selected issuer's configured amount; separate all-issuer reference totals are not reduced by report filters.
- Added issuer/year/quarter/search filters and direct invoice-derived CSV/XLSX exports. Drafts and locally excluded records are not included; VAT-inclusive totals are explicitly identified as gross reference amounts.
- Preserved previous manual sales, payments, history and limits in their existing tables. Legacy archive shows unmatched and reconciled entries read-only; explicit matching invoice linkage never invents missing contract/product data or counts a sale twice.
- Applied the additive one-column migration after a verified local PostgreSQL backup. All eleven existing data table counts unchanged; 230 isolated regression checks passed.

## 1.9.0 - 2027-01-01 - Contractor invoices

- Added Contractors → Invoices with an issuer, contract belonging to the issuer and active on the sale date, buyer Client, and one or more catalogue product lines.
- Store separate sale/issue/due dates, immutable seller/buyer/product snapshots, draft and externally-recorded states, decimal line and invoice totals and explicit VAT choices. Income-tax estimates are not VAT.
- Added local Polish-language PDF previews/record copies using QuestPDF Community; local PDFs do not constitute KSeF issuance. Record already-issued invoices only after explicit confirmation and applicable external channel/reference.
- Enforced unique recorded numbers, KSeF references and legacy links; protected referenced issuers, buyers, contracts and products from deletion. Existing manual sales remain intact for explicit reconciliation.
- Verified additive invoice header/line migration after local backup: existing data counts unchanged. 211 synthetic regression, database, PDF and Avalonia UI checks passed.

## 1.8.0 - 2027-01-01 - Shared client contact and company details

- Remade the person/company toggle so business clients retain optional contact names, email, phone and the standard address alongside company name, applicable NIP and separate billing address.
- Do not require or fabricate a PESEL or personal name for business customers. Existing individual and business identities, search and manual tax estimates remain intact.
- Added privacy-aware spreadsheet fields and a nullable additive migration; existing data table counts unchanged after a verified local backup.
- Verified 179 regression checks and three additional migration Up/Down/reapply checks using disposable PostgreSQL.

## 1.7.0 - 2026-12-31 - Simplified sales records

- Implemented a PostgreSQL-backed sales ledger linking designated own Contractor issuers to individual or business Client buyers. Record the date, amount due in PLN, description and optional document reference; stored party snapshots preserve historical identity.
- Added separate dated partial payments, corrections and void/reversal confirmations with retained audit history. Restrictive foreign keys protect linked buyer and issuer records from deletion.
- Added yearly and calendar-quarter dashboard, issuer selector, search and report filters; reference threshold checks aggregate all issuer profiles of the single legal operator, independently of report filters.
- Seeded verified year-specific unregistered-activity reference limits for 2026 (PLN 10,813.50) and 2027 (PLN 11,137.50). Unknown years require a sourced configured limit; equality is not a breach and the first exceeding date is identified.
- Export the selected sales report directly to CSV or Excel, with issuer/buyer IDs, dates, status, due/received/outstanding values and cumulative eligible sales. Voided entries do not count as eligible revenue.
- Activated the optional Simplified records navigation and retained the Settings visibility preference. No invoice issuance, KSeF submission or legal registration action occurs.
- Applied an additive migration after a verified local PostgreSQL backup and verified all five existing table counts were unchanged. 171 regression, migration, privacy, calculation, file and UI checks passed in an isolated synthetic database.

## 1.6.0 - 2026-12-31 - Business buyers and contractor issuer roles

- Clients support individual and business identities; a business can use its company name, applicable NIP and address without fictitious personal fields.
- Search business buyers by company name or NIP and preserve the existing ID/PESEL individual workflows.
- Contractors can be designated as the operator's own issuer, independently of legal status. Existing contractors default to supplier/non-issuer.
- Added an additive migration for both profile types and privacy-aware export fields. Existing records remain intact.
- Verified business-client create/edit/search, contractor designation, privacy-aware export, and migration Up/Down in isolated synthetic PostgreSQL.

## 1.5.0 - 2026-12-31 - Application settings and optional module visibility

- Added Settings with an explicit Show unregistered activity tools preference and Save/Discard actions.
- Persist the preference locally and atomically; the planned Simplified records card and menu entry default to visible, can be hidden across restarts, and safely return Home if navigation is attempted while hidden.
- Added a clearly labelled placeholder; financial records, calculations, issuer selection and exports remain planned. Visibility has no impact on legal business status or PostgreSQL records.
- Added 29 isolated preference and navigation checks, covering recovery, restart persistence, failed saves, Home/side navigation and expanded/collapsed sidebar states.

## 1.4.0 - 2026-12-31 - Custom client tax estimates

- Added custom tax amount and editable tax rate modes on both Add Client and Edit Client; retained 19% as the initial example rate, not a statutory tax calculation.
- Save the chosen amount to the existing Tax field. Opening a stored record preserves its tax amount; a revenue edit does not silently overwrite a manual amount.
- Accept dot or comma decimal separators without interpreting a comma as a thousands separator; validate non-negative money values, rate bounds and precision.
- Verified client create/edit in isolated PostgreSQL, extended regression coverage, and validated 25,000 synthetic rows in both export formats.
- Roadmapped separate seller/business-buyer profiles, simplified sales ledger, year-specific quarterly limits and optional settings-controlled visibility.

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
