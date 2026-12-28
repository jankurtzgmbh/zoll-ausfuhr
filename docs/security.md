# Security

## 1. Assets

- Customs declarations (legal effect, liability of the declarant)
- Invoices and addresses (business secrets, personal data of private consignees – GDPR)
- Tenant configuration (EORI, authorisation numbers, customs offices)
- Code signing certificate and update feed (integrity of the distributed application)

## 2. Threat model (summary)

| # | Threat | Mitigation |
|---|--------|------------|
| T1 | Malformed or malicious PDF (parser crash, decompression bomb, huge object count, endless loops) | File size limit (default 20 MB), page limit, unpacked size limit per stream (50 MB) and per document (200 MB), checked before any page is read (page contents count once per mention), `/Filter` chains read without recursion (at most 8 filters, 4 levels, no cycles), extraction timeout per document, timeout for the whole correction (120 s), encrypted files are never corrected, parser runs with cancellation; fuzz tests with corrupted samples |
| T2 | File names built from document content (invoice number) → path traversal or invalid names | Sanitise to `[A-Za-z0-9._-]`, reject `..`, build paths only with `Path.Combine` + check that the result stays in the target folder |
| T3 | XML injection / malformed output | Generate with `XmlWriter` only, never string concatenation; validate against XSD before writing |
| T4 | XXE / DTD attacks when reading XML (XSD, responses from customs software) | `DtdProcessing.Prohibit`, `XmlResolver = null` |
| T5 | ReDoS through regular expressions in layout profiles | Every regex with timeout; profile validation rejects patterns that time out on test input |
| T6 | Tampered shared configuration (wrong customs office, foreign EORI) | Shared folder with ACL (write only for admin group); changes made in the settings dialog audited (`settings-audit.jsonl`; edits of the files by hand are not; in the pilot every user may change settings); checksum/revision check on load; plausibility checks on EORI and customs office formats |
| T7 | Unsafe deserialisation | `System.Text.Json` with explicit types only, no polymorphic type names from input, size limit; unknown fields are refused, except in the export log, which workplaces of different versions share |
| T8 | Tenant mix-up (declaration under wrong company) | Explicit tenant selection, tenant always visible, tenant ID in every log entry and output file name, warning if letterhead and marker texts do not match |
| T9 | Supply chain (malicious or vulnerable packages) | Central package management, lock files, NuGet audit, Dependabot, licence check, minimal dependencies |
| T10 | Tampered update or installer | Authenticode signing with timestamp, Velopack feed over HTTPS, signature check before applying updates |
| T11 | Secrets in repository | No secrets needed in code; GitHub secret scanning + push protection; signing certificate only in CI secrets or on a hardware token |
| T12 | Personal data in logs or crash reports | Logging rules (coding guidelines §5), no telemetry, retention limits |
| T13 | Real company, partner or customer data in the public repository | Workflow `Real-data check` on every PR: general patterns plus private blocklist as secret, blocks the merge (docs/real-data-check.md) |
| T14 | Tampered export log (every user who exports can write it): a line names a folder on a foreign server, and every computer that shows the history or the open exports signs in there | Folders of the log are only looked at on local drives and on servers that the tenant settings name, today or before (`storage.formerServers`, kept when a folder is changed in the settings window; like every setting it can be written only by those who may write the settings, never through the log); device paths (`\\?\`) are never looked at; only `.pdf` files are opened from the history |

## 3. Security gates

| When | Check |
|------|-------|
| Every pull request | CI build + tests, CodeQL, dependency review, `dotnet list package --vulnerable`, real-data check |
| End of every phase | Security review against this threat model (findings as issues, high findings block the phase) |
| Before every release | Full review: threat model up to date, dependencies and licences, signing, update path, fuzz test run |
| Weekly | Dependabot updates, CodeQL scheduled scan |

The required check `domain-review` passes without a tick for pull requests opened by `dependabot[bot]` that only change `Directory.Packages.props`, `packages.lock.json` files and workflow files. Every other pull request has to fill in the section "Fachliche Entscheidungen".

## 4. Reporting

See [SECURITY.md](../SECURITY.md).
