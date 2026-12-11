# ReportTruth

[![CI](https://github.com/singhharvendra/ReportTruth/actions/workflows/ci.yml/badge.svg)](https://github.com/singhharvendra/ReportTruth/actions/workflows/ci.yml)
[![OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/singhharvendra/ReportTruth/badge)](https://scorecard.dev/viewer/?uri=github.com/singhharvendra/ReportTruth)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

**Judge bug and security reports by their evidence, not their author.**

Open-source maintainers are flooded with bug and security reports that are incomplete,
unverifiable, or wrong, a growing share of them AI-generated. Reading each one costs hours of
volunteer time. ReportTruth has two parts:

1. **ReportTruth tool:** a GitHub Action that checks each new report for the evidence a
   maintainer needs (affected version, steps to reproduce, expected vs actual behaviour, a
   proof of concept for security claims) and politely asks the reporter for what's missing.
2. **ReportTruth Bench:** a dataset of real, publicly disclosed reports with their outcomes, to
   measure how well any triage tool (ours included) separates real reports from noise.

> **Safety rule:** ReportTruth never closes, locks or deletes anything, and it never labels a
> report "AI-generated" or "invalid". It asks for evidence. **A maintainer always decides.**

**Status: early (v0.4).** On a held-out test it commented on 3% of good reports, and most of
its comments asked for something that was really missing (preliminary: 18 comments, not yet
human-reviewed). It now asks only when a report is
near-empty or the reporter left a template field blank. The dataset is at the pilot stage. See
[Limitations](#limitations).

## Example

The output below is from the tool itself (`reporttruth triage`) on an illustrative report.

**1. Someone fills in a bug-report form and leaves two fields blank:**

> **Export to PDF crashes**
>
> **What happened?** When I export a document with images to PDF, the app crashes and closes
> immediately. It happens every time.
>
> **Version:** _No response_
>
> **Steps to reproduce:** _No response_

**2. ReportTruth replies once, asking only for what is really missing:**

> Thanks for the report. To help the maintainers reproduce it, could you add:
>
> - **Affected version:** the exact version you are using (and whether it still happens on the latest release)
>
> Also helpful, if available:
> - Error output or logs
> - Environment: your operating system and runtime
>
> You can edit the issue directly. This check runs again when you do.

It also adds the label `reporttruth/needs-info`, so the maintainer can see the report is
waiting on the reporter.

**3. What was checked** (shown in the comment, so everyone can see why):

| Check | Result | Why |
|---|---|---|
| Affected version | ❌ missing | No version found, and the "Version" field was left blank |
| Steps to reproduce | ✅ found | The blank field doesn't matter: "When I export a document with images to PDF…" describes them |
| Expected vs actual | ✅ found | A crash implies what was expected (evidence: "crashes") |
| Error output | ➖ optional | No error message or log found |
| Environment | ➖ optional | No operating system found |

**4. The reporter edits the issue** to add the version. ReportTruth checks again, updates the
**same** comment to say thanks, and removes the label.

**When it stays silent:** the same report written as free text, with no form, gets no comment.
The rules can't be sure what free text leaves out, so they don't ask (see
[Limitations](#limitations)). A live run of an earlier version on this repository is in
[issue #9](https://github.com/singhharvendra/ReportTruth/issues/9).

The issue stays open throughout. A maintainer decides what happens next.

---

## Architecture

![ReportTruth architecture: the GitHub Action pipeline on top, the benchmark dataset and evaluation pipeline below, with the benchmark scoring the tool](docs/architecture.svg)

ReportTruth has two independent pipelines. The benchmark measures the tool, and it can
measure any other triage tool the same way.

### Tool (GitHub Action)

A Docker container action that runs a .NET 10 command-line app on every `opened`, `edited`
or `reopened` issue event.

| Step | Component | What it does |
|---|---|---|
| 1. Read | `ActionRunner` ([ReportTruth.GitHub](tool/src/ReportTruth.GitHub)) | Reads the event payload and action inputs (`label-prefix`, `require-repro-link`, `ask-on`, `add-labels`, `dry-run`) |
| 2. Clean | `IssueText` ([ReportTruth.Core](tool/src/ReportTruth.Core)) | Removes issue-template text: HTML comments, unfilled fields, `_No response_`, checklists and headings |
| 3. Classify | `Triage` | Labels the report as bug, security, feature or question. Features and questions are not checked. |
| 4. Check | `Triage` | Runs rule-based checks: affected version, steps to reproduce, expected vs actual behaviour, error output, environment, and, for security claims, proof of concept and impact. Each finding records its reason and the evidence. |
| 5. Write | `CommentRenderer` | Writes one polite comment listing only what is missing, with a "What was checked" table |
| 6. Plan | `Planner` | Works out the minimum changes: create or update the comment (found by a hidden marker), add or remove `reporttruth/` labels |
| 7. Apply | `GitHubIssueApi` | Calls the GitHub REST API, or only logs the plan in dry-run mode |

**Safety by design:** `Planner` can only produce four kinds of action: create comment, update
comment, add labels, remove label. There is no code path that closes, locks or deletes an
issue, and a test checks this. Labels without the `reporttruth/` prefix are never touched.

Outputs: `verdict` (`complete`, `needs-info`, `empty`, `not-applicable`) and `kind`, so later
workflow steps can use the result.

### Benchmark (ReportTruth Bench)

| Stage | Location | What it does |
|---|---|---|
| Sources | — | HackerOne publicly disclosed reports, GitHub issues with maintainer labels, curl CVE advisories (OSV format), the Hugging Face HackerOne dataset |
| Fetch | [`dataset/*.py`](dataset/) | Collects metadata and labels within rate limits |
| Index | [`dataset/index/`](dataset/index/) | One row per report: IDs, platform state, CWE, fix commits. No report bodies; reporters are never named. |
| Label | [`dataset/LABELING.md`](dataset/LABELING.md) | Validity, invalid reason and documented AI involvement (never guessed from writing style), with human review |
| Execute | [`bench/exec/`](bench/exec/) | Builds the project at the vulnerable and fixed commits with AddressSanitizer, then runs the check in a network-less, throwaway container with all capabilities dropped. Results are `differential` (behaviour differs) or `sanitizer-confirmed` (a memory error on the vulnerable build only). |
| Evaluate | — | T1 validity triage, T2 execution validation, T3 invalid-reason classification, always against a random baseline |

The full dataset design is in [DATASET_PLAN.md](DATASET_PLAN.md).

## Use the GitHub Action

Add `.github/workflows/reporttruth.yml` to your repository:

```yaml
name: ReportTruth
on:
  issues:
    types: [opened, edited, reopened]
permissions:
  issues: write          # the only permission it needs
jobs:
  triage:
    runs-on: ubuntu-latest
    steps:
      - uses: singhharvendra/ReportTruth/tool@5748f1c7a096f8d01a512514d075d1309c2775ec # v0.4.0
        with:
          # dry-run: "true"   # optional: log what it would post, post nothing
```

**Try it first if you like:** with `dry-run: "true"` nothing is posted; the workflow logs show
what it would have done.

**Why it's safe to add:**
- **Pinned and immutable.** The line above pins a full commit SHA, so new commits to this
  repository never change what runs in yours. Each release uses a versioned container image
  that is never overwritten, with signed build provenance you can check:
  `gh attestation verify oci://ghcr.io/singhharvendra/reporttruth:0.4.0 --owner singhharvendra`
- **Least privilege.** It needs only `issues: write`: no code, secrets or pull-request access.
- **No outside calls.** It talks only to the GitHub API. No AI service, no telemetry.
- **Cannot close.** It can only create or update its own comment and add or remove
  `reporttruth/` labels, and a test enforces this.
- **Checked continuously.** CI runs the tests on every change, dependencies are pinned by
  digest and updated through reviewed Dependabot pull requests, and
  [OpenSSF Scorecard](https://scorecard.dev/viewer/?uri=github.com/singhharvendra/ReportTruth)
  rates the repository's security practices.

No configuration, no AI key and no account needed. What happens on each new or edited issue:

| The report is… | ReportTruth… |
|---|---|
| Complete | Says nothing |
| Missing required information | Posts **one** comment listing exactly what to add, plus the label `reporttruth/needs-info`. The comment updates when the reporter edits the issue. |
| Empty (only template text) | Asks for a description. Label `reporttruth/empty`. |
| A security claim | Also asks for a proof of concept and points to private reporting. Label `reporttruth/security-claim`. |
| A feature request or question | Not checked |

Every comment includes a **"What was checked"** table with the reason and evidence for each
check. The Action only touches labels that start with `reporttruth/`.

See the [Example](#example) above for a real comment.

Details, options and the command-line tool: [tool/README.md](tool/README.md).

## What we found so far

From public data only (details in [research/](research/)):

- **Maintainer "AI slop" labels record provenance, not correctness.** Of 7 issues labelled as
  AI slop in our sample, only 1 was clearly invalid. One Godot report labelled *spam* because AI
  wrote it described a real deadlock **whose fix was later merged**.
  ([github_issues_pilot.md](research/github_issues_pilot.md))
- **The AI-era report flood is heavily concentrated.** In 18 open-source HackerOne programs,
  curl alone accounts for almost all invalid reports from 2024 to 2026.
  ([h1_ai_era.md](research/h1_ai_era.md))
- **Most popular repos don't label rejected issues at all.** Only 26% of 50 randomly sampled
  popular repositories do. Most junk is closed silently.
  ([gh_pilot_counts.md](research/gh_pilot_counts.md))
- **A maintainer's regression test is not a crash reproduction.** We rebuilt curl before and
  after the fix for CVE-2023-38545 in a network-less sandbox. The test separates the two builds,
  but AddressSanitizer saw no memory error, so "reproduced" needs two separate labels.
  ([execution_pilot.md](research/execution_pilot.md))

## Repository layout

| Folder | Contents |
|---|---|
| [`tool/`](tool/) | The .NET 10 triage engine, CLI and GitHub Action (33 tests) |
| [`dataset/`](dataset/) | Fetchers, labelling guide, and index files: report IDs, labels and metadata only |
| [`bench/`](bench/) | Sandboxed execution harness (vulnerable vs fixed builds) |
| [`research/`](research/) | Pilot studies, feasibility notes and findings, with sources |
| [`docs/`](docs/) | Architecture diagram |
| [`SECURITY.md`](SECURITY.md), [`CHANGELOG.md`](CHANGELOG.md) | Security policy and release notes |
| [`PROJECT_SPEC.md`](PROJECT_SPEC.md) | Design: principles, scope, architecture |
| [`DATASET_PLAN.md`](DATASET_PLAN.md) | Dataset design: schema, labelling protocol, tasks |

**Data policy:** the dataset publishes report IDs, labels and fetchers. It never publishes
report bodies, and reporters are never named.

## Build and test

Requires the .NET 10 SDK. Docker is only needed for the Action image and the execution harness.

```powershell
cd tool
dotnet test
```

```powershell
'{"title":"App crashes","body":"It crashes when I click save in the editor."}' | dotnet run --project src/ReportTruth.Cli -- triage --format comment
```

## Limitations

- **It asks rarely, by design.** Guessing from free text what a report lacks was wrong too
  often: v0.1.0–v0.3.0 commented on 42%, 27% and 21% of good issues, and 4–8 in 10 of those
  asks were for something already there. v0.4.0 asks only on explicit evidence (a near-empty
  report or a blank template field). On 60 repositories it had never seen, it commented on
  3.3% of accepted and 8.3% of rejected issues, and 3 of its 18 asks were unnecessary
  ([results](research/heldout_eval4_results.md); earlier rounds:
  [1](research/heldout_eval_results.md), [2](research/heldout_eval2_results.md),
  [3](research/heldout_eval3_results.md)). That is few asks, so the uncertainty is wide, and
  the audit was not done by a human.
- **It misses many incomplete reports.** A report written as free text that leaves out the
  version or steps gets no comment unless a template field was left blank. `ask-on: inferred`
  restores the older behaviour (about 20% of good issues get a comment, many unnecessary).
- The checks are rule-based. They can't tell whether a complete report is correct.
- Completeness checking for issues also exists elsewhere (see
  [name_and_overlap_2026-12-10.md](research/name_and_overlap_2026-12-10.md)). ReportTruth adds
  the benchmark and evidence-based verification.

## Contributing

Issues and feedback are welcome, especially from maintainers who receive bug or security
reports. Please use synthetic examples, never real undisclosed vulnerability details.
To report a vulnerability in ReportTruth itself, see [SECURITY.md](SECURITY.md).

## License

- **Code and documentation:** [MIT](LICENSE)
- **Dataset labels and annotations (ReportTruth Bench):** [CC BY 4.0](dataset/LICENSE.md).
  Third-party records referenced by the index remain under their sources' terms.
