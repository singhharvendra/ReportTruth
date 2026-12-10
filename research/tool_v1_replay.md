# Tool v1: replay on the 100-issue precision sample (2026-12-10)

**What:** ran the model-free v1 checks (`tool/`, `reporttruth replay`) on the 100 GitHub issues
from the precision sample (`dataset/index/gh_precision_sample.csv`). Full bodies were
fetched to a local scratch folder for this run and not committed. Only aggregates are
reported here.

**Caveat: this is a development set, not an evaluation.** I tuned three rules on it (unfilled
key-value template lines, wider bug signals, crashes imply the expected behaviour). Also, every issue in
it was *rejected* by maintainers, so it can't measure the most important number: how often
the tool bothers reporters of **good** reports. Both need a fresh held-out sample that
includes accepted issues.

## Results (full bodies, after tuning)

| Tier | Complete | Empty | Needs info | Not applicable | n |
|---|---|---|---|---|---|
| invalid | 6 | 25 | 18 | 26 | 75 |
| spam | 3 | 7 | 2 | 1 | 13 |
| ai-junk | 6 | 0 | 1 | 0 | 7 |
| incomplete | 4 | 0 | 1 | 0 | 5 |
| **all** | **19** | **32** | **22** | **27** | **100** |

- **Empty detection works:** 32 empty or template-only reports are recognised, including
  unfilled VS Code-style "Key:" templates.
- **Detailed reports are left alone:** 11 of the 21 reports that aren't clearly junk come back
  complete (no comment), including the AI-disclosed Godot reports.
- **Completeness ≠ validity:** complete-but-invalid reports (user error, wrong repo, support
  questions) pass, by design. The v1 tool asks for information. It does not judge.
- **Off-topic spam is mostly "not applicable"** (no bug signal), so the tool stays silent and
  the maintainer handles it. A spam or off-topic detector is a possible v1.x addition.
- **Truncation matters:** on the 1,500-character excerpts, 31 were "needs info". On full bodies,
  22. The replay must always use full bodies.

## Not yet measured
1. A held-out sample: N accepted bug reports (closed as completed with a linked fix) plus N rejected, from repos not in this sample.
2. Measure the false-ask rate on accepted reports and the empty-detection precision.
3. A person checking a sample of generated comments for tone and correctness.
