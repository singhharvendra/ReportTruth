# Held-out evaluation of tool v0.1.0: results (2026-12-10)

Protocol: [heldout_eval_protocol.md](heldout_eval_protocol.md), committed before any data was
fetched. Sample: [`dataset/index/heldout_sample.csv`](../dataset/index/heldout_sample.csv).
Audit: [`dataset/index/heldout_audit.csv`](../dataset/index/heldout_audit.csv). Scripts:
`dataset/heldout_sample.py`, `dataset/heldout_analyze.py`.

## Summary

**v0.1.0 asks too often. It is not ready for real repositories without dry-run.**

- It would comment on **42% of good, accepted issues** (76/180). That is **no lower than on
  rejected issues** (36%, 45/124), so the comment does not help separate them.
- **82% of those comments were wrong** (62/76): the information they asked for was already in
  the issue. Overall, **34% of accepted issues** (62/180, 95% CI 28–42%) would get a wrong
  request.
- **One check causes almost all of it.** "Expected vs actual behaviour" asked 56 times and was
  wrong 55 times.

This is a negative result, reported as measured.

## Sample

60 repositories, 12 per star band (500 to 50,000+ stars), none used during development.
**180 accepted issues** (closed as completed, linked to a pull request) and **124 rejected
issues** (closed as not planned), all opened by people outside the project, 2025-01 to 2026-10.

## Measure 1: ask rate on accepted issues

| Group | Asks | Rate (95% CI) |
|---|---|---|
| Accepted | 76 / 180 | **42.2%** (35.2–49.5%) |
| Accepted bug and security reports only | 75 / 125 | 60.0% (51.2–68.2%) |
| Rejected (measure 3, contrast) | 45 / 124 | 36.3% (28.4–45.0%) |

Verdicts on accepted issues: 75 needs-info, 1 empty, 50 complete, 54 not applicable
(features, questions and unclassified issues, which the tool does not check).

The rate is similar in every star band (14–16 of 36 accepted issues per band).

## Measure 2: were the asks right?

For every ask on an accepted issue, a reviewer checked whether each requested item was
already present. *Reviewer: assistant, not yet human-reviewed.*

| Requested item | Times asked | Already present (wrong) |
|---|---|---|
| Expected vs actual behaviour | 56 | **55** |
| Steps to reproduce | 17 | 7 |
| Affected version | 30 | 5 |
| Description (empty report) | 1 | 1 |
| **Asks in total** | **76** | **62 wrong, 14 justified** |

Justified asks (the item really was missing) occurred on 14 of 180 accepted issues (7.8%).
Most were missing an affected version.

### Why the checks missed information that was there

- **Expected vs actual.** v0.1.0 only accepts an explicit "expected … actual" pair, or a
  crash. It misses:
  - error messages and failure statements, where the expected behaviour is implied ("fails
    with…", "no longer works", "returns 404", "18 instead of 9");
  - headings it does not recognise: bold or italic **Expected behavior**, *Expected*,
    "Current behavior", "Observed", "What happened";
  - reports written in other languages (Chinese reports with their own "actual behaviour"
    sections).
- **Version.** It misses date-style versions (`2025-08-15`, `2026_05_30`, `2025.1.2`, which the
  date filter removes), and commit or branch references (`develop @ 5ab62913`).
- **Steps.** It misses steps written as "Steps to Reproduce:" without a numbered list, a single
  numbered step, or steps described in a sentence.
- **Classification.** Documentation, chore and feature reports were checked as bugs because
  they contained words like "bug" or "error" (for example, a broken README link and a dead
  feature flag).

## Bias checks

| Variant | Ask rate on accepted |
|---|---|
| As measured (current body and labels) | 42.2% |
| Never-edited issues only | 44.6% (62/139) |
| Edited issues only | 34.1% (14/41) |
| Labels removed | 43.3% (78/180) |

Edited bodies and maintainer labels do not explain the result.

## What the numbers suggest (not yet tested)

If the expected-vs-actual check were removed entirely, the ask rate on these accepted issues
would fall to 24.4% (44/180), of which 13 asks would still be wrong. This is a description of
this sample, not an evaluation: any fix must be measured on a **new** held-out sample, as the
protocol requires.

## Deviations from the protocol

1. **Star band 50,000+ was drawn separately.** A sampler bug chose a results page past the
   end of the list, so this band was empty on the first run. After the fix, the band was drawn
   with its own seed (`20261210->=50000`). The other four bands were not redrawn.
2. **Fewer rejected issues than planned** (124, not 180): some repositories had fewer than 3
   eligible "not planned" issues. The protocol allows this ("up to 3").
3. An analysis-script bug crashed the run after measure 4. It was fixed without changing any
   number already printed.

## Limits

- The audit is a single assistant pass. A human should check at least the 14 justified asks
  and a sample of the wrong ones.
- "Accepted" means closed as completed with a linked pull request. Some of these were feature
  requests or documentation fixes, which v0.1.0 should not have checked at all.
- One accepted issue is pasted design-pattern text, not a report. It was kept, as sampled.
