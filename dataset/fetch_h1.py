"""Fetch publicly disclosed HackerOne report METADATA for open-source programs.

Metadata only: report id, substate, state, created/disclosed dates, CVE ids. No report
bodies, no titles in the committed index, and no reporter identities (see PROJECT_SPEC
D13). Unauthenticated, one GraphQL page per request, with a delay between pages and a
descriptive User-Agent.

The GraphQL query and pagination approach are adapted from SlopCheck
(https://github.com/GaganGanesh98/SlopCheck, MIT, DOI 10.5281/zenodo.22545408).

Outputs
  dataset/raw/h1/<handle>.json    full listing as returned, including titles (gitignored)
  dataset/index/<handle>.csv      id, substate, dates, CVE ids, label (committed)

Usage
  .venv/Scripts/python dataset/fetch_h1.py curl nextcloud ruby
  .venv/Scripts/python dataset/fetch_h1.py --summary-only curl nextcloud
"""
from __future__ import annotations

import argparse
import csv
import json
import re
import sys
import time
import urllib.error
import urllib.request
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RAW = ROOT / "dataset" / "raw" / "h1"
INDEX = ROOT / "dataset" / "index"

GRAPHQL = "https://hackerone.com/graphql"
SLOP_GIST = "https://gist.githubusercontent.com/bagder/07f7581f6e3d78ef37dfbfc81fd1d1cd/raw"
UA = "reporttruth-dataset-research/0.1 (metadata only; non-commercial research)"
INVALID = {"informative", "not-applicable", "spam", "duplicate"}

QUERY = """
query($handle: String!, $first: Int!, $after: String) {
  reports(handle: $handle, first: $first, after: $after) {
    pageInfo { hasNextPage endCursor }
    edges { node { _id title substate state created_at disclosed_at cve_ids } }
  }
}
"""


def post(variables: dict, retries: int = 4) -> dict:
    body = json.dumps({"query": QUERY, "variables": variables}).encode()
    for attempt in range(retries):
        req = urllib.request.Request(
            GRAPHQL, data=body, method="POST",
            headers={"Content-Type": "application/json", "Accept": "application/json",
                     "User-Agent": UA})
        try:
            with urllib.request.urlopen(req, timeout=90) as r:
                payload = json.loads(r.read())
            if payload.get("errors"):
                raise RuntimeError(payload["errors"][0].get("message", "graphql error"))
            return payload
        except (urllib.error.HTTPError, urllib.error.URLError, TimeoutError) as e:
            wait = 5 * (attempt + 1)
            print(f"  transient error ({e}); backing off {wait}s", file=sys.stderr)
            time.sleep(wait)
    raise RuntimeError("gave up after retries")


def fetch_listing(handle: str, page_size: int, delay: float) -> list[dict]:
    out, cursor, page = [], None, 0
    while True:
        page += 1
        conn = post({"handle": handle, "first": page_size, "after": cursor})["data"]["reports"]
        if conn is None:
            raise RuntimeError(f"no reports connection for handle '{handle}'")
        out.extend(e["node"] for e in conn["edges"])
        print(f"  {handle}: page {page:>3}, total {len(out)}", file=sys.stderr)
        if not conn["pageInfo"]["hasNextPage"]:
            return out
        cursor = conn["pageInfo"]["endCursor"]
        time.sleep(delay)


def slop_ids() -> set[int]:
    """Report ids in curl's published AI-slop archive (gold AI-involvement labels for curl)."""
    req = urllib.request.Request(SLOP_GIST, headers={"User-Agent": UA})
    with urllib.request.urlopen(req, timeout=60) as r:
        text = r.read().decode("utf-8", "replace")
    return {int(m) for m in re.findall(r"hackerone\.com/reports/(\d+)", text)}


def label(node: dict, slop: set[int]) -> str:
    if int(node["_id"]) in slop:
        return "slop-documented"
    if node.get("substate") == "resolved":
        return "valid"
    if node.get("substate") in INVALID:
        return "invalid"
    return "other"


def write_index(handle: str, nodes: list[dict], slop: set[int]) -> None:
    INDEX.mkdir(parents=True, exist_ok=True)
    with (INDEX / f"{handle}.csv").open("w", newline="", encoding="utf-8") as fh:
        w = csv.writer(fh)
        w.writerow(["id", "program", "substate", "label", "created_at", "disclosed_at",
                    "cve_ids", "url"])
        for n in sorted(nodes, key=lambda n: int(n["_id"])):
            rid = int(n["_id"])
            w.writerow([rid, handle, n.get("substate"), label(n, slop), n.get("created_at"),
                        n.get("disclosed_at"), ";".join(n.get("cve_ids") or []),
                        f"https://hackerone.com/reports/{rid}"])


def summarize(handle: str, nodes: list[dict], slop: set[int]) -> dict:
    by_year: dict[str, Counter] = defaultdict(Counter)
    for n in nodes:
        year = (n.get("created_at") or "????")[:4]
        lab = label(n, slop)
        by_year[year][lab] += 1
    return {"handle": handle, "total": len(nodes), "by_year": by_year}


def print_summary(s: dict) -> None:
    labs = ["valid", "invalid", "slop-documented", "other"]
    print(f"\n## {s['handle']}: {s['total']} disclosed reports")
    print("| year | " + " | ".join(labs) + " |")
    print("|---|" + "---|" * len(labs))
    for year in sorted(s["by_year"]):
        c = s["by_year"][year]
        print(f"| {year} | " + " | ".join(str(c.get(l, 0)) for l in labs) + " |")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("handles", nargs="+", help="HackerOne program handles")
    ap.add_argument("--page-size", type=int, default=25)
    ap.add_argument("--delay", type=float, default=1.5, help="seconds between pages; do not lower")
    ap.add_argument("--summary-only", action="store_true", help="use cached raw listings")
    args = ap.parse_args()

    RAW.mkdir(parents=True, exist_ok=True)
    slop = slop_ids()
    print(f"curl slop archive: {len(slop)} ids", file=sys.stderr)

    for handle in args.handles:
        raw = RAW / f"{handle}.json"
        if args.summary_only or raw.exists():
            nodes = json.loads(raw.read_text(encoding="utf-8"))
        else:
            try:
                nodes = fetch_listing(handle, args.page_size, args.delay)
            except RuntimeError as e:
                print(f"  {handle}: FAILED ({e})", file=sys.stderr)
                continue
            raw.write_text(json.dumps(nodes, indent=1), encoding="utf-8")
            time.sleep(args.delay)
        write_index(handle, nodes, slop)
        print_summary(summarize(handle, nodes, slop))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
