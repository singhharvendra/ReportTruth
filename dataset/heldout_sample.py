"""Draw the held-out sample defined in research/heldout_eval_protocol.md.

Writes
  dataset/index/heldout_repos.csv    every repository considered, and why it was used or skipped
  dataset/index/heldout_sample.csv   one row per sampled issue: IDs, labels, dates (no text, no names)
  dataset/raw/heldout/<group>/<owner>__<repo>__<n>.json   title, body, labels for the replay
                                     (gitignored: issue text is never committed)

Run: .venv/Scripts/python dataset/heldout_sample.py             (round 1, v0.1.0 evaluation)
     .venv/Scripts/python dataset/heldout_sample.py --round 2   (round 2, v0.2 evaluation: new seed,
                                                                 round-1 repositories excluded,
                                                                 files named heldout2_*)
"""
from __future__ import annotations

import csv
import json
import random
import sys
import time
import urllib.parse
import urllib.request
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import fetch_gh_issues as g  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
INDEX = ROOT / "dataset" / "index"
ROUND = int(sys.argv[sys.argv.index("--round") + 1]) if "--round" in sys.argv else 1
TAG = "heldout" if ROUND == 1 else f"heldout{ROUND}"
RAW = ROOT / "dataset" / "raw" / TAG

SEED = 20261210 if ROUND == 1 else 20261210 + ROUND
PER_BAND = 12
PER_GROUP = 3
BANDS = ["500..999", "1000..2999", "3000..9999", "10000..49999", ">=50000"]
CREATED = "created:2025-01-01..2026-10-31"
OUTSIDE = {"NONE", "CONTRIBUTOR", "FIRST_TIME_CONTRIBUTOR", "FIRST_TIMER"}
GROUPS = {"accepted": "is:closed reason:completed linked:pr",
          "rejected": 'is:closed reason:"not planned"'}

QUERY = """query($q: String!) {
  search(type: ISSUE, query: $q, first: 100) {
    nodes { ... on Issue {
      number title body url createdAt closedAt lastEditedAt stateReason authorAssociation
      author { __typename }
      labels(first: 20) { nodes { name } }
    } }
  }
}"""


def graphql(query: str, variables: dict) -> dict:
    for attempt in range(5):
        req = urllib.request.Request(
            "https://api.github.com/graphql",
            data=json.dumps({"query": query, "variables": variables}).encode(),
            headers={"Authorization": f"Bearer {g.TOKEN}", "User-Agent": g.UA})
        try:
            with urllib.request.urlopen(req, timeout=60) as r:
                data = json.load(r)
            if "errors" in data:
                raise RuntimeError(data["errors"][0].get("message"))
            time.sleep(1.0)
            return data["data"]
        except Exception as e:  # noqa: BLE001  (rate limits and transient errors: back off)
            print(f"  graphql retry {attempt + 1}: {e}", file=sys.stderr)
            time.sleep(20 * (attempt + 1))
    raise RuntimeError("graphql failed")


def excluded_repos() -> set[str]:
    out = {"singhharvendra/ReportTruth"}
    for name in ("gh_repos.txt", "gh_repos_random.txt"):
        for line in (ROOT / "dataset" / name).read_text(encoding="utf-8").splitlines():
            line = line.split("#")[0].strip()
            if "/" in line:
                out.add(line)
    with (INDEX / "gh_precision_sample.csv").open(encoding="utf-8") as f:
        out |= {r["repo"] for r in csv.DictReader(f)}
    for earlier in range(1, ROUND):  # every repository considered in an earlier round
        name = "heldout_repos.csv" if earlier == 1 else f"heldout{earlier}_repos.csv"
        with (INDEX / name).open(encoding="utf-8") as f:
            out |= {r["repo"] for r in csv.DictReader(f)}
    return {r.lower() for r in out}


def candidates(band: str, rng: random.Random) -> list[str]:
    q = f"stars:{band} pushed:>=2026-10-01 archived:false fork:false is:public"
    base = f"{g.API}/search/repositories?q={urllib.parse.quote(q)}&per_page=100"
    first, _ = g.get(base + "&page=1")
    time.sleep(g.SEARCH_DELAY)
    pages = max(1, min(10, -(-first.get("total_count", 0) // 100)))  # never past the last page
    page = rng.randint(1, pages)
    data = first
    if page > 1:
        data, _ = g.get(f"{base}&page={page}")
        time.sleep(g.SEARCH_DELAY)
    repos = [r["full_name"] for r in data.get("items", []) if r.get("has_issues")]
    rng.shuffle(repos)
    return repos


def eligible(repo: str, group: str) -> list[dict]:
    q = f"repo:{repo} is:issue {GROUPS[group]} {CREATED}"
    nodes = graphql(QUERY, {"q": q})["search"]["nodes"]
    return [n for n in nodes if n and n.get("authorAssociation") in OUTSIDE
            and (n.get("author") or {}).get("__typename") != "Bot"]


def main() -> None:
    if not g.TOKEN:
        sys.exit("needs GITHUB_TOKEN (read-only is enough)")
    # --band B: (re)draw only band B and append it (used once, see the results note).
    only = sys.argv[sys.argv.index("--band") + 1] if "--band" in sys.argv else None
    rng = random.Random(SEED if only is None else f"{SEED}-{only}")
    skip = excluded_repos()
    repo_rows, issue_rows = [], []
    for band in [only] if only else BANDS:
        used = 0
        for repo in candidates(band, rng):
            if used == PER_BAND:
                break
            if repo.lower() in skip:
                repo_rows.append({"band": band, "repo": repo, "status": "excluded (development set)"})
                continue
            acc = eligible(repo, "accepted")
            if len(acc) < PER_GROUP:
                repo_rows.append({"band": band, "repo": repo, "status": f"skipped ({len(acc)} eligible accepted)"})
                continue
            rej = eligible(repo, "rejected")
            picks = {"accepted": rng.sample(acc, PER_GROUP),
                     "rejected": rng.sample(rej, min(PER_GROUP, len(rej)))}
            for group, nodes in picks.items():
                out = RAW / group
                out.mkdir(parents=True, exist_ok=True)
                for n in nodes:
                    labels = [l["name"] for l in n["labels"]["nodes"]]
                    (out / f"{repo.replace('/', '__')}__{n['number']}.json").write_text(
                        json.dumps({"title": n["title"], "body": n["body"], "labels": labels}),
                        encoding="utf-8")
                    issue_rows.append({
                        "group": group, "band": band, "repo": repo, "number": n["number"],
                        "url": n["url"], "author_association": n["authorAssociation"],
                        "created_at": n["createdAt"], "closed_at": n["closedAt"],
                        "edited": int(bool(n["lastEditedAt"])), "labels": ";".join(labels)})
            used += 1
            repo_rows.append({"band": band, "repo": repo,
                              "status": f"used ({len(picks['accepted'])} accepted, {len(picks['rejected'])} rejected)"})
            print(f"{band:>13} {used:2d}/{PER_BAND} {repo}", file=sys.stderr)
        if used < PER_BAND:
            print(f"warning: band {band} filled only {used}/{PER_BAND}", file=sys.stderr)

    for path, rows in ((INDEX / f"{TAG}_repos.csv", repo_rows), (INDEX / f"{TAG}_sample.csv", issue_rows)):
        with path.open("a" if only else "w", newline="", encoding="utf-8") as f:
            w = csv.DictWriter(f, fieldnames=list(rows[0]))
            if not only:
                w.writeheader()
            w.writerows(rows)
    print(f"{len(issue_rows)} issues from {sum(r['status'].startswith('used') for r in repo_rows)} repos",
          file=sys.stderr)


if __name__ == "__main__":
    main()
