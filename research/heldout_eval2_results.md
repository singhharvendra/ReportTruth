# Held-out evaluation round 2 (v0.2): results (2026-12-10)

Protocol: [heldout_eval2_protocol.md](heldout_eval2_protocol.md), committed before the data
was fetched. Tool: commit `70949f6`, released as v0.2.0 with no rule changes. Sample:
[`dataset/index/heldout2_sample.csv`](../dataset/index/heldout2_sample.csv). Audit:
[`dataset/index/heldout2_audit.csv`](../dataset/index/heldout2_audit.csv).

## Summary

**v0.2 is clearly better than v0.1 but fails all three pre-set criteria, so dry-run stays the
recommendation.**

| Measure | v0.1 (round 1) | v0.2 (round 2) | Criterion | Met? |
|---|---|---|---|---|
| Ask rate on accepted issues | 42.2% | **26.7%** (48/180, CI 20.7–33.6%) | ≤ 20% | No |
| Wrong asks, share of asks | 81.6% | **45.8%** (22/48, CI 32.6–59.7%) | ≤ 25% | No |
| Ask rate: accepted vs rejected | 42.2% vs 36.3% | **26.7% vs 26.9%** | accepted lower | No |
| Accepted issues with a wrong ask | 34.4% | **12.2%** (22/180) | — | — |
| Accepted issues with a justified ask | 7.8% | 14.4% (26/180) | — | — |

The two rounds use different repositories, so the comparison is indicative, not paired.

## Sample

60 new repositories (none from round 1, used or skipped), 12 per star band. 180 accepted and
134 rejected issues from outside reporters, 2025-01 to 2026-10.

## What it asks for now

| Requested item | Times asked | Already present (wrong) |
|---|---|---|
| Affected version | 38 | 8 |
| Steps to reproduce | 12 | **10** |
| Expected vs actual behaviour | 7 | 7 |
| **Asks in total** | **48** | **22 wrong, 26 justified** |

"Expected vs actual" fell from 56 asks (55 wrong) to 7. The remaining problems:

- **Version asks are mostly justified but not useful.** 30 of 38 version asks were correct in
  the strict sense (no version given), but most of those reports point at a file and line in
  the source code, or are filed against the current main branch. A maintainer does not need a
  version for those.
- **Steps checks still miss prose.** "When using X with Y…", "After uninstalling a plugin…",
  "following the README…": steps written as a sentence without "when I".
- **Versions in unusual forms:** "Commit hash bc0608a…", "On master at `a5bb8b9`", "All
  versions", "Environment: Latest", `http4k v6`, and `6.20.0.3`, which the IP-address filter
  removes.
- **Failures in words the rules don't list:** "disappears", "prints Hello", "includes a 10 MB
  file by mistake". Reports in Portuguese and Chinese with English code mixed in are not
  detected as non-Latin.

## Bias checks

| Variant | Ask rate on accepted |
|---|---|
| As measured | 26.7% |
| Never-edited issues | 26.9% (36/134) |
| Edited issues | 26.1% (12/46) |
| Labels removed | 27.2% (49/180) |

## Limits

- Single assistant audit, not human-reviewed.
- The rejected group includes duplicates and "won't fix" decisions on complete reports, so a
  lower ask rate on accepted than on rejected issues is a weak test of usefulness.
