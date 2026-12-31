# Changelog

## 2026-12-31 - Contractor management

- Connected the contractor directory and create, edit, and delete workflows to PostgreSQL using Entity Framework Core.
- Added optional tax identifier and billing address details, directory filtering, input validation, and duplicate-profile checks.
- Added explicit deletion confirmation and restricted the Contracts foreign key to protect linked contracts.
- Added the original schema migration and the additive ContractorBillingAndSafeDelete migration, preserving existing Clients and contractor-related data.
- Updated setup documentation and verified the Release build, database CRUD smoke tests, and Avalonia view initialisation.
