# ReportTruth (tool, v0.1)

Checks new bug and security reports for missing information and politely asks the reporter
for it. **It never closes, locks or deletes anything, and it does not judge whether a report
is real or who wrote it. A maintainer decides.**

## Use it on a repository (GitHub Action)

```yaml
# .github/workflows/reporttruth.yml
name: ReportTruth
on:
  issues:
    types: [opened, edited, reopened]
permissions:
  issues: write
jobs:
  triage:
    runs-on: ubuntu-latest
    steps:
      - uses: singhharvendra/ReportTruth/tool@b3ce42c5c18d8df997f80da0846a51cae05ec825 # v0.3.0
        with:
          dry-run: "false"          # "true" = only log what it would post
          # ask-on: "inferred"      # also ask for items that only look missing (more asks, more wrong)
          # require-repro-link: "true"
          # label-prefix: "reporttruth/"
```

What it does on each new or edited issue:
- **Complete report** → says nothing.
- **Missing required info, with a template field for it left blank** → one comment listing
  what to add, and the label `reporttruth/needs-info`. Other items that look missing are listed
  as "also helpful", but never cause a comment on their own (unless `ask-on: inferred`). When the reporter edits the issue, the same comment is updated.
  Once the issue is complete, the comment says so and the label is removed.
- **Empty report** (only template text) → asks for a description, label `reporttruth/empty`.
- **Security claim** → also asks for a proof of concept and points to private reporting,
  label `reporttruth/security-claim`.
- **Feature requests and questions** → not checked.

Every comment includes a "What was checked" table with the reason and evidence for each
check. The action only touches labels that start with its prefix.

## Checks (model-free, v1)

| Check | Required | Found when |
|---|---|---|
| Affected version | yes | a version number or commit (platform versions like "Ubuntu 24.04" don't count) |
| Steps to reproduce | yes | a filled reproduction section, 2+ numbered steps, a code sample, or a repro link |
| Expected vs actual | yes | both described, or the actual behaviour is a crash, hang or memory error |
| Proof of concept | security only | code, a repro link, or a PoC section |
| Error output, environment, impact | no | asked for as "also helpful" |

## Command line

From this folder (`tool/`). Run the tests:
```powershell
dotnet test
```
Check one issue, given as JSON (a webhook payload, a REST issue, or `{"title","body","labels"}`):
```powershell
dotnet run --project src/ReportTruth.Cli -- triage --input issue.json --format comment
```
Check a folder of issue JSON files and write a CSV summary:
```powershell
dotnet run --project src/ReportTruth.Cli -- replay <folder> --out results.csv
```

## Layout

| Project | Role |
|---|---|
| `src/ReportTruth.Core` | The checks: classify, check completeness, render the comment. No I/O. |
| `src/ReportTruth.GitHub` | `Planner` decides comment and label changes (pure). `GitHubIssueApi` makes the calls. `ActionRunner` connects them. |
| `src/ReportTruth.Cli` | `reporttruth triage`, `replay`, and `action` (the Action entry point). |
| `tests/` | 33 tests, including the safety contract: no action type exists for closing or deleting. |
| `action.yml`, `Dockerfile` | Docker container action. |
