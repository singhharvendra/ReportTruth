"""GitHub-issues pilot (research/github_issues_pilot.md): find and count labelled invalid issues.

Metadata only. No usernames, no issue bodies.

Subcommands
  labels   list each repo's labels and keep those that look like invalid/spam/AI-slop labels
           -> dataset/index/gh_labels.csv
  count    for each repo, count issues created per year that carry a matched label, or were
           closed as "not planned", or closed as "completed" (the valid baseline)
           -> dataset/index/gh_counts.csv

Auth
  Reads GITHUB_TOKEN from the environment, or from a gitignored .env file at the repo root
  (a line "GITHUB_TOKEN=..."). The token is never printed or written anywhere.
  Without a token, GitHub allows 60 requests/hour and 10 searches/minute: probes only.

Usage
  .venv/Scripts/python dataset/fetch_gh_issues.py labels [owner/repo ...]
  .venv/Scripts/python dataset/fetch_gh_issues.py count  [owner/repo ...]
  (no repos given = dataset/gh_repos.txt)
"""
from __future__ import annotations

import argparse
import csv
import json
import os
import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
INDEX = ROOT / "dataset" / "index"
API = "https://api.github.com"
UA = "reporttruth-dataset-research/0.1"
YEARS = ["2023", "2024", "2025", "2026"]

# Label names that suggest a rejected report. Exact names are recorded, never guessed.
LABEL_RE = re.compile(
    r"slop|\bai[-_ :]?(generated|spam|pr|slop|junk)|llm[-_ ]?generated|\bspam\b|"
    r"\binvalid\b|not[-_ ]?a[-_ ]?bug|won'?t[-_ ]?fix|\bwontfix\b|works[-_ ]?as[-_ ]?intended",
    re.I,
)


def token() -> str | None:
    tok = os.environ.get("GITHUB_TOKEN")
    if tok:
        return tok.strip()
    env = ROOT / ".env"
    if env.exists():
        for line in env.read_text(encoding="utf-8").splitlines():
            if line.startswith("GITHUB_TOKEN="):
                return line.split("=", 1)[1].strip().strip('"') or None
    return None


TOKEN = token()
SEARCH_DELAY = 2.5 if TOKEN else 6.5  # search API: 30/min authenticated, 10/min anonymous


def get(url: str, retries: int = 4) -> tuple[object, dict]:
    headers = {"Accept": "application/vnd.github+json", "User-Agent": UA,
               "X-GitHub-Api-Version": "2022-11-28"}
    if TOKEN:
        headers["Authorization"] = f"Bearer {TOKEN}"
    for attempt in range(retries):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=headers), timeout=60) as r:
                return json.loads(r.read()), dict(r.headers)
        except urllib.error.HTTPError as e:
            if e.code in (403, 429):
                reset = int(e.headers.get("X-RateLimit-Reset", time.time() + 60))
                wait = max(5, min(reset - int(time.time()) + 2, 900))
                if e.headers.get("X-RateLimit-Remaining") == "0" and wait > 120 and not TOKEN:
                    raise RuntimeError("rate limit exhausted (no token); set GITHUB_TOKEN") from e
                print(f"  rate limited; waiting {wait}s", file=sys.stderr)
                time.sleep(wait)
            elif e.code == 404:
                raise RuntimeError(f"not found: {url}") from e
            else:
                time.sleep(5 * (attempt + 1))
        except (urllib.error.URLError, TimeoutError):
            time.sleep(5 * (attempt + 1))
    raise RuntimeError(f"gave up: {url}")


def repo_labels(repo: str) -> list[dict]:
    out, page = [], 1
    while True:
        data, _ = get(f"{API}/repos/{repo}/labels?per_page=100&page={page}")
        out.extend(data)
        if len(data) < 100:
            return out
        page += 1


def search_count(q: str) -> int:
    url = f"{API}/search/issues?q={urllib.parse.quote(q)}&per_page=1"
    data, _ = get(url)
    time.sleep(SEARCH_DELAY)
    return int(data["total_count"])


def load_repos(args_repos: list[str]) -> list[str]:
    if args_repos:
        return args_repos
    lines = (ROOT / "dataset" / "gh_repos.txt").read_text(encoding="utf-8").splitlines()
    return [l.strip() for l in lines if l.strip() and not l.startswith("#")]


def cmd_labels(repos: list[str]) -> None:
    INDEX.mkdir(parents=True, exist_ok=True)
    path = INDEX / "gh_labels.csv"
    existing = {}
    if path.exists():
        for r in csv.DictReader(path.open(encoding="utf-8")):
            existing.setdefault(r["repo"], []).append(r)
    for repo in repos:
        try:
            labels = repo_labels(repo)
        except RuntimeError as e:
            print(f"{repo}: FAILED ({e})")
            continue
        hits = [l for l in labels if LABEL_RE.search(l["name"])]
        curated = {r["label"]: r for r in existing.get(repo, [])}
        existing[repo] = [{"repo": repo, "label": l["name"],
                           # keep any hand-curated tier; new labels wait for review
                           "tier": curated.get(l["name"], {}).get("tier", "review"),
                           "note": curated.get(l["name"], {}).get("note", ""),
                           "description": (l.get("description") or "")[:120]} for l in hits]
        print(f"{repo}: {len(labels)} labels, matched: {[l['name'] for l in hits]}")
    with path.open("w", newline="", encoding="utf-8") as fh:
        w = csv.DictWriter(fh, fieldnames=["repo", "label", "tier", "note", "description"])
        w.writeheader()
        for rows in existing.values():
            w.writerows(rows)


def cmd_count(repos: list[str]) -> None:
    labels_path = INDEX / "gh_labels.csv"
    if not labels_path.exists():
        sys.exit("run 'labels' first")
    # Only hand-curated labels are counted: tier "drop" and "review" are skipped.
    by_repo: dict[str, list[tuple[str, str]]] = {}
    for r in csv.DictReader(labels_path.open(encoding="utf-8")):
        if r.get("tier") not in ("drop", "review", None, ""):
            by_repo.setdefault(r["repo"], []).append((r["label"], r["tier"]))
    path = INDEX / "gh_counts.csv"
    rows = list(csv.DictReader(path.open(encoding="utf-8"))) if path.exists() else []
    done = {(r["repo"], r["query"], r["year"]) for r in rows}
    for repo in repos:
        queries = {f'label:"{l}"': (f'label:"{l}"', tier) for l, tier in by_repo.get(repo, [])}
        queries['reason:"not planned"'] = ('is:closed reason:"not planned"', "closed-not-planned")
        queries["reason:completed"] = ("is:closed reason:completed", "closed-completed")
        for name, (q, tier) in queries.items():
            for year in YEARS:
                if (repo, name, year) in done:
                    continue
                full = f"repo:{repo} is:issue {q} created:{year}-01-01..{year}-12-31"
                try:
                    n = search_count(full)
                except RuntimeError as e:
                    print(f"{repo} {name} {year}: FAILED ({e})")
                    return _write_counts(path, rows)
                rows.append({"repo": repo, "query": name, "tier": tier, "year": year, "count": n})
                print(f"{repo:32} {name:28} {tier:18} {year} {n}")
        _write_counts(path, rows)
    _write_counts(path, rows)


def _write_counts(path: Path, rows: list[dict]) -> None:
    with path.open("w", newline="", encoding="utf-8") as fh:
        w = csv.DictWriter(fh, fieldnames=["repo", "query", "tier", "year", "count"])
        w.writeheader()
        w.writerows(rows)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("command", choices=["labels", "count"])
    ap.add_argument("repos", nargs="*")
    args = ap.parse_args()
    print(f"auth: {'token' if TOKEN else 'anonymous (probe limits)'}", file=sys.stderr)
    repos = load_repos(args.repos)
    {"labels": cmd_labels, "count": cmd_count}[args.command](repos)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
