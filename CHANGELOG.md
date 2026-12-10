# Changelog

All notable changes to this project are listed here. Versions follow
[Semantic Versioning](https://semver.org/).

## [0.1.0] - 2026-12-10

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

[0.1.0]: https://github.com/singhharvendra/ReportTruth/releases/tag/v0.1.0
