# Held-out evaluation round 2 (tool v0.2 candidate): protocol

*Written 2026-12-10, before any round-2 data was fetched.*

Same method as [round 1](heldout_eval_protocol.md), with these changes.

## Tool under test

`tool/` at commit `70949f6` (v0.2 candidate), default options. The fixes in this commit were
developed on the round-1 sample, which is therefore no longer held out. No rule is changed
during this evaluation.

## Sample

- Seed `20261212`. Files: `dataset/index/heldout2_sample.csv`, `dataset/index/heldout2_repos.csv`.
- Excluded: every development repository from round 1, plus **every repository considered in
  round 1** (used or skipped, `dataset/index/heldout_repos.csv`).
- Everything else as in round 1: 12 repositories in each of five star bands; up to 3
  accepted and 3 rejected issues per repository, opened by people outside the project,
  2025-01 to 2026-10.

## Measures

As in round 1: ask rate on accepted issues (primary), audit of every ask on an accepted issue
(assistant pass, labelled as such), ask rate on rejected issues, and the bias checks.

## Decision rule, fixed in advance

v0.2 may recommend posting comments (dry-run off) only if **all** of these hold:

1. Ask rate on accepted issues **≤ 20%**.
2. Wrong asks (requested item already present) **≤ 25% of asks**.
3. Ask rate on accepted issues **lower** than on rejected issues.

Otherwise the README keeps recommending dry-run, and the result is reported as measured.
