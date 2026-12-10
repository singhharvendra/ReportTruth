"""Assistant second pass on review=must rows, using outcome evidence (dataset/fetch_timelines.py).

This is NOT a human review. It fills second_pass_* columns and updates judged_* (the current
best label) with review_source=assistant-second-pass. human_reviewed stays empty until a
person checks the row. Rows with review=spot are left for a human, because an assistant
re-check would not measure human-assistant agreement.
"""
import csv
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CSV = ROOT / "dataset/index/gh_precision_sample.csv"
Y, N, U = "yes", "no", "unsure"

# row -> (verdict, evidence)
S = {
    4: (U, "no maintainer reasoning; several users report the same error"),
    8: (U, "maintainer couldn't reproduce on latest and says a merged PR may have fixed it; real-on-old-version vs never-real is undecided"),
    21: (U, "no reasoning or outcome visible"),
    26: (N, "unchanged: plausible dependency bug, also labelled bug, still open"),
    28: (U, "rejected by no-AI policy; no outcome evidence"),
    41: (N, "repro repo exists and is public (created same day); bot closed 23 s after filing, so the bot misfired"),
    43: (Y, "owner: real hardening gaps already tracked in other open issues; this malware/key-theft framing adds nothing new"),
    45: (U, "commenter installed a pinned version fine; likely environment-specific, unconfirmed"),
    47: (N, "FIX MERGED: godotengine/godot commit 6f70d667af (ancestor of master) 'reduce singleton_mutex scope to prevent shader/pipeline compilation deadlock' references this issue. Real bug, labelled spam by no-AI policy."),
    49: (U, "closed without comment or linked fix"),
    51: (N, "unchanged: report was real; fixed by revert"),
    55: (U, "no comment or outcome"),
    59: (N, "repro repo exists and is public (created same day); bot closed 17 s after filing, so the bot misfired"),
    62: (U, "no outcome evidence"),
    66: (U, "no maintainer reasoning; a contributor asked to work on it"),
    80: (U, "rejected by no-AI policy; no outcome evidence"),
    82: (U, "no outcome evidence"),
    92: (U, "declined as out-of-scope roadmap; fits neither invalid nor clearly valid"),
    93: (N, "unchanged: legitimate dependency-compatibility request"),
    95: (U, "rejected by no-AI policy; no outcome evidence"),
    97: (N, "unchanged: contributors propose fixes for a real IndexError; closed as completed"),
    98: (N, "unchanged: legitimate feature request, declined"),
}


def main() -> None:
    rows = list(csv.DictReader(CSV.open(encoding="utf-8")))
    must = [i for i, r in enumerate(rows, 1) if r["review"] == "must"]
    assert sorted(must) == sorted(S), "verdict keys must match review=must rows"
    fields = list(rows[0]) + [c for c in ("second_pass_rejected_correctly", "second_pass_reason",
                                          "review_source") if c not in rows[0]]
    for i, r in enumerate(rows, 1):
        r.setdefault("second_pass_rejected_correctly", "")
        r.setdefault("second_pass_reason", "")
        r.setdefault("review_source", "assistant-first-pass")
        if i in S and not r.get("human_reviewed"):
            v, why = S[i]
            r["second_pass_rejected_correctly"], r["second_pass_reason"] = v, why
            r["judged_rejected_correctly"] = v
            r["review_source"] = "assistant-second-pass"
    with CSV.open("w", newline="", encoding="utf-8") as fh:
        w = csv.DictWriter(fh, fieldnames=fields)
        w.writeheader()
        w.writerows(rows)

    def report(sub, name):
        c = Counter(r["judged_rejected_correctly"] for r in sub)
        p = c[Y] / (c[Y] + c[N]) if c[Y] + c[N] else float("nan")
        lo, hi = c[Y] / len(sub), (c[Y] + c[U]) / len(sub)
        print(f"{name:11} n={len(sub):3} {dict(c)}  precision={p:.1%}  bounds {lo:.0%}-{hi:.0%}")

    report(rows, "ALL")
    for tier in ("invalid", "spam", "ai-junk", "incomplete"):
        report([r for r in rows if r["tier"] == tier], tier)


if __name__ == "__main__":
    main()
