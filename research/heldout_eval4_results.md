# Held-out evaluation round 4 (v0.4): results (2026-12-10)

Protocol: [heldout_eval4_protocol.md](heldout_eval4_protocol.md), committed before the data
was fetched. Tool: commit `958791a`, released as v0.4.0 with no rule changes. Sample:
[`dataset/index/heldout4_sample.csv`](../dataset/index/heldout4_sample.csv). Audit:
[`dataset/index/heldout4_audit.csv`](../dataset/index/heldout4_audit.csv).

## Summary

**v0.4 meets all three pre-set criteria (preliminary: assistant audit, not yet human-reviewed).** It asks rarely, and when it asks it is usually
right. It is based on only 18 asks, so the uncertainty is wide.

| Measure | v0.3 (round 3) | v0.4 (round 4) | Criterion | Met? |
|---|---|---|---|---|
| Ask rate on accepted issues | 20.6% | **3.3%** (6/180, CI 1.5–7.1%) | ≤ 20% | Yes |
| Wrong asks, share of all audited asks | 43.2% (accepted only) | **16.7%** (3/18, CI 5.8–39.2%) | ≤ 25% | Yes |
| Ask rate: accepted vs rejected | 20.6% vs 30.7% | **3.3% vs 8.3%** (12/145) | accepted lower | Yes |
| Accepted issues with a wrong ask | 8.9% | **1.1%** (2/180) | — | — |

The upper end of the confidence interval for wrong asks (39%) is above the bar. The criterion
is met on the point estimate, as the protocol defines it, not with certainty.

## What changed

Not the detection rules (they are v0.3's), but when the tool asks. By default it asks only
when the report is near-empty, or when an item is not found **and** its template field was left
blank. On the same sample, the v0.3 behaviour (`ask-on: inferred`, not audited) would have
commented on 35/180 accepted (19.4%) and 35/145 rejected (24.1%) issues.

## The asks

| Group | Asks | Kind of ask | Wrong |
|---|---|---|---|
| Accepted | 6 | 3 near-empty, 3 blank steps field | 2 |
| Rejected | 12 | 11 near-empty (empty bodies, spam, one word), 1 blank steps field | 1 |

Wrong asks:

- **Title says it all (2):** "Support PyTorch 2.6" (accepted) and a one-line bug stated fully
  in the title (rejected). Both have an empty or one-line body, so the tool asks for a
  description although the title is enough.
- **Blank steps field, steps in the text (1):** the reporter left "Steps to reproduce" blank
  but wrote "when planning a route…" in the description, a form the rules do not read.

One justified ask is borderline: a report that explains the cause in code terms and left
"To Reproduce" blank.

## What it misses

Under `ask-on: inferred` the same tool flags 35 accepted issues. Rounds 2 and 3 found about
half of such asks justified, so roughly 15 accepted issues in this sample likely lack an item
the tool no longer asks for. This round did not measure that directly.

## Bias checks

| Variant | Ask rate on accepted |
|---|---|
| As measured | 3.3% |
| Never-edited issues | 4.1% (6/146) |
| Edited issues | 0.0% (0/34) |
| Labels removed | 3.3% (6/180) |

## Limits

- Few asks: every percentage above has a wide interval.
- Single assistant audit, not human-reviewed.
- Most asks on rejected issues are for empty or spam reports; the tool adds little there beyond
  what a maintainer sees at a glance.
