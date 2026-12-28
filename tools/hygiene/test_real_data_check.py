"""Tests of the real-data check. Fixtures are built at run time from pieces, so this file itself contains
no value the check would flag. Run: python3 -m unittest discover -s tools/hygiene"""
import base64
import contextlib
import io
import os
import subprocess
import tempfile
import unittest
import zipfile
from email.message import EmailMessage
from pathlib import Path

import real_data_check as r


def iban(country="DE", bban="370400440532013000"):
    check = 98 - int(("".join(str(int(c, 36)) for c in bban + country) + "00")) % 97
    return f"{country}{check:02d}{bban}"


def run_check(files, extra=(), env=None, commits=None, author=("t", "t@example.com")):
    with tempfile.TemporaryDirectory() as d:
        root = Path(d)
        subprocess.run(["git", "init", "-q"], cwd=root, check=True)
        for name, content in files.items():
            p = root / name
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_text(content, encoding="utf-8")
        git = ["git", "-c", "user.name=t", "-c", "user.email=t@example.com"]
        subprocess.run(["git", "add", "-A"], cwd=root, check=True)
        subprocess.run([*git, "commit", "-qm", "base"], cwd=root, check=True)
        git = ["git", "-c", f"user.name={author[0]}", "-c", f"user.email={author[1]}"]
        for message, name, content in commits or []:
            (root / name).write_text(content, encoding="utf-8")
            subprocess.run(["git", "add", "-A"], cwd=root, check=True)
            subprocess.run([*git, "commit", "-qm", message], cwd=root, check=True)
        out = io.StringIO()
        old = {k: os.environ.pop(k, None) for k in ("HYGIENE_DENYLIST", "PR_TITLE", "PR_BODY", "PR_BRANCH")}
        os.environ.update(env or {})
        try:
            with contextlib.redirect_stdout(out):
                code = r.main(["--root", str(root), *extra])
        finally:
            for k in ("HYGIENE_DENYLIST", "PR_TITLE", "PR_BODY", "PR_BRANCH"):
                os.environ.pop(k, None)
                if old[k] is not None:
                    os.environ[k] = old[k]
        return code, out.getvalue()


class Stage1(unittest.TestCase):
    def test_clean_repo_passes(self):
        code, _ = run_check({"a.txt": "Invoice 000001-01012026, value 1234.56 EUR, example@example.com"})
        self.assertEqual(code, 0)

    def test_valid_iban_is_found_with_and_without_spaces(self):
        v = iban()
        spaced = " ".join(v[i:i + 4] for i in range(0, len(v), 4))
        for text in (v, spaced):
            code, out = run_check({"a.txt": f"IBAN: {text}"})
            self.assertEqual(code, 1, out)
            self.assertIn("a.txt:1: IBAN", out)
            self.assertNotIn(v, out)

    def test_invalid_checksum_is_not_an_iban(self):
        v = iban()
        bad = v[:-1] + ("1" if v[-1] != "1" else "2")
        code, _ = run_check({"a.txt": bad})
        self.assertEqual(code, 0)

    def test_eori_email_phone(self):
        files = {
            "a.txt": "EORI " + "DE" + "123456789",
            "b.txt": "mail " + "max.mustermann" + "@" + "firma.de",
            "c.txt": "tel " + "+49 221 " + "1234567",
            "d.txt": "tel " + "0221 " + "1234567",
        }
        for name, content in files.items():
            code, out = run_check({name: content})
            self.assertEqual(code, 1, (name, out))

    def test_ids_with_dashes_are_not_phone_numbers(self):
        code, _ = run_check({"a.txt": "E_EXP_DAT_000001-01012026_20270105103544.xml and 000001-01012026"})
        self.assertEqual(code, 0)

    def test_allowlist_value_domain_and_file(self):
        mail = "info" + "@" + "partner.example"
        allow = ["# c", mail, "domain:neutral.test", "file:samples/*"]
        files = {
            "tools/hygiene/allowlist.txt": "\n".join(allow),
            "a.txt": mail + " and x" + "@" + "sub.neutral.test",
            "samples/s.txt": "DE" + "123456789",
        }
        code, out = run_check(files)
        self.assertEqual(code, 0, out)

    def test_placeholder_domains_are_fine(self):
        code, _ = run_check({"a.txt": "a@example.org b@users.noreply.github.com"})
        self.assertEqual(code, 0)



def mail_with(attachment, maintype="text", subtype="csv"):
    message = EmailMessage()
    message["Subject"] = "Order"
    message.set_content("see attachment")
    message.add_attachment(attachment, maintype=maintype, subtype=subtype, filename="order.bin", cte="base64")
    return message.as_string()


class AiTrace(unittest.TestCase):
    def test_trailer_in_commit_message_and_pr_text_but_not_in_files(self):
        trailer = "Co-Authored-By: Claude <noreply@" + "anthropic" + ".com>"
        code, out = run_check({"README.md": "Written with the help of Claude, see below."})
        self.assertEqual(code, 0, out)
        code, out = run_check({"a.txt": "x"}, extra=["--range", "HEAD~1..HEAD"],
                              commits=[("work\n\n" + trailer, "b.txt", "y")])
        self.assertEqual(code, 1)
        self.assertIn("Trace of AI tooling", out)
        code, out = run_check({"a.txt": "x"}, env={"PR_BODY": "https://claude" + ".ai/code/session_1"})
        self.assertEqual(code, 1)

    def test_every_known_form_of_the_note_is_found(self):
        for text in ("Generated by " + "Claude Code", "_Generated by " + "[Claude Code](x)_", "Generated with " + "Claude",
                     "https://claude" + ".com/claude-code", "<https://www.claude" + ".ai>",
                     "<!-- claude-projects" + "-attribution: {} -->"):
            self.assertEqual(run_check({"a.txt": "x"}, env={"PR_BODY": text})[0], 1, text)

    def test_text_about_the_tool_is_no_trace(self):
        for text in ("Add the rules as CLAUDE.md", "Lock branches that start with claude/", "Update .claude/settings.json"):
            self.assertEqual(run_check({"a.txt": "x"}, env={"PR_TITLE": text})[0], 0, text)


class BranchName(unittest.TestCase):
    def test_allowed_names_pass(self):
        for name in ("feature/code-signing", "fix/order-number", "dependabot/nuget/System.CommandLine-3.0.1"):
            code, out = run_check({"a.txt": "x"}, env={"PR_BRANCH": name})
            self.assertEqual(code, 0, out)

    def test_other_names_fail(self):
        for name in ("claude/project-thread-1", "main", "feature/", "features/x", "my-feature/x"):
            code, out = run_check({"a.txt": "x"}, env={"PR_BRANCH": name})
            self.assertEqual(code, 1, name)
            self.assertIn("Branch name", out)


class Stage2(unittest.TestCase):
    SECRET = "Zebrafink" + "Werke"

    def test_hit_names_file_line_and_entry_number_but_never_the_value(self):
        env = {"HYGIENE_DENYLIST": f"# c\n\nnothing-here\n{self.SECRET}\n"}
        code, out = run_check({"a.txt": "x\nCustomer " + self.SECRET.lower() + " GmbH"}, env=env)
        self.assertEqual(code, 1)
        self.assertIn("a.txt:2: Blocklist entry no. 2", out)
        self.assertNotIn(self.SECRET.lower(), out.lower())

    def test_word_entry_matches_whole_words_only(self):
        env = {"HYGIENE_DENYLIST": "word:Anker"}
        self.assertEqual(run_check({"a.txt": "Ankerchen und Ankerwarte"}, env=env)[0], 0)
        self.assertEqual(run_check({"a.txt": "Firma anker GmbH"}, env=env)[0], 1)

    def test_regex_entry(self):
        env = {"HYGIENE_DENYLIST": r"re:rechnung\s+\d{6}-\d{8}"}
        self.assertEqual(run_check({"a.txt": "Rechnung 000001-01012026"}, env=env)[0], 1)

    def test_iban_entry_matches_with_or_without_blanks(self):
        v = iban("DE", "123456780000000001")
        spaced = " ".join(v[i:i + 4] for i in range(0, len(v), 4))
        env = {"HYGIENE_DENYLIST": spaced}
        code, out = run_check({"a.txt": "acct " + v}, env=env)
        self.assertEqual(code, 1, out)

    def test_file_name_and_commit_history_and_pr_text(self):
        env = {"HYGIENE_DENYLIST": self.SECRET, "PR_BODY": "see " + self.SECRET}
        code, out = run_check({self.SECRET + ".txt": "x"}, env=env)
        self.assertEqual(code, 1)
        self.assertIn("in the file name", out)
        self.assertIn("PR body", out)
        self.assertNotIn(self.SECRET, out)

        env = {"HYGIENE_DENYLIST": self.SECRET}
        code, out = run_check({"a.txt": "x"}, extra=["--range", "HEAD~1..HEAD"], env=env,
                              commits=[("msg " + self.SECRET, "b.txt", "y")])
        self.assertEqual(code, 1)
        self.assertIn("message/author", out)
        # a value that was added and removed again stays visible in the commit that added it
        env = {"HYGIENE_DENYLIST": self.SECRET}
        code, out = run_check({"a.txt": "x"}, extra=["--range", "HEAD~2..HEAD"], env=env,
                              commits=[("add", "b.txt", self.SECRET), ("remove", "b.txt", "clean")])
        self.assertEqual(code, 1)
        self.assertIn("b.txt", out)

    def test_author_name_is_exempt_only_for_a_listed_address(self):
        email = "1+owner@users.noreply.github.com"
        allow = {"tools/hygiene/allowlist.txt": f"blocklist-author-email:{email}\n"}
        env = {"HYGIENE_DENYLIST": "word:" + self.SECRET}
        extra = ["--range", "HEAD~1..HEAD"]
        # listed address: the name of the author is not checked against the blocklist
        code, out = run_check(allow, extra=extra, env=env, author=(self.SECRET, email), commits=[("msg", "b.txt", "y")])
        self.assertEqual(code, 0, out)
        # same name with another address: found
        code, out = run_check(allow, extra=extra, env=env, author=(self.SECRET, "2+other@users.noreply.github.com"),
                              commits=[("msg", "b.txt", "y")])
        self.assertEqual(code, 1)
        # listed address, but the name is in the commit message: found
        code, out = run_check(allow, extra=extra, env=env, author=("owner", email),
                              commits=[("by " + self.SECRET, "b.txt", "y")])
        self.assertEqual(code, 1)
        # listed address, but the name is in a committed line: found
        code, out = run_check(allow, extra=extra, env=env, author=(self.SECRET, email),
                              commits=[("msg", "b.txt", self.SECRET)])
        self.assertEqual(code, 1)

    def test_public_strings_and_files_are_exempt_from_the_blocklist(self):
        name = self.SECRET
        allow = f"blocklist-ignore:https://example.test/{name}\nblocklist-skip-file:LICENSE"
        files = {"tools/hygiene/allowlist.txt": allow, "LICENSE": f"(c) {name}",
                 "a.txt": f"see https://example.test/{name}"}
        code, out = run_check(files, env={"HYGIENE_DENYLIST": name})
        self.assertEqual(code, 0, out)
        code, _ = run_check({**files, "b.txt": f"customer {name}"}, env={"HYGIENE_DENYLIST": name})
        self.assertEqual(code, 1)

    def test_base64_mail_attachment_is_decoded(self):
        env = {"HYGIENE_DENYLIST": self.SECRET}
        sheet = io.BytesIO()
        with zipfile.ZipFile(sheet, "w", zipfile.ZIP_DEFLATED) as archive:
            archive.writestr("xl/sharedStrings.xml", f"<t>{self.SECRET}</t>")
        for mail in (mail_with(f"name;{self.SECRET}".encode()), mail_with(f"name;{self.SECRET}".encode("utf-16")),
                     mail_with(sheet.getvalue(), "application", "octet-stream")):
            self.assertNotIn(self.SECRET, mail)
            code, out = run_check({"order.eml": mail}, env=env)
            self.assertEqual(code, 1, out)
            self.assertIn("order.eml (decoded)", out)
            self.assertNotIn(self.SECRET, out)

    def test_base64_mail_that_was_removed_again_is_found_in_its_commit(self):
        code, out = run_check({"a.txt": "x"}, extra=["--range", "HEAD~2..HEAD"], env={"HYGIENE_DENYLIST": self.SECRET},
                              commits=[("add", "b.eml", mail_with(self.SECRET.encode())), ("remove", "b.eml", "clean")])
        self.assertEqual(code, 1, out)
        self.assertIn("b.eml, decoded", out)

    def test_added_line_starting_with_plus_signs_is_checked(self):
        line = "++ " + self.SECRET
        code, out = run_check({"a.txt": "x"}, extra=["--range", "HEAD~2..HEAD"], env={"HYGIENE_DENYLIST": self.SECRET},
                              commits=[("add", "b.txt", line), ("remove", "b.txt", "clean")])
        self.assertEqual(code, 1, out)
        self.assertIn("(b.txt)", out)

    def test_name_written_as_one_word_is_found_in_two(self):
        env = {"HYGIENE_DENYLIST": self.SECRET}
        for text in ("Zebrafink Werke", "Zebrafink-Werke", "zebrafink_werke"):
            self.assertEqual(run_check({"a.txt": text}, env=env)[0], 1, text)

    def test_listed_directory_name_is_not_shown(self):
        iban_line = "IBAN " + iban()
        code, out = run_check({f"{self.SECRET}/sub/a.txt": iban_line}, env={"HYGIENE_DENYLIST": self.SECRET})
        self.assertEqual(code, 1)
        self.assertIn("<name hidden>/sub/a.txt", out)
        self.assertNotIn(self.SECRET, out)

    def test_missing_blocklist_fails_when_required(self):
        code, out = run_check({"a.txt": "x"}, extra=["--require-blocklist"])
        self.assertEqual(code, 2)
        self.assertIn("blocklist is missing", out)

    def test_invalid_regex_reports_only_the_number(self):
        env = {"HYGIENE_DENYLIST": "ok\nre:(" + self.SECRET}
        code, out = run_check({"a.txt": "x"}, env=env)
        self.assertEqual(code, 2)
        self.assertIn("no. 2", out)
        self.assertNotIn(self.SECRET, out)


if __name__ == "__main__":
    unittest.main()
