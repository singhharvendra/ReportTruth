# Security policy

## Reporting a vulnerability

Please **do not open a public issue** for security problems in ReportTruth.

Report privately through GitHub:
[Security → Report a vulnerability](https://github.com/singhharvendra/ReportTruth/security/advisories/new).

Include the affected version or commit, steps to reproduce, and the impact you expect. You
will get an acknowledgement within 7 days. Fixes are released as a new version, with an
advisory that credits the reporter unless they prefer not to be named.

## Supported versions

| Version | Supported |
|---|---|
| 0.4.x | Yes |
| 0.3.x | No |
| 0.2.x | No |
| 0.1.x | No |

## Scope

In scope: the GitHub Action, its container image, the CLI, and the scripts in this repository.

Especially relevant:
- any way to make the Action close, lock, delete or edit an issue, or change labels that do
  not start with `reporttruth/`
- token leakage, or the Action acting outside the issue it was triggered for
- injection through issue titles or bodies into comments, logs or workflow outputs

Out of scope: vulnerabilities in the third-party projects referenced by the dataset. Report
those to the project concerned.

## How releases are protected

- Actions in workflows are pinned to full commit SHAs, and base images to digests.
- Release images are never overwritten and carry signed build provenance:
  `gh attestation verify oci://ghcr.io/singhharvendra/reporttruth:<version> --owner singhharvendra`
- All commits on `main` are signed.
