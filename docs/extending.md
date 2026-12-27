# Extending: checklists

What belongs to a change that comes up again and again. Each list names the places in the order that works best; the tests named with a step fail if it was forgotten. Rules for all code are in [coding-guidelines.md](coding-guidelines.md). Anything that changes what ends up in a declaration is a domain decision and goes into the table of the pull request.

## A new tenant setting

Example: `rules.loadCarrierWeightKg`.

1. **Domain** (`src/ZollAusfuhr.Domain/Tenants`): the property in the record of its section (`TenantRules`, `StorageSettings`, …) with a default that keeps the behaviour of a tenant file without it.
2. **Canonical form**: `TenantCanonicalForm` if the value is a text that is trimmed or a code in upper case (ADR 0006).
3. **Validation**: a rule in `TenantValidator` or the rules class of the section, with a code of its own (see below). `TenantValidatorTests.SingleIssueCases` gets a line.
4. **File**: the property in the transfer object (`src/ZollAusfuhr.Storage.Json/Dtos`) and both directions in the mapper (`Mapping`). An optional value is left out of the file while it is not used.
5. **Audit and question before saving**: a line in `SettingsComparer`. Without it the field can be edited but „Speichern“ stays off. Test: `SettingsPresenterTests.EveryFieldIsAChangeOfItsOwn`.
6. **Window**: the field in its tab (`src/ZollAusfuhr.Desktop.Presentation/SettingsDialog`, for example `GeneralTab`), its name as `Settings_Value_<path with _>` in `DesktopText.resx`, a hint if the format is not obvious.
7. **Tests of the window** (`SettingsPresenterTests`): a value in `OtherValues`; if the sample tenant does not have the value, also a line under "the optional values the sample does not have" in `EveryValueOfTheTenantFileIsReachableOrLeftOutOnPurpose`. A value that is kept out of the window on purpose goes into `leftOut` there.
8. **Use**: read the value where the rule is applied, with a test for the default and one for another value. If it changes the declaration or the corrected invoice, the export stamp covers it through the content of the files.
9. **Sample and documents**: `samples/config/tenants/MUSTER/tenant.json` if the sample should show it, the table in `specification.md` section 3.2, `CHANGELOG.md`.
10. **Older versions**: reading is strict (ADR 0004), so a version without the field refuses a `tenant.json` that has it. Say so in the CHANGELOG: all workplaces that share a configuration folder are updated at the same time (`release.md`). `schemaVersion` goes up only if existing values change their meaning or place; a new optional value needs no migration.

## A new validation code

1. **Definition**: an `IssueDefinition` with the next free number in the class of its area: `InvoiceIssues` (`INV`), `DeclarationIssues` and `ExportLogIssues` (`EXP`, one sequence), `CorrectionIssues` (`COR`), `ExtractionIssues` (`EXT`), `LayoutIssues` (`LAY`), `PresentationIssues` (`PRES`), `TenantIssues` (`TEN`), `GlobalSettingsIssues` (`GLB`). Codes are stable: never reuse or renumber one. An error blocks, a warning has to be accepted, an information needs nothing.
2. **Text**: the German message under its key in `src/ZollAusfuhr.Application/Messages/Messages.resx`: what is wrong and what to do, in the terms of the window, not of the file. Test: `MessageCatalogTests`.
3. **Document**: a line with code and severity in `docs/validation-codes.md`. Test: `ValidationCodeDocumentationTests`.
4. **Raise it** with the path of the field (`InvoiceFieldNames` for invoices), so that the window can jump to it.
5. **Test per code**: for `INV` and the `EXP` codes of `DeclarationIssues` a test whose name begins with the code, without an underscore (CA1707), for example `INV001DeliveryNoteMissing`; `EveryCodeHasATest` in the same class also holds the number of codes, which goes up by one.
6. `CHANGELOG.md`, and `xml-deviations.md` if a declaration that passed before is now stopped or changed.

## A new value read from the invoice head

A value outside the item table, for example a customer order number. If only the pattern differs, nothing is programmed: it is a change of the layout profile (`headerFields`).

1. **Domain**: a member at the end of `HeaderField` (its name is what the layout file says; never rename one) and the property in `Invoice`, `null` while it was not found.
2. **Extraction** (`src/ZollAusfuhr.Application/Extraction`): the name in `InvoiceFieldNames`, the conversion in `HeaderValues`, the assignment in `InvoiceExtractor`. The first matching line wins; a text that cannot be converted is reported as `EXT001`.
3. **Layout**: a rule in `headerFields` of `samples/config/tenants/MUSTER/layouts/standard-invoice-v1.layout.json` with a group `(?<value>…)`. The layouts of real tenants are in their configuration folder and have to be changed there; a version without the new member refuses such a layout, so update the workplaces first.
4. **Sample**: print the value with `tools/SampleInvoiceGenerator`, and check the extraction test of the sample.
5. **Correction**: if the correction may never change the value, `CorrectedInvoiceComparison` compares it before and after.
6. **Window**: the label in `FieldLabels` and the line in `InvoiceDetailsBuilder`; the place in the PDF comes from the extraction by itself.
7. **Rules and declaration**: a check in `HeaderRules` with its code (see above), and the field in `DeclarationBuilder` and the serializer if it goes into the declaration. `CHANGELOG.md`.
