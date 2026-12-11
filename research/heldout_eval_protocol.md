# Held-out evaluation of tool v0.1.0: protocol

*Written 2026-12-10, before any held-out data was fetched. Results go in a separate note and
must follow this protocol; any deviation is reported as such.*

## Question

How often does ReportTruth v0.1.0 ask the reporter of a **good** issue for more information?

## Tool under test

`tool/` at tag `v0.1.0` (commit `7f20d938`), default options. No rule is changed during this
evaluation. Any later fix is evaluated on a new sample.

## Sample

**Repositories.** Public, non-fork, non-archived GitHub repositories with issues, pushed to
since 2026-10-01, drawn at random (fixed seed `20261210`) from five star bands: 500–999,
1,000–2,999, 3,000–9,999, 10,000–49,999 and 50,000+. Twelve repositories per band.
Repositories used during development (`dataset/gh_repos.txt`, `dataset/gh_repos_random.txt`,
and every repository in `dataset/index/gh_precision_sample.csv`) are excluded. A repository
is skipped, and the skip recorded, if it has fewer than 3 eligible accepted issues.

**Issues.** Created 2025-01-01 to 2026-10-31, opened by someone outside the project (author
association `NONE`, `CONTRIBUTOR`, `FIRST_TIME_CONTRIBUTOR` or `FIRST_TIMER`), not by a bot.
Per repository, up to 3 of each group, chosen at random:

| Group | Definition |
|---|---|
| **Accepted** | Closed as completed **and** linked to a pull request (GitHub `linked:pr`) |
| **Rejected** | Closed as not planned |

Only issue IDs, labels and dates are committed (`dataset/index/heldout_sample.csv`). Issue
text is stored locally for the replay and never committed.

## Measures

The replay uses the issue's current title, body and labels.

1. **Ask rate (primary):** the share of accepted issues where the tool would post a comment
   (verdict `needs-info` or `empty`), with a 95% Wilson confidence interval.
2. **Wrong-ask rate:** for each ask on an accepted issue, a reviewer checks whether each
   requested item was actually present in the issue. An ask is *wrong* if any item it
   requested as required was present. Reported per check (version, steps, expected/actual).
   The first pass is done by an assistant and labelled as such; it is not human review.
3. **Contrast:** the ask rate on rejected issues. A useful tool asks more often on rejected
   issues than on accepted ones.
4. **Breakdown:** by report kind and by star band.

## Known biases

- **Edited bodies.** The current body may include information added after a maintainer
  asked for it, which lowers the ask rate. The `edited` flag is recorded, and the ask rate is
  also reported for never-edited issues.
- **Labels.** Current labels may have been added by maintainers after triage. Labels such as
  `bug` make the tool check more, so using them gives a higher (more conservative) ask rate.
  The rate without labels is also reported.
- **Accepted ≠ complete.** Some accepted issues really did lack information; asking for it is
  then correct. Measure 2 separates these cases from tool errors.
- **`linked:pr`** favours projects that link fixes to issues.
