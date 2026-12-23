# Releases and versions

## Version numbers

The project uses [Semantic Versioning](https://semver.org/): `MAJOR.MINOR.PATCH`, for example `0.5.1`. While the major number is 0 the program is not yet in productive use; the first productive release is `1.0.0`. A suffix marks a pre-release (`0.6.0-rc.1`).

The **Git tag** is the only source of the version: the tag `v0.5.1` produces version `0.5.1`. Nothing in the repository carries a version number that has to be edited by hand.

| Build | Version | Where it shows |
|-------|---------|----------------|
| Release (tag `v0.5.1`) | `0.5.1` | `ZollAusfuhr.Cli --version`, file properties of the binaries, `applicationVersion` of every export log entry |
| Build without a tag (development, CI) | `0.0.0-dev` (`--version` adds the commit: `0.0.0-dev+<commit>`) | the same places; such a build is never a release |
| Run of the release workflow by hand | `0.0.0-manual.<run number>` | a test of the workflow, creates no release |

The version is set at build time with `-p:Version=…` (default in `Directory.Build.props`). The command line prints it with `--version`; the export log writes the version without the commit.

## Publishing a release

1. Make sure `main` contains what is to be released and the CHANGELOG has the entries (move `[Unreleased]` to the new version).
2. Create the tag on a commit of `main` and push it: `git tag v0.5.1 && git push origin v0.5.1`.
3. The workflow `Release` runs. First the job `gate` requires that the workflows `CI`, `CodeQL` and `Real-data check` have finished successfully for exactly the tagged commit (they run on every push to `main`; the gate waits up to 40 minutes for runs still in progress and fails if one is missing or red). Without it nothing is built. It then checks the tag (`v<major>.<minor>.<patch>[-suffix]`, commit must be on `main`), builds the command line tool and the desktop application with that version and checks that both carry it. The job `sign` then waits for the reviewer of the environment `signing`, signs the binaries and checks the signatures.
4. The job `release` creates the GitHub release `Zoll-Ausfuhr 0.5.1` with `ZollAusfuhr-desktop-0.5.1.zip` and `ZollAusfuhr-cli-0.5.1.zip`, a SHA-256 file for each and generated release notes.

A version with a suffix is marked as a pre-release and is never “latest”. “Latest” is the newest release without a suffix; a later automatic update can rely on that.

A wrong release is corrected by a new version, not by moving the tag. A broken release is marked as a pre-release or deleted in GitHub, then the next patch version is published.

## Release gate

The gate is a mechanical check, not a replacement for the domain review: that review is the PR rule (“Domain review” check and the customs officer's approval in the PR text), which a commit on `main` has already passed. If a check fails on a commit, fix it on `main` and tag the new commit; a red check can also be re-run in GitHub, the gate then sees the new result. A run of the workflow by hand is gated the same way.

A run of the workflow by hand signs both programs too; the archives are then the artifact `signed` of the run.

## Using a package

- The computer needs Windows 10 (2004 or later) or Windows 11, x64, and the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64), which also runs the command line tool.
- Before extracting a downloaded archive, open its properties and allow the file („Zulassen“), then extract it into a folder of its own. An update replaces the whole folder; configuration and data are not in it.
- **Update all workplaces that share a configuration folder at the same time.** A newer version may write values into `tenant.json`, `global.json` or a layout profile that an older one does not know; reading is strict (ADR 0004), so the older version then refuses the file and the tenant cannot be used there. The CHANGELOG names such values.
- The desktop application needs the configuration folder: a shortcut to `ZollAusfuhr.Desktop.exe --config "<folder>"`, or the environment variable `ZOLLAUSFUHR_CONFIG`.

## Not yet covered

- An installer and the automatic update are planned (threat model T10) and will use the version of the release.
