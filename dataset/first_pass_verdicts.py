"""Apply the assistant's first-pass verdicts to the precision sample (dataset/LABELING.md).

Verdicts are recorded here, in code, so they are reviewable and versioned. The human
reviewer edits `judged_*` columns in the CSV. `first_pass_*` columns keep the original.

Key: sample row number (1-based) -> (rejected_correctly, ai_involved, reason)
  rejected_correctly: yes | no | unsure
  ai_involved:        documented | no-evidence
"""
import csv
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CSV = ROOT / "dataset/index/gh_precision_sample.csv"

Y, N, U = "yes", "no", "unsure"
D, X = "documented", "no-evidence"
V = {
    1: (Y, X, "off-topic personal trading question; maintainer's triage agent replied"),
    2: (Y, X, "gibberish template fill"),
    3: (Y, X, "empty body, title is a link; closed as spam"),
    4: (U, X, "TF graph error when called twice from Flask; likely usage, could be real"),
    5: (Y, X, "problem with a third-party app, not Electron (maintainer)"),
    6: (Y, X, "promotional spam pasted into every template field"),
    7: (Y, X, "empty; 'closing as empty'"),
    8: (U, D, "maintainer doubts it ('talking to a code agent'), but notes overlap with a merged fix"),
    9: (Y, X, "nonsense feature request (links only)"),
    10: (Y, X, "nonsense"),
    11: (Y, X, "empty template; /spam"),
    12: (Y, X, "empty description"),
    13: (Y, D, "pasted Copilot PR-review text from another repo ('originally posted by copilot-pull-request-reviewer')"),
    14: (Y, X, "duplicate (closed as duplicate, references existing issue)"),
    15: (Y, X, "'spam'"),
    16: (Y, X, "automated npm postinstall alert posted to unrelated repo"),
    17: (Y, X, "user error: fzf usage, answered in thread"),
    18: (Y, X, "transitive dependency not built into binaries; misunderstanding (label description says so)"),
    19: (Y, X, "wrong repo: py-tree-sitter API question"),
    20: (Y, X, "incomplete: repro link points at vercel/next.js itself; substantive report, may be a real bug"),
    21: (U, D, "detailed CI-failure report labelled closed-as-slop; no reasoning visible"),
    22: (Y, X, "support question about a removed API, not a bug"),
    23: (Y, X, "off-topic dropshipping question"),
    24: (Y, X, "promotional post for a paid package"),
    25: (Y, X, "empty spam"),
    26: (N, X, "plausible real dependency bug (numpy 2 incompatibility); also labelled bug, still open"),
    27: (Y, X, "spam ('h')"),
    28: (U, D, "AI-disclosed detailed packaging bug; rejected under Godot's no-AI-reports policy, validity unknown"),
    29: (Y, X, "empty"),
    30: (Y, D, "maintainer: caused by the user's LLM-written code, not Transformers"),
    31: (Y, X, "title is a curl|bash install command; no body"),
    32: (Y, X, "performance claim rejected with reason (slice semantics differ)"),
    33: (Y, D, "pasted Copilot PR-review comment as an issue"),
    34: (Y, X, "empty description"),
    35: (Y, X, "spam (package promotion)"),
    36: (Y, X, "incomplete: no repro/traceback/template (maintainer); report could be real"),
    37: (Y, X, "spam"),
    38: (Y, X, "automated alert about packages that don't exist on npm"),
    39: (Y, X, "maintainers: incorrect API usage, panic is intended"),
    40: (Y, X, "empty spam"),
    41: (U, X, "substantive report; repro link looks valid but bot rejected it (maybe private)"),
    42: (Y, X, "wrong repo: warning comes from Nitro, not Vue (maintainer traced it)"),
    43: (U, X, "malware/RCE claim; owner's agent says real hardening gaps exist"),
    44: (Y, X, "one-letter title, empty template"),
    45: (U, X, "pip can't find newer versions; likely Python-version env issue"),
    46: (Y, X, "nonsense (a Chromium log link)"),
    47: (U, D, "AI-disclosed deadlock report; rejected under no-AI-reports policy, validity unknown"),
    48: (Y, X, "empty package-removal request"),
    49: (U, D, "detailed half-precision bug report; closed without comment"),
    50: (Y, X, "business cooperation solicitation"),
    51: (N, X, "report was real (garbled test); fixed by revert, then labelled invalid"),
    52: (Y, X, "'Testing #...'; /spam"),
    53: (Y, X, "empty description"),
    54: (Y, X, "advertising (maintainer)"),
    55: (U, X, "claim about internal click.core.batch helper; behaviour may be by design"),
    56: (Y, X, "crypto address spam"),
    57: (Y, X, "about mockery-generated code, not testify; maintainer confused"),
    58: (Y, X, "empty spam"),
    59: (U, X, "substantive report; repro link looks valid but bot rejected it"),
    60: (Y, X, "help request for a game script; no usable repro"),
    61: (Y, X, "no content (maintainer agent)"),
    62: (U, X, "Windows dependency problems; support request or real packaging bug"),
    63: (Y, X, "nonsense (CoC file attached, Android log)"),
    64: (Y, X, "body removed; maintainer suspects an agent, reporter denies; ambiguous AI evidence"),
    65: (Y, X, "empty"),
    66: (U, D, "plausible code observation (log vs warn); rejected as AI slop"),
    67: (Y, X, "unsolicited badge outreach; reporter admits it was automated"),
    68: (Y, X, "pasted comments from another repo"),
    69: (Y, X, "nonsense; /spam"),
    70: (Y, X, "empty description"),
    71: (Y, X, "test issue"),
    72: (Y, X, "empty template ('not your playground')"),
    73: (Y, X, "spam"),
    74: (Y, X, "request against an unsupported old version; use latest"),
    75: (Y, X, "support question, belongs in py-tree-sitter"),
    76: (Y, X, "incomplete: no repro link; substantive code-read report, may be real"),
    77: (Y, X, "off-topic business question"),
    78: (Y, X, "unsupported Python version (documented in FAQ)"),
    79: (Y, X, "spam (maintainer)"),
    80: (U, D, "AI-disclosed use-after-free report; rejected under no-AI-reports policy, validity unknown"),
    81: (Y, X, "empty"),
    82: (U, D, "plausible code observation (bare except); rejected as AI slop"),
    83: (Y, X, "off-topic request to build a to-do app"),
    84: (Y, X, "empty spam"),
    85: (Y, X, "empty bug template; bot closed as spam"),
    86: (Y, X, "empty description"),
    87: (Y, X, "'hi'"),
    88: (Y, X, "duplicate of an existing real bug report (closed as duplicate)"),
    89: (Y, X, "spam"),
    90: (Y, X, "empty spam"),
    91: (Y, X, "incomplete: no repro link; substantive regression report, may be real"),
    92: (U, X, "unsolicited roadmap item; declined as out of scope"),
    93: (N, X, "legitimate dependency-compatibility request (protobuf)"),
    94: (Y, X, "nonsense ('philosophical but not an issue')"),
    95: (U, D, "AI-disclosed crash report; rejected under no-AI-reports policy, validity unknown"),
    96: (Y, X, "empty template"),
    97: (N, D, "appears to be a real crash (IndexError); labelled for AI origin, closed as completed"),
    98: (N, X, "legitimate feature request, declined (invalid+wontfix)"),
    99: (Y, X, "false prototype-pollution security claim (maintainer)"),
    100: (Y, X, "empty template; /spam"),
}


def main() -> None:
    rows = list(csv.DictReader(CSV.open(encoding="utf-8")))
    assert len(rows) == len(V) == 100
    fields = list(rows[0]) + [c for c in ("first_pass_rejected_correctly", "first_pass_ai_involved",
                                          "first_pass_reason", "human_reviewed") if c not in rows[0]]
    for i, r in enumerate(rows, 1):
        rc, ai, why = V[i]
        r.update(first_pass_rejected_correctly=rc, first_pass_ai_involved=ai, first_pass_reason=why)
        # Pre-fill the judged columns with the first pass; the reviewer overwrites them.
        if not r.get("human_reviewed"):
            r["judged_rejected_correctly"], r["judged_ai_involved"] = rc, ai
            r["human_reviewed"] = ""
    with CSV.open("w", newline="", encoding="utf-8") as fh:
        w = csv.DictWriter(fh, fieldnames=fields)
        w.writeheader()
        w.writerows(rows)

    def precision(sub):
        c = Counter(r["first_pass_rejected_correctly"] for r in sub)
        p = c[Y] / (c[Y] + c[N]) if (c[Y] + c[N]) else float("nan")
        return c, p

    c, p = precision(rows)
    print(f"ALL: {dict(c)}  precision (excl. unsure) = {p:.1%}")
    for tier in ("invalid", "spam", "ai-junk", "incomplete"):
        sub = [r for r in rows if r["tier"] == tier]
        c, p = precision(sub)
        print(f"  {tier:10} n={len(sub):3} {dict(c)}  precision = {p:.1%}")
    print("documented AI involvement:", sum(r["first_pass_ai_involved"] == D for r in rows))


if __name__ == "__main__":
    main()
