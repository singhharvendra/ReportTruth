# Held-out evaluation round 3 (tool v0.3 candidate): protocol

*Written 2026-12-10, before any round-3 data was fetched.*

Same method as [round 1](heldout_eval_protocol.md) and [round 2](heldout_eval2_protocol.md),
with these changes.

## Tool under test

`tool/` at commit `8c5613d` (v0.3 candidate), default options. Its fixes were developed on the
round-1 and round-2 samples, which are therefore no longer held out. No rule is changed during
this evaluation.

## Sample

- Seed `20261213`. Files: `dataset/index/heldout3_sample.csv`, `dataset/index/heldout3_repos.csv`.
- Excluded: every development repository, plus **every repository considered in rounds 1 and
  2** (used or skipped).
- Everything else as before: 12 repositories in each of five star bands; up to 3 accepted and
  3 rejected issues per repository, opened by people outside the project, 2025-01 to 2026-10.

## Measures

As before: ask rate on accepted issues (primary), audit of every ask on an accepted issue
(assistant pass, labelled as such), ask rate on rejected issues, and the bias checks.

A version that the tool marks as optional (the report points at the source code) is not an
ask: the comment is only posted for missing required items.

## Decision rule, fixed in advance (unchanged from round 2)

v0.3 may recommend posting comments (dry-run off) only if **all** of these hold:

1. Ask rate on accepted issues **≤ 20%**.
2. Wrong asks (requested item already present) **≤ 25% of asks**.
3. Ask rate on accepted issues **lower** than on rejected issues.

Otherwise the README keeps recommending dry-run, and the result is reported as measured.
