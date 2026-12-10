# ReportTruth: Design

## Summary

ReportTruth checks bug and security reports against their evidence. It has two parts:

- **ReportTruth Bench:** a dataset of publicly disclosed reports with their outcomes, used to
  measure how well a triage tool separates valid reports from invalid ones.
- **ReportTruth (tool):** a GitHub Action that checks new reports for the evidence maintainers
  need and asks the reporter for what is missing.

## Problem

- curl: fewer than 5% of 2025 bug-bounty reports were valid, and the bounty ended in January
  2026. Its maintainers publish an archive of AI-generated reports
  ([gist](https://gist.github.com/bagder/07f7581f6e3d78ef37dfbfc81fd1d1cd)).
- QEMU: one reporter filed 125+ reports in under 10 minutes
  ([Phoronix](https://phoronix.com/news/AI-DoS-Attack-Maintainers)).
- Volunteers securing open-source software are being spammed by AI agents
  ([Axios, Mar 2026](https://axios.com/2026/03/10/ai-agents-spam-the-volunteers-securing-open-source-software)).
- Maintainers rejected 23.53% of AI-generated reproducers vs 5.14% of others
  ([Liu et al., arXiv 2611.25605](https://arxiv.org/pdf/2611.25605)).
- OpenSSF lists best practices for maintainers facing AI-generated reports as an open work item
  ([wg-vulnerability-disclosures #178](https://github.com/ossf/wg-vulnerability-disclosures/issues/178)).

There is no public answer key for checking whether automated report validators are right.

## Principles

1. **Evidence, not authorship.** Reports are judged by what they show (version, steps, output,
   reproduction), never by who or what wrote them.
2. **A human decides.** The tool never closes, locks, deletes or edits issues.
3. **Explain every result.** Each check shows its reason and evidence.
4. **Quiet by default.** Complete reports get no comment; incomplete ones get one comment,
   updated in place.
5. **Useful without AI.** All v1 checks are rule-based. Any model is optional.
6. **Public data only.** No report bodies are redistributed, and reporters are never named.
7. **Untrusted code only in a sandbox:** network-less, throwaway containers with resource limits.

## Scope

**Dataset**
- Sources: HackerOne open-source programs (curl first) and GitHub issues with
  maintainer-applied labels. Public, disclosed data only.
- Labels: validity, invalid reason, documented AI involvement, proof-of-concept presence,
  affected versions and commits.
- Execution subset: reports rebuilt at vulnerable and fixed versions. Results are labelled
  `differential` (behaviour differs) or `sanitizer-confirmed` (a sanitizer reports an error on
  the vulnerable build only).
- Tasks: T1 validity triage, T2 execution validation, T3 invalid-reason classification.

**Tool**
- v1: completeness checks (version, steps, expected vs actual, proof of concept for security
  claims), one comment, `reporttruth/` labels.
- v2: sandboxed reproduction with differential and sanitizer evidence.

**Out of scope**
- Closing or rejecting reports automatically.
- Detecting whether text was written by AI.
- Pull-request filtering, fixing bugs, and finding new vulnerabilities.

## Architecture

![Architecture](docs/architecture.svg)

```
Dataset
  public sources → fetchers → index (IDs, labels, metadata; no bodies) → labels
  execution subset: containers @vulnerable / @fixed → runner → results
  evaluation: tasks T1–T3, metrics, random baseline

Tool
  GitHub issue event → Action (Docker) → classify → completeness checks
  → plan (comment + labels only) → GitHub API
```

| Component | Technology |
|---|---|
| Dataset pipeline | Python |
| Tool | .NET 10: `ReportTruth.Core` (checks), `ReportTruth.GitHub` (planning and API), `ReportTruth.Cli` |
| GitHub Action | Docker container action running the .NET CLI |
| Execution harness | Docker, network-less, AddressSanitizer builds |

## Current components

| Component | State |
|---|---|
| HackerOne metadata fetcher and index (18 open-source programs) | Done |
| curl CVE index linked to reports and fix commits | Done |
| GitHub issues pilot (labels, counts, 100-issue precision sample) | Done |
| Labelling guide | v0.1 |
| Execution harness (curl, vulnerable vs fixed, ASan) | Pilot: 1 CVE |
| Tool v0.1 (checks, CLI, GitHub Action, 33 tests) | Done |

Results are in [research/](research/).

## Repository layout

```
README.md          overview and usage
PROJECT_SPEC.md    this design document
DATASET_PLAN.md    dataset schema, labelling protocol, tasks
dataset/           fetchers, labelling guide, index files
bench/             execution harness
research/          pilot studies and findings
tool/              .NET tool and GitHub Action
```

## Sources

- SlopCheck: https://github.com/GaganGanesh98/SlopCheck
- Zheng et al., invalid bug bounty reports: https://arxiv.org/html/2511.18608v1
- Liu et al., AI in OSS bug reporting: https://arxiv.org/pdf/2611.25605
- OpenSSF #178: https://github.com/ossf/wg-vulnerability-disclosures/issues/178
- curl AI slop archive: https://gist.github.com/bagder/07f7581f6e3d78ef37dfbfc81fd1d1cd
- AXE: https://arxiv.org/html/2602.14345v1 · CVE-Genie: https://arxiv.org/html/2509.01835v1 ·
  SEC-bench: https://arxiv.org/pdf/2506.11791v2 · Linux kernel reproducers: https://arxiv.org/pdf/2611.34142
- ARVO: https://github.com/n132/arvo
- Google BRT Agent: https://arxiv.org/html/2502.01821v2
- Metabase Repro-Bot: https://metabase.com/blog/reprobot-github-issue-triage-agent
