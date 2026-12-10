# Name collision and tool overlap (checked 2026-12-10)

Found while choosing the GitHub repo name. Sources are public GitHub repos (links below).

## 1. "ReportProof" (our former name) is taken, for a near-identical idea
- GitHub org **`reportproof`** (created 2026-06-05) publishes
  [reportproof/security-intake](https://github.com/reportproof/security-intake): "Evidence
  checks for security reports before maintainers triage them". It's a JavaScript CLI and GitHub
  Action that checks vulnerability reports for affected version, reproduction steps, proof of
  impact and tested evidence. It "does not decide whether a vulnerability is real".
  0 stars, last push 2026-09-04, npm release planned.
- It outputs a verdict `likely_low_quality_or_ai_generated`, i.e. it **does judge authorship**.

## 2. Completeness checking for issues is crowded
- [0hell/triageproof](https://github.com/0hell/triageproof): "Catch incomplete bug reports and
  exposed credentials before triage". On the Actions Marketplace, 2026-09.
- [meryemsakin/issueproof](https://github.com/meryemsakin/issueproof): checks that bug
  reproductions are stable, 2026-08.
- [Wsh7Ash/triageproof](https://github.com/Wsh7Ash/triageproof): crash-stack dedupe and
  evidence checks, 2026-10.
All small (0–2 stars) but real.

## What this means
- Model-free completeness checks for issues exist in other tools.
- Differences from these tools (compared only with the repos above):
  1. The **benchmark**: longitudinal curl data, 1,496 GitHub rejections, a label-precision study,
     and the finding that **maintainer AI labels mark provenance, not invalidity**. None of
     the tools above publishes such a dataset or evaluation.
  2. **Evidence, never authorship.** Our data shows authorship verdicts are unreliable (Godot
     #123054: rejected as AI spam, real bug, fix merged). security-intake has such a verdict.
  3. **Verification by execution** (v2) and differential/sanitizer labels.
  4. The benchmark can **score these tools**, an honest comparison none of them has.

The project was renamed to **ReportTruth**. No GitHub account or repo used that name on 2026-12-10.
