# 0006 Tenant settings as editable draft

## Context
The coding guidelines ask for value objects instead of primitive strings in the domain. Tenant and global settings are edited by administrators, partly by hand, and are often incomplete during rollout (placeholders, missing customs offices). If the settings records held value objects, an incomplete or mistyped tenant could not be loaded, shown or corrected, and the settings dialog could not display all problems at once.

## Decision
- Settings records (`Tenant`, `GoodsLocation`, `DestinationCountry`, `CustomsSoftwareSettings`, `TenantRules`, `GlobalSettings`) are an editable draft. They hold the values as entered: codes, numbers and patterns as strings, amounts and masses as `decimal`.
- `TenantValidator` and `GlobalSettingsValidator` are the gate. They parse every value with the value object rules and report all problems as issues (`TEN*`, `GLB*`) instead of failing on the first one.
- Processing (reading invoices, building declarations, correcting PDFs) starts only with a tenant without errors. Use cases convert the values they need into value objects at that boundary (`CountryCode`, `CustomsOfficeNumber`, `HsCode`, `Money`, `Mass`, ...); the conversion cannot fail for a validated tenant. Typed accessors are added with their first consumer instead of in advance.
- Codes are compared case-insensitively where the validator accepts them; saving from the settings dialog writes the canonical form (upper-case country, region and office codes).

## Consequences
An incomplete tenant can be loaded, shown with all its issues and fixed. The domain rules for values exist once, in the value objects, and are reused by validation and processing. Consumers must not use raw strings from settings without going through the value objects; code review checks this. Canonical normalisation on save (`TenantCanonicalForm`) covers the parts the settings dialog edits; files edited by hand may contain lower-case codes that the validator accepts.

## Status
Accepted
