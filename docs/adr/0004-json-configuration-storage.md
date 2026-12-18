# 0004 JSON configuration storage

## Context
Tenant and global settings live in a shared folder (specification 3.4, open question Q5). Several users may edit them, files are edited by hand during rollout, and a later move to a database must stay possible.

## Decision
- Repository ports in the application layer (`ITenantRepository`, `IGlobalSettingsRepository`); JSON adapter in `ZollAusfuhr.Storage.Json`.
- One file per document (`global.json`, `tenants/<ID>/tenant.json`). Every file carries `schemaVersion` and `revision`.
- Files are separate transfer objects; mapping to the domain never throws for missing values (defaults) and reports malformed values as typed errors. Domain validation (codes `TEN*`, `GLB*`) runs afterwards, so an incomplete tenant can still be loaded and fixed.
- Reading is strict: size limit enforced on the bytes actually read, no comments or trailing commas, no duplicate keys, no explicit null values (optional properties are omitted), unknown properties rejected, enums only as exact member names.
- Schema migrations run in memory on load, one version step at a time, on the JSON tree. Files are written in the current version on the next save.
- Writing: an exclusive lock (sidecar `.lock` file held open with no sharing and deleted on close), revision compare-and-increment (`Conflict` error on mismatch), new content written to a temporary file in the same folder and swapped in with `File.Replace` (fallback: move with overwrite for shares without replace support).
- Tenant folders are addressed only through validated tenant IDs (path-safe characters, no Windows device names) and a containment check.

## Consequences
Readers never see half-written files and concurrent edits are detected instead of lost. A lock held by a crashed process disappears with its handle. The revision is not a checksum: tampering with the share is mitigated by folder ACLs and the audit planned for settings changes (threat T6). A database adapter can implement the same ports.

## Status
Accepted
