# Held-out evaluation round 3 (v0.3): results (2026-12-10)

Protocol: [heldout_eval3_protocol.md](heldout_eval3_protocol.md), committed before the data
was fetched. Tool: commit `8c5613d`, released as v0.3.0 with no rule changes. Sample:
[`dataset/index/heldout3_sample.csv`](../dataset/index/heldout3_sample.csv). Audit:
[`dataset/index/heldout3_audit.csv`](../dataset/index/heldout3_audit.csv).

## Summary

**v0.3 meets one of the three pre-set criteria, so dry-run stays the recommendation.** It now
asks clearly less often on accepted issues than on rejected ones, and its ask rate is at the
20% bar, but more than 40% of its asks are still unnecessary.

| Measure | v0.1 (round 1) | v0.2 (round 2) | v0.3 (round 3) | Criterion | Met? |
|---|---|---|---|---|---|
| Ask rate on accepted issues | 42.2% | 26.7% | **20.6%** (37/180, CI 15.3–27.0%) | ≤ 20% | No (by one issue) |
| Wrong asks, share of asks | 81.6% | 45.8% | **43.2%** (16/37, CI 28.7–59.1%) | ≤ 25% | No |
| Ask rate: accepted vs rejected | 42.2% vs 36.3% | 26.7% vs 26.9% | **20.6% vs 30.7%** | accepted lower | **Yes** |
| Accepted issues with a wrong ask | 34.4% | 12.2% | **8.9%** (16/180) | — | — |
| Accepted issues with a justified ask | 7.8% | 14.4% | 11.7% (21/180) | — | — |

Each round uses different repositories, so the comparison is indicative, not paired.

## Sample

60 new repositories (none considered in rounds 1 or 2), 12 per star band. 180 accepted and
127 rejected issues from outside reporters, 2025-01 to 2026-10.

## What it asks for

| Requested item | Times asked | Already present (wrong) |
|---|---|---|
| Affected version | 27 | 9 |
| Steps to reproduce | 10 | 5 |
| Expected vs actual behaviour | 3 | 2 |
| More detail (near-empty report) | 3 | 1 |
| **Asks in total** | **37** | **16 wrong, 21 justified** |

The ask rate on accepted issues falls with project size: 33% in the 500–999 star band, 11% at
50,000+ stars, where templates are stricter.

## Remaining wrong asks

- **Version given as a branch, commit or build in prose** (9 of 16): "Present on `master` as
  of 2026-10-06", "Snapshot db4304c", "a recent `main` build", "reproduced using the 'main'
  branch" (a ticked checkbox), commit hashes inside source links, a CI artifact link, and a
  dated engine build written in Russian.
- **Steps given as a situation the rules don't read** (5): for example "a key previously
  created with current biometrics", "clicking signup".
- **A short Chinese question with a link** counted as near-empty (1).

Some justified asks are still of little use: version requests on feature-like reports that a
template labelled `bug`, and on a hosted service with no version.

## Bias checks

| Variant | Ask rate on accepted |
|---|---|
| As measured | 20.6% |
| Never-edited issues | 21.3% (27/127) |
| Edited issues | 18.9% (10/53) |
| Labels removed | 20.0% (36/180) |

## Limits

- Single assistant audit, not human-reviewed.
- The rejected group includes duplicates and "won't fix" decisions on complete reports.
