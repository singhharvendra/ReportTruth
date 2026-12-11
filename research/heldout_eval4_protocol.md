# Held-out evaluation round 4 (tool v0.4 candidate): protocol

*Written 2026-12-10, before any round-4 data was fetched.*

Same sampling method as rounds [1](heldout_eval_protocol.md), [2](heldout_eval2_protocol.md)
and [3](heldout_eval3_protocol.md). What changes is the tool's posting policy.

## Tool under test

`tool/` at commit `958791a` (v0.4 candidate), default options. The detection rules are those of
v0.3. The new default, `ask-on: blank-fields`, asks the reporter only when:

- the report is near-empty, or
- a required item is not found **and** the template field for it was left blank
  (`_No response_`, an empty heading, `N/A`, empty numbered steps).

Other items that look missing are listed as optional in a comment that is posted anyway, and
never trigger a comment on their own. The policy was chosen by simulating alternatives on the
audited round-2 and round-3 samples, which are therefore no longer held out.

## Sample

- Seed `20261214`. Files: `dataset/index/heldout4_sample.csv`, `dataset/index/heldout4_repos.csv`.
- Excluded: every development repository, plus every repository considered in rounds 1–3.
- Everything else as before: 12 repositories in each of five star bands; up to 3 accepted and
  3 rejected issues per repository, opened by people outside the project, 2025-01 to 2026-10.

## Measures

1. Ask rate on accepted issues (primary).
2. Wrong asks: every ask is audited (assistant pass, labelled as such), **on accepted and on
   rejected issues**. A policy that rarely asks on accepted issues leaves too few asks there to
   estimate a wrong-ask share, so this round pools both groups. Wrong-ask share on accepted
   issues alone is also reported.
3. Ask rate on rejected issues.
4. Bias checks as before.
5. Also reported, for comparison only: the same sample under `ask-on: inferred` (the v0.3
   behaviour), not audited.

## Decision rule, fixed in advance

v0.4 may recommend posting comments (dry-run off) only if **all** of these hold:

1. Ask rate on accepted issues **≤ 20%**.
2. Wrong asks **≤ 25%** of all audited asks (accepted and rejected pooled).
3. Ask rate on accepted issues **lower** than on rejected issues.

Otherwise the README keeps recommending dry-run, and the result is reported as measured.

## Known trade-off

The policy asks rarely. Many incomplete reports written as free text get no comment. This
round measures whether the asks it does make are right, not how many incomplete reports it
misses; that is reported as a limit.
