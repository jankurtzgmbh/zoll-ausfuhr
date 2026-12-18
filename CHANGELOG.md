# Changelog

All notable changes to this project are documented in this file. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- Specification, coding, UI and security guidelines
- Specification: automatic presentation date proposal with cut-off time and working-day calendar
- Solution structure with domain, application, adapter and composition-root projects, test projects and architecture tests
- Banned-API analyzer (current time, blocking on tasks)
- Domain value objects (HS code, country, customs office, EORI, federal state, Incoterm, invoice number, tenant ID, money, mass, quantity) and result types
- German public holidays per federal state, working-day calendar and presentation date proposal and checks (`PRES001`–`PRES003`)
- Tenant and global settings model with validation (`TEN001`–`TEN038`, `GLB001`–`GLB006`)
- Invoice model (header, addresses, line items)
- Application ports for tenant and global settings, tenant validation and presentation date use cases, German message catalogue
- JSON configuration storage with schema versions, migrations, size limit, strict parsing, file lock, atomic replace and revision check
- Sample configuration root (`samples/config`) with a fictitious tenant
- Command line: `tenants list`, `tenants validate`, `invoice read` (placeholder)

### Changed
- Specification: non-EU origin warnings only when a preference statement applies; cut-off compared in whole minutes; configurable limit for presentation dates far ahead; tenant setting for consolidated shipments (Q3)
