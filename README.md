# ReportTruth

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

**Status: early (v0.1).** The tool works and is tested. The dataset is at the pilot stage. See
[Limitations](#limitations).

---

## Use the GitHub Action

Add `.github/workflows/reporttruth.yml` to your repository:

```yaml
name: ReportTruth
on:
  issues:
    types: [opened, edited, reopened]
permissions:
  contents: read
  issues: write
jobs:
  triage:
    runs-on: ubuntu-latest
    steps:
      - uses: singhharvendra/ReportTruth/tool@main
        with:
          dry-run: "false"    # "true" logs what it would post, without posting
```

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

An example of the comment it posts:

> Thanks for the report. To help the maintainers reproduce it, could you add:
> - **Affected version:** the exact version you are using (and whether it still happens on the latest release)
> - **Steps to reproduce:** minimal steps or a code sample that reproduces the problem
>
> <sub>Automated completeness check by ReportTruth. It does not judge whether the problem is real, and it never closes issues. A maintainer decides.</sub>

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

- The v1 checks are rule-based. They can ask for information that is already there in an
  unusual form, and they can't tell whether a complete report is correct.
- Accuracy is **not yet measured on accepted reports**. Our replay used 100 rejected issues and
  was also used for tuning ([tool_v1_replay.md](research/tool_v1_replay.md)). 
- Completeness checking for issues also exists elsewhere (see
  [name_and_overlap_2026-12-10.md](research/name_and_overlap_2026-12-10.md)). ReportTruth adds
  the benchmark and evidence-based verification.

## Contributing

Issues and feedback are welcome, especially from maintainers who receive bug or security
reports. Please use synthetic examples, never real undisclosed vulnerability details.

## License

- **Code and documentation:** [MIT](LICENSE)
- **Dataset labels and annotations (ReportTruth Bench):** [CC BY 4.0](dataset/LICENSE.md).
  Third-party records referenced by the index remain under their sources' terms.
