# Validation codes

Every `ValidationIssue` has a stable code. Messages are German resources (`src/ZollAusfuhr.Application/Messages/Messages.resx`); this table is the English reference. Codes are never reused.

| Prefix | Area |
|--------|------|
| `GLB` | Global settings |
| `PRES` | Presentation date |
| `TEN` | Tenant settings |
| `LAY` | Layout profiles |
| `EXT` | Reading invoices from documents |
| `INV` | Invoice data (Phase 2) |
| `EXP` | Putting the export declaration together (Phase 3) |
| `COR` | Planning the correction of an invoice PDF (Phase 3) |

| Code | Severity | Rule |
|------|----------|------|
| EXP001 | Error | There is nothing to declare: no invoice, or no line with a value. |
| EXP002 | Error | The invoices of one declaration have no common destination country (or one has none). |
| EXP003 | Error | The destination is an EU member state, or no valid exit customs office is configured or given. |
| EXP004 | Error | The goods location does not exist or has no valid export customs office. |
| EXP005 | Error | A line with a value lacks commodity code, country of origin or, for German goods, the federal state. |
| EXP006 | Error | The number of packages is missing or not positive. |
| EXP007 | Error | The gross mass is neither printed (incl. load carriers) nor derivable from the invoice. |
| EXP008 | Error | The declaration has more items than the target format allows. |
| EXP009 | Warning | A line without a value belongs to no line with a value; its net mass is not declared. |
| EXP010 | Error | The invoices of one declaration use more than one currency. |
| EXP011 | Error | Consignee, Incoterm or place of delivery are incomplete. |
| EXP012 | Error | The invoices of one declaration name different consignees, Incoterms or places of delivery. |
| EXP013 | Warning | An invoice of the declaration was exported before (its number is in the export log of the tenant). One warning per earlier export, naming only the invoices it is about, with the time and user of the export (not of a later clearing). |
| EXP014 | Error | The invoices are in a foreign currency for which the declaration has no customs exchange rate; the statistical value in euros is unknown. |
| EXP015 | Error | A line has a negative value (discount, credit); it would drop out of the declaration although it counts in the invoice total. |
| EXP016 | Error | The gross mass of the declaration is smaller than the sum of the net masses of its items. |
| EXP017 | Error | The packages given by hand differ from the packages the invoices print; the invoice keeps its printed number, so invoice and declaration would disagree. |
| EXP018 | Warning | The last line of the export log is an interrupted write (damaged, without its line break) and was left out; an invoice exported before may not be recognised. |
| EXP019 | Info | The customs exchange rate of another month than the month of the export is used (goods presented in the following month, or a rate day given by hand). |
| EXP020 | Error | An earlier export of an invoice of the declaration began and never ended (crash, power failure, the log could not be written after publishing), and its declaration file is no longer in the output folder: the customs software may have imported or refused it, or never got it. `--accept-warnings` does not lift it; clear it in the desktop window „Offene Exporte klären …“ (or with `declaration resolve`) after looking in the customs software. |
| EXP021 | Error | As `EXP020`, but the declaration file is still in the output folder: it is published and waits for the customs software. Do not export again; clear it in the desktop window „Offene Exporte klären …“ (or with `declaration resolve --imported`) once the customs software has it. „Nicht in Z-ATLAS“ (`--not-imported`) is refused while the file waits. |
| EXP022 | Error | As `EXP020`, but it cannot be told whether the declaration file is still in the output folder (the folder is not reachable, for example a network share that is offline, access is denied, or the folder is on the disk of another computer). Do not export again; look at the output folder, then clear it in „Offene Exporte klären …“ (or with `declaration resolve`). `--not-imported` is refused until the folder can be reached. |
| EXP023 | Error | The folder of the archive copies is the output folder of the declarations: the customs software would import every declaration twice. Give the tenant another `storage.xmlArchive` (without one the folder of the corrected invoices counts). |
| EXP024 | Error | The output folder of the declarations (`storage.declarations`) does not exist or cannot be reached. It is never created: Z-ATLAS would not look into a new folder, and the export would seem complete without ever being imported. Correct the folder in the settings or connect the network drive. |
| EXP025 | Warning | An invoice of the declaration was exported before, and that export was entered by hand as „Nicht in Z-ATLAS“. The warning names the export and the entry: if the entry was a mistake, another export declares the invoice twice. Not raised if another export of the invoice counts (`EXP013`) or is open (`EXP020`–`EXP022`). |
| COR001 | Warning | The invoice shows no place next to which a missing entry (gross mass with load carriers, packages, statement) can be written; the entry is skipped. |
| COR002 | Warning | The preference statement needs more lines than the invoice has room for, even in the smallest font size; the lines extend below the old text (only if nothing is printed there, otherwise `COR005`). |
| COR003 | Warning | A preference statement applies but no text exists for it (destination country, tenant, invoice); the invoice stays as printed. |
| COR004 | Warning | The end of the printed preference statement cannot be told (no end of sentence and no `statement.endPattern` match before the gap, the line limit or the page end). It is neither removed nor replaced; correct the invoice by hand. |
| COR005 | Warning | A new text (statement, load carrier line, packages) would run into printed text or over the page edge; it is not written. |
| EXT001 | Warning | A text at the place of a value is not a valid value (number, date, code). |
| EXT002 | Error | An invoice starts on a page but its number was not found; the invoice is skipped. |
| EXT003 | Warning | A line in the item table matches no rule of the layout profile. |
| EXT004 | Warning | The printed origin is not a known country or federal state. |
| EXT005 | Warning | An address has no line with country, postal code and city. |
| GLB001 | Error | An EU member state code is not a valid ISO country code. |
| GLB002 | Error | A country name maps to an invalid ISO country code. |
| GLB003 | Error | A federal state entry has an invalid code or no name. |
| GLB004 | Error | A customs office entry has an invalid number. |
| GLB005 | Error | A format limit is not positive. |
| GLB006 | Error | The list of EU member states is empty. |
| GLB007 | Error | The maximum number of items of a declaration is above what the target format allows (999). |
| INV001 | Warning | The delivery note number was not found; the field stays empty. |
| INV002 | Error | The invoice number is longer than the reference number of the declaration allows. |
| INV003 | Error | The name of the consignee is missing. |
| INV004 | Error | The street of the consignee is missing. |
| INV005 | Error | The postal code of the consignee is missing. |
| INV006 | Error | The city of the consignee is missing. |
| INV007 | Error | The destination country is missing. |
| INV008 | Error | The destination country is an EU member state; no export declaration is needed. |
| INV009 | Error | No exit customs office is configured for the destination country. |
| INV010 | Info | The invoice shows no Incoterm; the fallback of the tenant is used. |
| INV011 | Error | The place named with the Incoterm is missing. |
| INV012 | Error | The invoice has no items. |
| INV013 | Error | The gross mass including load carriers is missing. |
| INV014 | Warning | The gross mass including load carriers is smaller than the gross mass of the goods. |
| INV015 | Error | The number of packages is missing. |
| INV016 | Error | The freight costs are negative. |
| INV017 | Error | The commodity code of an item is missing. |
| INV018 | Error | The country of origin of an item is missing. |
| INV019 | Error | An item of German origin has no federal state of origin. |
| INV020 | Error | The quantity of an item is missing or zero. |
| INV021 | Error | The net mass of an item is missing or zero. |
| INV022 | Error | The description of an item is missing. |
| INV023 | Error | The value of an item is missing or zero. |
| INV024 | Info | An item with value zero belongs to the main item of the same position and is declared with it. |
| INV025 | Warning | The net mass of an item is larger than its gross mass. |
| INV026 | Warning | The sum of the items and the freight differs from the printed total value by more than the tolerance. |
| INV027 | Warning | The sum of the net masses differs from the printed total by more than the tolerance. |
| INV028 | Warning | The sum of the gross masses differs from the printed total by more than the tolerance. |
| INV029 | Warning | Items, freight and total are not in one currency; the sums are not compared. |
| INV030 | Info | The printed gross mass total is missing or zero; it is calculated from the items. |
| INV031 | Info | The printed net mass total is missing or zero; it is calculated from the items. |
| INV032 | Warning | An item of non-EU origin is not marked as non-preferential although a preference statement applies. |
| INV033 | Warning | An item of non-EU origin is marked as preferential although a preference statement applies. |
| INV034 | Info | A preference statement applies but the invoice does not print one; it is added when the invoice is corrected. |
| INV035 | Warning | The value of the originating goods exceeds the threshold for the statement without authorisation; what the destination country has configured applies instead (REX statement or movement certificate EUR.1). |
| INV036 | Info | The invoice prints a preference statement that is removed when the invoice is corrected. |
| INV037 | Warning | Importer and delivery address are in different countries. |
| INV038 | Info | Value and gross mass are small enough for a simplified procedure. |
| INV039 | Warning | The invoice number occurs more than once in the document. |
| INV040 | Error | The declaration has more items (lines grouped by commodity code, origin and federal state) than the target format allows. |
| INV041 | Info | The commodity code printed for an item differs from the one remembered for its item number. |
| INV042 | Info | The country of origin printed for an item differs from the one remembered for its item number. |
| INV043 | Warning | The printed total value is missing or zero; the sum of the items and the freight cannot be compared with it. |
| INV044 | Error | The invoice is in a foreign currency for which no customs exchange rate is available (no connection, or the currency is not published). |
| INV045 | Error | The value of an item is negative (discount or credit line); such lines do not occur in an export invoice. |
| INV046 | Error | The freight costs given by hand differ from the freight the invoice prints; the invoice keeps its printed freight, so invoice and declaration would disagree. |
| INV047 | Error | The net mass given by hand for an item row differs from the net mass the invoice prints on that row; the row keeps its printed net mass. |
| INV048 | Error | A net mass was given by hand for a position that no invoice of the document has (or without an invoice number for a document of several invoices). |
| INV049 | Warning | The document has neither a letterhead (`letterheads`) nor a marker text (`markerTexts`) of the tenant: the invoice may belong to another tenant. The letterhead is the largest picture that reaches into the top quarter of the first page; it must be exactly the same picture. For the marker texts the whole document is searched; case and white space do not count. Text inside a picture (logo, letterhead) is not found: a marker text that only stands there warns about every invoice. Every invoice of the document gets the warning. Not checked if the tenant has neither (`TEN036`). |
| INV050 | Warning | No preference applies to the declaration (fixed for the destination country, or above the value limit), but the invoice prints a preference statement. It is not removed: either the statement or the setting of the country is wrong. |
| LAY001 | Error | The display name is missing. |
| LAY002 | Error | A required pattern is missing. |
| LAY003 | Error | A pattern is not a valid regular expression. |
| LAY004 | Error | A pattern lacks a required named group. |
| LAY005 | Error | A pattern is longer than 1000 characters. |
| LAY006 | Error | A pattern takes too long on test input. |
| LAY007 | Error | No rule reads the invoice number. |
| LAY008 | Error | A header field has more than one rule. |
| LAY009 | Error | A position or line limit is not positive. |
| LAY010 | Error | The date format is missing or invalid. |
| LAY011 | Warning | The profile has no fingerprint texts and cannot be chosen automatically. |
| LAY012 | Error | The preference marks are missing or identical. |
| LAY013 | Error | A text contains control characters. |
| LAY014 | Error | The default currency of the item table is not a three-letter ISO 4217 code. |
| PRES001 | Error | The presentation date lies in the past. |
| PRES002 | Warning | The presentation date is not a working day. |
| PRES003 | Warning | The presentation date lies unusually far ahead. |
| TEN001 | Error | The display name is missing. |
| TEN002 | Error | A value is still a placeholder (contains `TODO`). |
| TEN003 | Error | The company number in the customs software is not 1 to 3 digits. |
| TEN004 | Error | The participant number of the customs software is missing. |
| TEN005 | Error | The customer number of the customs software is missing. |
| TEN006 | Error | The EORI number is invalid. |
| TEN007 | Error | The branch number is not 1 to 4 digits. |
| TEN008 | Error | The contact name is missing or too long. |
| TEN009 | Error | The contact phone number is missing or too long. |
| TEN010 | Error | The contact e-mail address is missing or malformed. |
| TEN011 | Error | An output folder is missing. |
| TEN012 | Error | The invoice file name pattern lacks `{InvoiceNo}` or contains invalid characters. |
| TEN013 | Error | No goods location is configured. |
| TEN014 | Error | Not exactly one goods location is marked as default. |
| TEN015 | Error | The address of a goods location is incomplete. |
| TEN016 | Error | The export customs office of a goods location is invalid. |
| TEN017 | Error | The holiday region of a goods location is not a German federal state code. |
| TEN018 | Error | A destination country code is invalid. |
| TEN019 | Error | A destination country is an EU member state. |
| TEN020 | Error | A destination country is configured twice. |
| TEN021 | Error | The exit customs office of a destination is invalid. |
| TEN022 | Error | A transit country code is invalid. |
| TEN023 | Error | The inland mode of transport is not a single digit. |
| TEN024 | Error | A statement text required by a preference mode in use is missing. |
| TEN025 | Error | Preference without authorisation is used but no value threshold is set. |
| TEN026 | Error | The mode above the threshold (tenant or destination country) is not registered exporter (REX), movement certificate or none. |
| TEN027 | Error | A statement language other than `de` or `en` is used. |
| TEN028 | Error | The presentation settings are inconsistent. |
| TEN029 | Error | The freight item pattern is not a valid regular expression. |
| TEN030 | Error | A package text lacks the placeholder `{0}`. |
| TEN031 | Error | The default federal state of origin is invalid. |
| TEN032 | Error | The Incoterm fallback is invalid. |
| TEN033 | Error | A tolerance or the load carrier weight is negative. |
| TEN034 | Error | A special-unit HS prefix is not 1 to 8 digits. |
| TEN035 | Warning | The configured logo file does not exist. |
| TEN036 | Info | Neither letterheads nor marker texts are configured, so the tenant check of loaded invoices is off. |
| TEN037 | Warning | No layout profile is assigned. |
| TEN038 | Warning | A customs office is not in the global catalogue. |
| TEN039 | Error | A text contains control characters such as line breaks or escape sequences. |
| TEN040 | Error | Two goods locations have the same name (upper and lower case do not count). A location is chosen by its name, so only the first could be used. |
| TEN041 | Error | A storage folder is not a full path (drive, share or `%DOCUMENTS%`); the export would refuse it. |
| TEN042 | Error | The copies of the declaration files would go into the output folder of the declarations (`storage.xmlArchive`, or `storage.invoices` without it), so the customs software would import every declaration twice. The same folder by another path is only found by the export (`EXP023`, `Export_FolderShared`). |
| TEN043 | Error | A line of `letterheads` does not begin with the fingerprint of a picture (16 hexadecimal digits). Take the letterhead from an invoice in the settings instead of typing it. |

Notes:

- `TEN002` is reported for any tenant value that still contains the placeholder `TODO`; the format check of that field is skipped so that one placeholder produces one issue.
- `TEN035` is produced by the storage layer (the logo file is checked on load); all other `TEN` codes come from the domain validator.
- `TEN038` is only reported when the global customs office catalogue is not empty.
- `PRES001`–`PRES003` check a date chosen by the user; the proposal itself always lies on a working day (specification 6.1).
