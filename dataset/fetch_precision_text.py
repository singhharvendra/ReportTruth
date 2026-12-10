"""Fetch title, body excerpt and last comments for the precision sample (for judging only).

Writes dataset/raw/gh_precision/<repo>__<n>.json (gitignored: issue text is not
redistributed). Stores author association (OWNER/MEMBER/CONTRIBUTOR/NONE...), never usernames.

Run: .venv/Scripts/python dataset/fetch_precision_text.py
     .venv/Scripts/python dataset/fetch_precision_text.py --print 1 50   (condensed view)
"""
import csv
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import fetch_gh_issues as g  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
SAMPLE = ROOT / "dataset/index/gh_precision_sample.csv"
OUT = ROOT / "dataset/raw/gh_precision"


def path_for(repo: str, n: str) -> Path:
    return OUT / f"{repo.replace('/', '__')}__{n}.json"


def fetch(repo: str, n: str) -> dict:
    issue, _ = g.get(f"{g.API}/repos/{repo}/issues/{n}")
    comments = []
    if issue.get("comments"):
        last_page = (issue["comments"] - 1) // 100 + 1
        data, _ = g.get(f"{g.API}/repos/{repo}/issues/{n}/comments?per_page=100&page={last_page}")
        comments = [{"assoc": c.get("author_association"), "bot": c["user"]["type"] == "Bot",
                     "body": (c.get("body") or "")[:600]} for c in data[-4:]]
    return {"repo": repo, "number": n, "title": issue["title"],
            "body": (issue.get("body") or "")[:1500],
            "labels": [l["name"] for l in issue["labels"]], "state": issue["state"],
            "state_reason": issue.get("state_reason"), "assoc": issue.get("author_association"),
            "n_comments": issue.get("comments", 0), "last_comments": comments}


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    rows = list(csv.DictReader(SAMPLE.open(encoding="utf-8")))
    if len(sys.argv) > 1 and sys.argv[1] == "--print":
        lo, hi = int(sys.argv[2]), int(sys.argv[3])
        for i, r in enumerate(rows[lo - 1:hi], lo):
            d = json.loads(path_for(r["repo"], r["number"]).read_text(encoding="utf-8"))
            body = " ".join(d["body"].split())[:700]
            print(f"\n### {i}. {d['repo']}#{d['number']}  tier={r['tier']} label={r['label']!r}  "
                  f"labels={d['labels']}  {d['state']}/{d['state_reason']}  by={d['assoc']}  comments={d['n_comments']}")
            print(f"TITLE: {d['title']}")
            print(f"BODY: {body}")
            for c in d["last_comments"]:
                who = "bot" if c["bot"] else c["assoc"]
                print(f"  [{who}] {' '.join(c['body'].split())[:280]}")
        return
    for r in rows:
        p = path_for(r["repo"], r["number"])
        if not p.exists():
            p.write_text(json.dumps(fetch(r["repo"], r["number"]), indent=1), encoding="utf-8")
    print(f"fetched {len(rows)} issues -> {OUT}")


if __name__ == "__main__":
    main()
