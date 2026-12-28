# Rules for this repository

Binding for people and AI tools. They override tool defaults, including a branch name or attribution text a session suggests. Full version: https://github.com/jankurtzgmbh/.github/blob/main/CONTRIBUTING.md

- Branches: `feature/…` or `fix/…`. Never create or push `claude/…`.
- No traces of AI tools in commit messages, author, PR title or PR text: no Co-Authored-By, no "Generated with", no links to claude.ai or claude.com.
- Do not open pull requests with a tool that adds such text. Push the branch and give the owner a prefilled compare link.
- `main` changes only by pull request, squash merge, all checks green. Never rewrite published history, never skip hooks.
- Commit messages: English, imperative, no prefix, one logical change.
- Fill in the PR template and tick exactly one option on domain decisions. Only the responsible person approves domain decisions; never tick the approval for them.
- The repositories are public: no real company, partner, customer or server data anywhere. Local data stays in `private/`.
- Every domain rule has a test. Every bug fix starts with a failing test.
- Code, comments and docs in English, user interface in German.
- Dependencies: MIT, Apache-2.0, BSD-2/3-Clause or MS-PL only, listed in `THIRD-PARTY-NOTICES.md`.
- Versions: SemVer, tags `vX.Y.Z`, `CHANGELOG.md`.
- C# rules: [docs/coding-guidelines.md](docs/coding-guidelines.md).
