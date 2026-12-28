#!/usr/bin/env python3
"""Real-data check: stops real company, partner and customer data from entering the repository.

Stage 1: general patterns (IBAN, EORI / VAT ID, e-mail address, phone number), minus the allowlist.
Stage 2: a private blocklist, read from the environment variable HYGIENE_DENYLIST (a GitHub secret) or
         from a file (--denylist-file, for local runs). The blocklist is never printed.

Scanned: all tracked text files (mails also decoded), their paths, and, when a commit range is given, the commit messages and
the added lines of that range, plus the PR title and body (environment variables PR_TITLE, PR_BODY).
The name of the PR branch (PR_BRANCH) must follow the rules of the organization.

Findings are reported as file:line and rule name only, never with the matched text of stage 2.
Exit code: 0 clean, 1 findings, 2 setup error (for example the blocklist is missing).
Standard library only. Details: docs/real-data-check.md
"""
from __future__ import annotations

import argparse
import email
import email.policy
import io
import os
import re
import subprocess
import sys
import zipfile
from dataclasses import dataclass
from fnmatch import fnmatch
from pathlib import Path

MAX_FILE_BYTES = 2 * 1024 * 1024
REGEX_TIMEOUT_NOTE = "Python's re has no timeout; stage 1 patterns are linear, stage 2 regexes are the owner's"

IBAN_CANDIDATE = re.compile(r"\b[A-Z]{2}\d{2}(?: ?[A-Z0-9]{4}){2,7}(?: ?[A-Z0-9]{1,4})?\b")
EORI_CANDIDATE = re.compile(
    r"\b(?:AT|BE|BG|CH|CY|CZ|DE|DK|EE|ES|FI|FR|GB|GR|HR|HU|IE|IT|LT|LU|LV|MT|NL|PL|PT|RO|SE|SI|SK|XI)\d{8,15}\b"
)
EMAIL_CANDIDATE = re.compile(r"[A-Za-z0-9._%+\-]+@[A-Za-z0-9\-]+(?:\.[A-Za-z0-9\-]+)*\.[A-Za-z]{2,}")
PHONE_CANDIDATE = re.compile(
    r"(?<![\w.,/-])(?:(?:\+|00)[1-9]\d{0,2}[ /.\-]?(?:\(0\))?\d{1,5}[ /.\-]\d{3,}(?:[ /.\-]\d{1,}){0,3}"
    r"|0\d{2,5}[ /]\d{4,}(?:[ \-]\d{1,})?)(?![\w,/-])"
)
# Traces of the AI tooling. Only commit messages, authors and PR text are checked for them (the README may
# disclose the use of AI); the project rule is: no such trailers or tool links in the public history.
AI_TRACE = re.compile(r"anthropic\.com|//(?:[\w-]+\.)*claude\.(?:ai|com)\b|claude\.(?:ai|com)/|claude-session"
                      r"|claude-projects-attribution|Co-Authored-By:\s*Claude|Generated (?:with|by) \[?Claude",
                      re.IGNORECASE)
# Branches of pull requests: feature/... and fix/..., plus those of Dependabot.
BRANCH_NAME = re.compile(r"(?:feature|fix|dependabot)/\S+")
# Addresses that are fine in a public repository (placeholders, platform addresses).
BUILTIN_EMAIL_DOMAINS = ("example.com", "example.org", "example.net", "example.invalid", "invalid", "localhost",
                         "users.noreply.github.com", "noreply.github.com")


@dataclass(frozen=True)
class Finding:
    place: str  # file path, or "commit <sha>", "PR title", "PR body"
    line: int
    rule: str
    shown: str = ""  # only stage 1 shows (masked) text; stage 2 never does

    def render(self) -> str:
        where = f"{self.place}:{self.line}" if self.line else self.place
        return f"{where}: {self.rule}" + (f" ({self.shown})" if self.shown else "")


def iban_valid(candidate: str) -> bool:
    s = candidate.replace(" ", "")
    if not 15 <= len(s) <= 34:
        return False
    rearranged = s[4:] + s[:4]
    number = "".join(str(int(c, 36)) for c in rearranged)
    return int(number) % 97 == 1


def mask(text: str) -> str:
    """Enough to find the value in the file, not enough to read it from the log."""
    t = text.strip()
    return f"{t[:2]}…, {len(t)} characters"


class Allowlist:
    """Lines: a value (exact, case-insensitive), `domain:<name>`, `file:<glob>`. `#` starts a comment."""

    def __init__(self, lines: list[str] | None = None) -> None:
        self.values: set[str] = set()
        self.domains: set[str] = set(BUILTIN_EMAIL_DOMAINS)
        self.files: list[str] = []
        self.strip: list[str] = []  # text removed from a line before stage 2 (public-by-design strings)
        self.block_files: list[str] = []  # files that stage 2 skips (for example the copyright holder in LICENSE)
        self.author_emails: set[str] = set()  # commit identities whose name stage 2 does not check (the repository owner's account)
        for raw in lines or []:
            line = raw.split("#", 1)[0].strip()
            if not line:
                continue
            if line.startswith("domain:"):
                self.domains.add(line[7:].strip().lower())
            elif line.startswith("file:"):
                self.files.append(line[5:].strip())
            elif line.startswith("blocklist-ignore:"):
                self.strip.append(line[17:].strip())
            elif line.startswith("blocklist-skip-file:"):
                self.block_files.append(line[20:].strip())
            elif line.startswith("blocklist-author-email:"):
                self.author_emails.add(line[23:].strip().lower())
            else:
                self.values.add(re.sub(r"\s+", "", line).lower())

    @classmethod
    def load(cls, path: Path) -> "Allowlist":
        return cls(path.read_text(encoding="utf-8").splitlines()) if path.is_file() else cls()

    def allows_value(self, text: str) -> bool:
        return re.sub(r"\s+", "", text).lower() in self.values

    def allows_email(self, text: str) -> bool:
        if self.allows_value(text):
            return True
        domain = text.rsplit("@", 1)[1].lower()
        return any(domain == d or domain.endswith("." + d) for d in self.domains)

    def strip_public(self, line: str) -> str:
        for text in self.strip:
            line = re.sub(re.escape(text), " ", line, flags=re.IGNORECASE)
        return line

    def allows_author_name(self, email: str) -> bool:
        """The name of a commit identity is exempt from stage 2 if its e-mail address is listed (identified by address, so the name need not be written down)."""
        return email.strip().lower() in self.author_emails

    def skips_blocklist(self, path: str) -> bool:
        return any(fnmatch(path, g) for g in self.block_files)

    def skips_file(self, path: str) -> bool:
        return any(fnmatch(path, g) for g in self.files)


class Blocklist:
    """One entry per line. `#` starts a comment line. Plain text matches as a case-insensitive substring
    (from 6 characters on also with spaces, dashes, underscores and dots ignored on both sides, so an IBAN
    matches with or without blanks and a name written as one word is found when written as two).
    `word:<text>` matches only as a whole word. `re:<pattern>` is a case-insensitive regular expression."""

    def __init__(self, text: str) -> None:
        self.entries: list[tuple[int, re.Pattern[str] | str, bool]] = []  # (number, matcher, also-normalised)
        self.invalid: list[int] = []
        number = 0
        for raw in text.replace("\r", "").split("\n"):
            line = raw.strip()
            if not line or line.startswith("#"):
                continue
            number += 1
            try:
                if line.startswith("re:"):
                    self.entries.append((number, re.compile(line[3:], re.IGNORECASE), False))
                elif line.startswith("word:"):
                    self.entries.append((number, re.compile(r"(?<!\w)" + re.escape(line[5:].strip()) + r"(?!\w)",
                                                            re.IGNORECASE), False))
                else:
                    norm = self._norm(line)
                    self.entries.append((number, line.lower(), len(norm) >= 6))
            except re.error:
                self.invalid.append(number)  # only the number, never the content

    @staticmethod
    def _norm(s: str) -> str:
        return re.sub(r"[\s\-._]", "", s.lower())

    def match(self, line: str) -> list[int]:
        hits: list[int] = []
        low = line.lower()
        norm = None
        for number, matcher, also_norm in self.entries:
            if isinstance(matcher, str):
                if matcher in low:
                    hits.append(number)
                elif also_norm:
                    norm = norm if norm is not None else self._norm(line)
                    if self._norm(matcher) in norm:
                        hits.append(number)
            elif matcher.search(line):
                hits.append(number)
        return hits

    def __len__(self) -> int:
        return len(self.entries)


class Scanner:
    def __init__(self, allow: Allowlist, block: Blocklist | None) -> None:
        self.allow, self.block = allow, block
        self.findings: list[Finding] = []

    def scan_line(self, place: str, number: int, line: str, path: str = "", use_blocklist: bool = True) -> None:
        for m in IBAN_CANDIDATE.finditer(line):
            if iban_valid(m.group()) and not self.allow.allows_value(m.group()):
                self.findings.append(Finding(place, number, "IBAN", mask(m.group())))
        for m in EORI_CANDIDATE.finditer(line):
            if not self.allow.allows_value(m.group()):
                self.findings.append(Finding(place, number, "EORI / VAT ID", mask(m.group())))
        for m in EMAIL_CANDIDATE.finditer(line):
            if not self.allow.allows_email(m.group()):
                self.findings.append(Finding(place, number, "E-mail address", mask(m.group())))
        for m in PHONE_CANDIDATE.finditer(line):
            digits = re.sub(r"\D", "", m.group())
            if len(digits) >= 8 and not self.allow.allows_value(m.group()):
                self.findings.append(Finding(place, number, "Phone number", mask(m.group())))
        if self.block and use_blocklist and not (path and self.allow.skips_blocklist(path)):
            for entry in self.block.match(self.allow.strip_public(line)):
                self.findings.append(Finding(place, number, f"Blocklist entry no. {entry}"))

    def scan_text(self, place: str, text: str, path: str = "", ai_trace: bool = False) -> None:
        for i, line in enumerate(text.splitlines(), 1):
            self.scan_line(place, i, line, path)
            if ai_trace and AI_TRACE.search(line):
                self.findings.append(Finding(place, i, "Trace of AI tooling (trailer or link)"))

    def safe(self, path: str) -> str:
        """A path that hits the blocklist is shown without the names that hit: the log must not repeat the value."""
        if not (self.block and self.block.match(path)):
            return path
        shown = "/".join("<name hidden>" if self.block.match(part) else part for part in path.split("/"))
        # An entry that spans directories is hit by no single part.
        return "<name hidden>" if self.block.match(shown.replace("<name hidden>", "/")) else shown

    def scan_mail(self, path: str, data: bytes, place: str) -> None:
        """What the transfer encoding of a mail hides: headers, bodies and attachments."""
        for text in decoded_mail(data):
            for line in text.splitlines():
                self.scan_line(place, 0, line, path)

    def scan_path(self, path: str) -> None:
        if self.block:
            for entry in self.block.match(self.allow.strip_public(path)):
                self.findings.append(Finding(self.safe(path), 0, f"Blocklist entry no. {entry} (in the file name)"))


def decode(data: bytes, charset: str | None = None) -> str | None:
    """Text of a mail part, or None for binary content."""
    if data.startswith((b"\xff\xfe", b"\xfe\xff")):
        charset = "utf-16"
    elif b"\0" in data[:8192]:
        return None
    try:
        return data.decode(charset or "utf-8", "replace")
    except LookupError:
        return data.decode("utf-8", "replace")


def decoded_mail(data: bytes):
    """Decoded headers, text parts and the text inside zipped attachments (Excel). PDF content is not read."""
    for part in email.message_from_bytes(data, policy=email.policy.default).walk():
        for name, raw in part.raw_items():
            try:
                yield str(email.policy.default.header_fetch_parse(name, raw))
            except Exception:  # a broken header is still scanned as written, with the file
                pass
        if part.is_multipart():
            continue
        payload = part.get_payload(decode=True) or b""
        if zipfile.is_zipfile(io.BytesIO(payload)):
            try:
                with zipfile.ZipFile(io.BytesIO(payload)) as archive:
                    for entry in archive.infolist():
                        if entry.file_size <= MAX_FILE_BYTES:
                            yield entry.filename
                            yield decode(archive.read(entry)) or ""
            except Exception:  # damaged or encrypted archive: unreadable like any binary file
                pass
        else:
            yield decode(payload, part.get_content_charset()) or ""


def git(*args: str, root: Path) -> bytes:
    return subprocess.run(["git", *args], cwd=root, check=True, capture_output=True).stdout


def scan_tree(scanner: Scanner, root: Path) -> int:
    files = [p for p in git("ls-files", "-z", root=root).decode("utf-8", "replace").split("\0") if p]
    count = 0
    for rel in files:
        if scanner.allow.skips_file(rel):
            continue
        scanner.scan_path(rel)
        path = root / rel
        try:
            if not path.is_file() or path.stat().st_size > MAX_FILE_BYTES:
                continue
            data = path.read_bytes()
        except OSError:
            continue
        if b"\0" in data[:8192]:
            continue  # binary
        scanner.scan_text(scanner.safe(rel), data.decode("utf-8", "replace"), rel)
        if rel.lower().endswith(".eml"):
            scanner.scan_mail(rel, data, f"{scanner.safe(rel)} (decoded)")
        count += 1
    return count


def scan_history(scanner: Scanner, root: Path, rev_range: str) -> int:
    """Commit messages and added lines of each commit in the range."""
    shas = git("rev-list", "--reverse", rev_range, root=root).decode().split()
    for sha in shas:
        short = sha[:9]
        message = git("show", "-s", "--format=%an%n%ae%n%cn%n%ce%n%B", sha, root=root).decode("utf-8", "replace")
        place = f"commit {short} (message/author)"
        head = message.split("\n", 4)
        if len(head) == 5:
            # The names of author and committer are exempt from stage 2 if their address is allowed (the owner's GitHub account,
            # whose squash commits carry the real name). The addresses, the message and stage 1 are checked as always.
            an, ae, cn, ce, body = head
            for number, (text, exempt) in enumerate(((an, scanner.allow.allows_author_name(ae)), (ae, False),
                                                      (cn, scanner.allow.allows_author_name(ce)), (ce, False)), 1):
                scanner.scan_line(place, number, text, use_blocklist=not exempt)
            scanner.scan_text(place, body, ai_trace=True)
        else:
            scanner.scan_text(place, message, ai_trace=True)
        patch = git("show", "--format=", "--unified=0", "--no-color", "--no-ext-diff", sha, root=root)
        current = ""
        in_hunk = False  # inside a hunk, "+++" is an added line that starts with "++", not a file header
        for raw in patch.decode("utf-8", "replace").split("\n"):
            if raw.startswith("diff "):
                in_hunk = False
            elif raw.startswith("@@"):
                in_hunk = True
            elif not in_hunk and raw.startswith("+++ "):
                current = raw[6:] if raw.startswith("+++ b/") else raw[4:]
            elif in_hunk and raw.startswith("+"):
                if current and scanner.allow.skips_file(current):
                    continue
                scanner.scan_line(f"commit {short} ({scanner.safe(current) or 'file'})", 0, raw[1:], current)
        changed = git("diff-tree", "--root", "-r", "-z", "--no-commit-id", "--name-only", "--diff-filter=AMR", "-M",
                      sha, root=root).decode("utf-8", "replace")
        for path in changed.split("\0"):
            if path.lower().endswith(".eml") and not scanner.allow.skips_file(path):
                data = git("show", f"{sha}:{path}", root=root)
                if len(data) <= MAX_FILE_BYTES:
                    scanner.scan_mail(path, data, f"commit {short} ({scanner.safe(path)}, decoded)")
    return len(shas)


def main(argv: list[str] | None = None) -> int:
    p = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    p.add_argument("--root", default=".", help="repository root")
    p.add_argument("--allowlist", default=None, help="allowlist file (default: tools/hygiene/allowlist.txt)")
    p.add_argument("--denylist-file", default=None, help="blocklist file (local runs); otherwise env HYGIENE_DENYLIST")
    p.add_argument("--range", default=None, help="git revision range whose commits are scanned, e.g. base..head")
    p.add_argument("--require-blocklist", action="store_true", help="exit 2 if no blocklist is available")
    args = p.parse_args(argv)

    root = Path(args.root).resolve()
    allow = Allowlist.load(Path(args.allowlist) if args.allowlist else root / "tools/hygiene/allowlist.txt")

    text = ""
    if args.denylist_file:
        text = Path(args.denylist_file).read_text(encoding="utf-8")
    elif os.environ.get("HYGIENE_DENYLIST"):
        text = os.environ["HYGIENE_DENYLIST"]
    block = Blocklist(text) if text.strip() else None
    if block is not None and block.invalid:
        print("::error title=Real-data check::Blocklist entries with an invalid regular expression: no. "
              + ", ".join(map(str, block.invalid)))
        return 2
    if block is not None and len(block) == 0:
        block = None
    if block is None:
        if args.require_blocklist:
            print("::error title=Real-data check::The private blocklist is missing (secret HYGIENE_DENYLIST empty or not set). "
                  "Stage 2 cannot run, so the check does not pass. See docs/real-data-check.md.")
            return 2
        print("::notice title=Real-data check::No private blocklist: only stage 1 (general patterns) ran.")

    scanner = Scanner(allow, block)
    files = scan_tree(scanner, root)
    commits = scan_history(scanner, root, args.range) if args.range else 0
    for label, var in (("PR title", "PR_TITLE"), ("PR body", "PR_BODY")):
        if os.environ.get(var):
            scanner.scan_text(label, os.environ[var], ai_trace=True)
    branch = os.environ.get("PR_BRANCH")
    if branch and not BRANCH_NAME.fullmatch(branch):
        scanner.findings.append(Finding("PR branch", 0, "Branch name (allowed: feature/... or fix/...)"))

    stage2 = f"{len(block)} blocklist entries" if block else "no blocklist"
    print(f"Scanned {files} files, {commits} commits; stage 1 patterns, {stage2}.")
    seen: set[str] = set()
    for f in scanner.findings:
        line = f.render()
        if line in seen:
            continue
        seen.add(line)
        if f.line and not f.place.startswith(("commit", "PR ")):
            print(f"::error file={f.place},line={f.line},title=Real-data check::{f.rule}")
        else:
            print(f"::error title=Real-data check::{line}")
        print(f"  {line}")
    if scanner.findings:
        print(f"{len(seen)} finding(s). Remove the data or, for a harmless value, add it to tools/hygiene/allowlist.txt.")
        return 1
    print("No findings.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
