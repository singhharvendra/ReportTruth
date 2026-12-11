# Changelog

All notable changes to this project are listed here. Versions follow
[Semantic Versioning](https://semver.org/).

## [0.2.0] - 2026-12-10

Fixes from a held-out evaluation on 180 accepted issues, where v0.1.0 asked for information
that was already present in 82% of its comments. On a new held-out sample, v0.2.0 comments on
27% of accepted issues (v0.1.0: 42%) and about half of its asks are still unnecessary, so
dry-run remains recommended. See `research/heldout_eval2_results.md`.

### Changed
- Expected vs actual: a described failure (an error, "fails", "no longer works", "X instead of
  Y") now implies the expected behaviour. Security reports are no longer asked for it.
- Headings: bold lines (`**Expected behavior**`), italic labels and `Label:` lines are read as
  sections.
- Version: dated builds (`2026_05_30`), commit references (`develop @ 5ab62913`), "latest
  release" and "version 12" are accepted.
- Steps: unnumbered "Steps to reproduce:" sections, one-line commands and steps described in a
  sentence are accepted.
- Reports mostly in a non-Latin script are not judged on English wording, and short Chinese,
  Japanese or Korean reports are no longer counted as empty.

### Added
- Report kinds `documentation` and `task` (chores, refactors, CI, tests). They are not checked,
  and an explicit title prefix such as `[Docs]` or `chore:` overrides a template's `bug` label.



First release.

### Added
- GitHub Action that checks new and edited issues for the evidence maintainers need:
  affected version, steps to reproduce, expected vs actual behaviour, error output,
  environment, and, for security claims, proof of concept and impact.
- One comment per issue, updated in place, with a "What was checked" table.
- `reporttruth/needs-info`, `reporttruth/empty` and `reporttruth/security-claim` labels.
- `dry-run`, `label-prefix`, `require-repro-link` and `add-labels` inputs; `verdict` and
  `kind` outputs.
- `reporttruth` CLI: `triage`, `replay` and `action` commands.
- Prebuilt container image `ghcr.io/singhharvendra/reporttruth:0.1.0` with signed build
  provenance.

### Safety
- No code path closes, locks or deletes issues; a test enforces this.
- Only labels with the `reporttruth/` prefix are ever changed.

[0.2.0]: https://github.com/singhharvendra/ReportTruth/releases/tag/v0.2.0
[0.1.0]: https://github.com/singhharvendra/ReportTruth/releases/tag/v0.1.0
