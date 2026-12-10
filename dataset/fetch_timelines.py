"""Fetch outcome evidence for precision-sample rows marked review=must.

For each issue: all comments (author association only, no usernames) and timeline events
that show an outcome. These are cross-references from PRs (with merged state), closing
commits, and label changes. Cached in gitignored dataset/raw/gh_timeline/.

Run: .venv/Scripts/python dataset/fetch_timelines.py           (fetch)
     .venv/Scripts/python dataset/fetch_timelines.py --print   (condensed view)
"""
import csv
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import fetch_gh_issues as g  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
SAMPLE = ROOT / "dataset/index/gh_precision_sample.csv"
OUT = ROOT / "dataset/raw/gh_timeline"


def pages(url: str) -> list:
    out, page = [], 1
    while True:
        data, _ = g.get(f"{url}{'&' if '?' in url else '?'}per_page=100&page={page}")
        out += data
        if len(data) < 100:
            return out
        page += 1


def evidence(repo: str, n: str) -> dict:
    base = f"{g.API}/repos/{repo}/issues/{n}"
    comments = [{"assoc": c.get("author_association"), "bot": c["user"]["type"] == "Bot",
                 "body": (c.get("body") or "")[:500]} for c in pages(f"{base}/comments")]
    events = []
    for e in pages(f"{base}/timeline"):
        kind = e.get("event")
        if kind == "cross-referenced":
            src = (e.get("source") or {}).get("issue") or {}
            pr = src.get("pull_request")
            events.append({"event": kind, "is_pr": bool(pr), "title": src.get("title", "")[:120],
                           "repo": (src.get("repository") or {}).get("full_name", ""),
                           "number": src.get("number"), "state": src.get("state"),
                           "merged": bool(pr and pr.get("merged_at"))})
        elif kind in ("closed", "referenced") and e.get("commit_id"):
            events.append({"event": kind, "commit": e["commit_id"][:12]})
        elif kind in ("labeled", "unlabeled", "reopened", "marked_as_duplicate"):
            events.append({"event": kind, "label": (e.get("label") or {}).get("name", "")})
    return {"comments": comments, "events": events}


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    rows = [(i, r) for i, r in enumerate(csv.DictReader(SAMPLE.open(encoding="utf-8")), 1)
            if r.get("review") == "must"]
    for i, r in rows:
        p = OUT / f"{r['repo'].replace('/', '__')}__{r['number']}.json"
        if "--print" in sys.argv:
            d = json.loads(p.read_text(encoding="utf-8"))
            print(f"\n### {i}. {r['repo']}#{r['number']}  first={r['first_pass_rejected_correctly']}  "
                  f"({r['first_pass_reason']})")
            for e in d["events"]:
                print("  EVENT", e)
            for c in d["comments"]:
                who = "bot" if c["bot"] else c["assoc"]
                print(f"  [{who}] {' '.join(c['body'].split())[:400]}")
        elif not p.exists():
            p.write_text(json.dumps(evidence(r["repo"], r["number"]), indent=1), encoding="utf-8")
    if "--print" not in sys.argv:
        print(f"fetched evidence for {len(rows)} issues -> {OUT}")


if __name__ == "__main__":
    main()
