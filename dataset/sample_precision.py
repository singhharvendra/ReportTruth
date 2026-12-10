"""Draw the hand-check sample for label precision (pilot go/no-go: >=85%).

Picks 100 issues created 2024-2026 that carry a curated rejected label (ai-junk, spam,
invalid, incomplete), stratified so no repo gives more than 10, with a fixed seed. Writes a
CSV with empty judgement columns for a human (or a reviewed assistant pass) to fill in.

Metadata only: repo, issue number, URL, label, tier, created date. No usernames or bodies.

Output: dataset/index/gh_precision_sample.csv
Run:    .venv/Scripts/python dataset/sample_precision.py
"""
import csv
import random
import sys
import urllib.parse
from collections import defaultdict
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import fetch_gh_issues as g  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
SEED = 20261210
N, PER_REPO_MAX = 100, 10
REJECTED = {"ai-junk", "spam", "invalid", "incomplete"}


def issues_for(repo: str, label: str, limit: int = 30) -> list[dict]:
    q = f'repo:{repo} is:issue label:"{label}" created:2024-01-01..2026-12-31'
    url = f"{g.API}/search/issues?q={urllib.parse.quote(q)}&per_page={limit}&sort=created"
    data, _ = g.get(url)
    return [{"repo": repo, "number": i["number"], "url": i["html_url"], "label": label,
             "created_at": i["created_at"][:10], "state_reason": i.get("state_reason") or ""}
            for i in data["items"]]


def main() -> None:
    labels = [r for r in csv.DictReader((ROOT / "dataset/index/gh_labels.csv").open(encoding="utf-8"))
              if r["tier"] in REJECTED]
    pool: dict[str, list[dict]] = defaultdict(list)
    for r in labels:
        for issue in issues_for(r["repo"], r["label"]):
            issue["tier"] = r["tier"]
            pool[r["repo"]].append(issue)
        import time; time.sleep(g.SEARCH_DELAY)
    rng = random.Random(SEED)
    per_repo = {repo: rng.sample(items, min(PER_REPO_MAX, len(items))) for repo, items in pool.items()}
    # Round-robin across repos so the sample is spread out, then trim to N.
    sample, i = [], 0
    while len(sample) < N and any(per_repo.values()):
        for repo in sorted(per_repo):
            if per_repo[repo] and len(sample) < N:
                sample.append(per_repo[repo].pop())
        i += 1
    cols = ["repo", "number", "url", "label", "tier", "created_at", "state_reason",
            "judged_rejected_correctly", "judged_ai_involved", "notes"]
    with (ROOT / "dataset/index/gh_precision_sample.csv").open("w", newline="", encoding="utf-8") as fh:
        w = csv.DictWriter(fh, fieldnames=cols)
        w.writeheader()
        for s in sample:
            w.writerow({c: s.get(c, "") for c in cols})
    print(f"sampled {len(sample)} issues from {len({s['repo'] for s in sample})} repos")


if __name__ == "__main__":
    main()
