# Labeling guide (v0.1, 2026-12-09)

Applies to the GitHub-issues precision check now. It will be extended for HackerOne reports
(see [DATASET_PLAN.md](../DATASET_PLAN.md), Labelling).

## Question 1: `judged_rejected_correctly`. Is the rejection label right?

The issue carries a curated rejection label (tier `invalid`, `spam`, `ai-junk` or `incomplete`).
Judge whether the issue, **as submitted**, is *not a valid, actionable report for this
project*.

| Verdict | When |
|---|---|
| `yes` | Spam or promotion; off-topic or wrong repo; support or usage question presented as a bug; user error or misunderstanding; nonsense or empty; missing the required info (template ignored, no repro) and never supplied; bulk or auto-generated filing that a maintainer rejected; a claim that is false on its face |
| `no` | A legitimate, actionable bug report or request, so the label is misapplied. Includes reports later confirmed or fixed, and labels used for something other than rejection (e.g., "invalid input" as a topic) |
| `unsure` | Can't tell from the issue text and thread (needs domain expertise, or the thread is ambiguous) |

Notes:
- Judge the **report**, not the reporter. A polite but wrong report is still `yes`.
- **"Valid but declined"** (feature request the project won't do) is **not** `yes` for the
  `invalid` tier. Mark `no`, note "declined, not invalid".
- **Duplicates:** `yes` only if the label is a rejection label and the thread shows it's a
  duplicate of an existing report. Note "duplicate".

## Question 2: `judged_ai_involved`. Is there documented AI involvement?

**No guessing from writing style**. Only:

| Value | Evidence required |
|---|---|
| `documented` | An AI/slop label, a maintainer comment saying it's AI-generated, or the reporter saying they used AI |
| `no-evidence` | None of the above (the default) |

Stylistic suspicion may go in `notes` as "style-suspected" for research interest, but it is
**never** used as a label.

## Process
1. First pass: the assistant reads title, body (truncated) and the last comments; records the
   verdict and a one-line reason; marks `unsure` when unsure.
2. Human review: a person checks every `unsure` and `no`, plus a random 20 of the `yes`
   verdicts, and corrects them in the CSV (keeping the first-pass values in `first_pass_*`
   columns).
3. Report precision = yes / (yes + no), excluding `unsure`, overall and per tier. Also report
   human–assistant agreement.
