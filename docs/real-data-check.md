# Real-data check

The repository is public. No real company, partner or customer data may enter it: not in code, tests, samples, commit messages or PR descriptions. The workflow `Real-data check` (`.github/workflows/real-data-check.yml`) checks every pull request and every push to `main` with `tools/hygiene/real_data_check.py` (Python, standard library only).

## What is checked

| Scope | Content |
|-------|---------|
| Files | All tracked text files (binary files and files over 2 MB are skipped) and all file paths |
| Commits | Message, author and committer of each commit of the PR, and every line the PR commits add (a value that was added and removed again is still found) |
| PR | Title and description |

## Two stages

| Stage | Source | Finds |
|-------|--------|-------|
| 1 | General patterns in the script | IBAN (checked with the mod-97 checksum), EORI / VAT ID (country code and 8–15 digits), e-mail address, phone number (international form, or national with a blank or `/` after the area code) |
| 2 | Private blocklist in the secret `HYGIENE_DENYLIST` | Names, numbers and anything else you list |

Stage 1 exceptions are in `tools/hygiene/allowlist.txt`: exact values, whole e-mail domains (`domain:`) or whole files (`file:`). Placeholder domains (`example.com`, `example.org`, `users.noreply.github.com`) are always allowed. Only neutral values go into the allowlist.

## Blocklist format (stage 2)

One entry per line, empty lines and lines starting with `#` are ignored:

| Entry | Matches |
|-------|---------|
| `Muster GmbH` | The text anywhere, case-insensitive. With 6 or more characters, blanks, dashes and dots are ignored too, so an IBAN or phone number is found with or without blanks |
| `word:Stern` | Only as a whole word (so `Sternchen` is not a hit) |
| `re:Rechnung\s+\d{6}-\d{8}` | A case-insensitive regular expression |

### Strings and files that are public by design

The owner's company name is on the blocklist (it must not appear in invoices, tests or samples), but it is public in a few places: copyright line, repository URL, build properties, the signing publisher. These exceptions are listed in `tools/hygiene/allowlist.txt` and apply to stage 2 only:

| Entry | Effect |
|-------|--------|
| `blocklist-ignore:<text>` | The text is removed from a line before the blocklist is applied (for example the repository URL) |
| `blocklist-skip-file:<glob>` | The blocklist does not run on this file (for example `LICENSE`, `NOTICE`, `README.md`) |

A new file that names the company needs an entry there, on purpose: the PR then shows it.

### Author name of the owner's commits

A squash merge on GitHub makes the commit with the real name of the account that merged. That name is on the blocklist, so every merge would fail the check on `main`. `blocklist-author-email:<address>` in the allowlist exempts the **name** of a commit identity (author or committer) from stage 2 if its e-mail address is that address (the account's `<ID>+<login>@users.noreply.github.com` address; the name itself is not written down). Everything else stays checked: the address, the commit message, files, added lines and PR text, and stage 1 for the name. Limit: a commit author can be set freely, so someone who uses this address could hide a blocklisted name in the author field only; the name stays blocked everywhere else.

### Traces of AI tooling

Commit messages, authors and the PR text are additionally checked for trailers and links of the AI tooling (`Co-Authored-By: Claude`, `anthropic.com`, `claude.ai/code`, `Generated with Claude`). Files are not checked for this, so the README can describe the use of AI.

## What the log shows

A hit is reported as `file:line: rule`. Stage 1 adds the first two characters and the length of the value, stage 2 only the number of the blocklist entry. The blocklist itself is never printed (GitHub also masks the secret in logs). A file whose name hits the blocklist is shown as `directory/<name hidden>`. An invalid `re:` entry stops the check (exit code 2) and names only its number.

If the secret is missing or empty, the check **fails** (exit code 2) instead of passing silently. Exception: runs by Dependabot, which receives no Actions secrets and only changes package files; there stage 1 runs alone.

## Setup (once, by the repository owner)

1. Blocklist: in the repository under **Settings → Secrets and variables → Actions → New repository secret**, name `HYGIENE_DENYLIST`, value is the list in the format above (taken from `private\`).
2. Merge block: **Settings → Rules → Rulesets** (or **Branches → branch protection** for `main`) → require status checks → add `Real-data check`. The check appears in the list after its first run.
3. Local run before pushing: `python3 tools/hygiene/real_data_check.py --denylist-file private\denylist.txt` (stage 2 from the local file; `--range origin/main..HEAD` includes the commits).

## Limits

- Hits in the history before this check existed are not part of a PR run. A one-off look at the full history: `--range <first commit>..HEAD`.
- Names and numbers that are not on the blocklist and look unremarkable (a company name, a street) are not found. The blocklist is only as good as its content: add each real name once you notice it.
- Binary files (PDF, images) are not read. Sample PDFs are generated by `tools/SampleInvoiceGenerator`.
- Like every Actions secret, the blocklist is readable by a workflow of a branch in this repository. Only people with write access can change workflows, which is why write access stays with the owner. Pull requests from forks get no secret and therefore fail the check; the owner looks at those by hand.
- The Python self-test (`python3 -m unittest discover -s tools/hygiene`) runs in the workflow before the scan.
