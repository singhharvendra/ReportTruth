# ReportTruth Bench: Dataset Design

A dataset of publicly disclosed bug and security reports with their outcomes, for measuring
how well triage tools separate valid reports from invalid ones.

## Related work

| Work | Contents | Difference |
|---|---|---|
| [SlopCheck](https://github.com/GaganGanesh98/SlopCheck) | 557 curl reports with slop/genuine labels; source-tree checks scored below a random baseline | Single project; non-random negatives; no execution labels |
| [Zheng et al., arXiv 2511.18608](https://arxiv.org/html/2511.18608v1) | 9,942 HackerOne reports (1,400 invalid), 316 programs | No AI-involvement label; no public release found |
| [Liu et al., arXiv 2611.25605](https://arxiv.org/pdf/2611.25605) | 120,918 bug reports, 101 projects, ~3,000 AI-involved | No execution ground truth |
| SEC-bench, ARVO, CVE-Genie, AXE | Reproducible vulnerabilities and exploits | Built for real bugs, not for separating real reports from invalid ones |

## Data sources (public only)

| Source | Use |
|---|---|
| HackerOne publicly disclosed reports of open-source programs | Main corpus (curl first) |
| curl's published AI slop archive ([gist](https://gist.github.com/bagder/07f7581f6e3d78ef37dfbfc81fd1d1cd)) | AI-involvement labels assigned by maintainers (non-random sample) |
| GitHub issues with maintainer-applied invalid/AI/spam labels | Ordinary bugs, not only security |
| Fixed CVEs and advisories linked to reports | Vulnerable and fixed versions for the execution subset |

## Record schema (one row per report)

```
report_id, project, source (hackerone|github), url, submitted_at, disclosed_at
reporter_pseudonym            # salted hash, never the handle
platform_state                # resolved | informative | not-applicable | spam | duplicate | ...
validity_label                # valid | invalid | unclear
invalid_reason                # taxonomy extending Zheng et al.
ai_involvement                # maintainer-declared | reporter-disclosed | none-declared | unknown
ai_evidence_url               # where that label comes from
claimed_version, vulnerable_commit, fixed_commit
weakness_type (CWE), severity_claimed, severity_final
has_poc, poc_type             # code | command | steps | none
exec_subset                   # bool
exec_result                   # differential | sanitizer-confirmed | does-not-reproduce | not-runnable
exec_evidence                 # sanitizer output / crash signature / diff vs fixed version
```

`ai_involvement` comes only from documented evidence (maintainer archive, explicit label, the
reporter's own statement), never from an AI-text detector.

## Labelling

- Labelling guide with worked examples: [dataset/LABELING.md](dataset/LABELING.md).
- Two independent annotators per report; agreement reported as Cohen's κ.
- `unclear` is a valid label. "Not applicable" does not mean invalid.
- Negatives are randomly sampled, and the sampling frame is stated.

## Execution subset

- Reports with known fix commits, plus invalid reports with a runnable proof of concept.
- Each is built in pinned containers at the vulnerable and fixed versions.
- Result rule: the claimed behaviour appears on the vulnerable version and not on the fixed
  version. `sanitizer-confirmed` additionally requires a sanitizer error on the vulnerable
  build only.
- Runs are network-less, in throwaway containers with resource limits.

## Tasks and metrics

| Task | Input | Metric |
|---|---|---|
| T1 Validity triage | report text + metadata | Recall on valid reports at fixed precision, Youden's J, AUROC |
| T2 Execution validation | report + container | False-reproduced rate, true-reproduced rate, cost per report |
| T3 Invalid-reason classification | invalid reports | Macro-F1 |

Every result includes a random-feature baseline, cross-project evaluation and confidence
intervals.

## Ethics

- Publicly disclosed reports only, within platform terms and rate limits.
- Report bodies are not redistributed: the dataset ships IDs, labels and fetchers.
- Reporters are pseudonymized and never named.
- The execution subset uses only already-fixed, disclosed issues.
