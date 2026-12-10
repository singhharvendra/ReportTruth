"""Join curl's CVE advisories (OSV JSON) to curl's HackerOne reports.

This picks execution-subset candidates: confirmed vulnerabilities whose advisory gives the
git commits that introduced and fixed the bug, so the vulnerable and fixed builds can be
pinned automatically (DATASET_PLAN §7).

Inputs
  dataset/raw/curl/vuln.json   from https://curl.se/docs/vuln.json (gitignored; re-download
                               with: curl -sSL -o dataset/raw/curl/vuln.json https://curl.se/docs/vuln.json)
  dataset/index/curl.csv       from dataset/fetch_h1.py
Outputs
  dataset/index/curl_cves.csv  one row per CVE (no person names; credits are dropped)
  stdout                       summary for research notes

Run: .venv/Scripts/python dataset/curl_cves.py
"""
from __future__ import annotations

import csv
import json
import re
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VULN = ROOT / "dataset" / "raw" / "curl" / "vuln.json"
H1_INDEX = ROOT / "dataset" / "index" / "curl.csv"
OUT = ROOT / "dataset" / "index" / "curl_cves.csv"

# Memory-safety weaknesses: a sanitizer (ASan/UBSan) gives an objective crash signal, so
# "reproduces on vulnerable build, not on fixed build" can be checked without judgement.
SANITIZER_CWES = {
    "CWE-119", "CWE-120", "CWE-121", "CWE-122", "CWE-125", "CWE-126", "CWE-127",
    "CWE-131", "CWE-190", "CWE-191", "CWE-415", "CWE-416", "CWE-476", "CWE-680",
    "CWE-787", "CWE-805", "CWE-823", "CWE-824", "CWE-908",
}


def git_range(entry: dict) -> tuple[str | None, str | None]:
    for aff in entry.get("affected", []):
        for rng in aff.get("ranges", []):
            if rng.get("type") == "GIT":
                ev = rng.get("events", [])
                intro = next((e["introduced"] for e in ev if "introduced" in e), None)
                fixed = next((e["fixed"] for e in ev if "fixed" in e), None)
                return intro, fixed
    return None, None


def first_fixed_version(entry: dict) -> str | None:
    for aff in entry.get("affected", []):
        for rng in aff.get("ranges", []):
            if rng.get("type") == "SEMVER":
                fixed = [e["fixed"] for e in rng.get("events", []) if "fixed" in e]
                return fixed[-1] if fixed else None
    return None


def main() -> int:
    vulns = json.loads(VULN.read_text(encoding="utf-8"))
    h1 = {int(r["id"]): r for r in csv.DictReader(H1_INDEX.open(encoding="utf-8"))}
    # Some H1 reports carry CVE ids directly; use them as a second link.
    cve_to_h1 = {}
    for rid, r in h1.items():
        for cve in filter(None, r["cve_ids"].split(";")):
            cve_to_h1.setdefault(cve, rid)

    rows = []
    for v in vulns:
        ds = v.get("database_specific", {})
        cve = (v.get("aliases") or [v["id"]])[0]
        issue = ds.get("issue") or ""
        m = re.search(r"hackerone\.com/reports/(\d+)", issue)
        rid = int(m.group(1)) if m else cve_to_h1.get(cve)
        intro, fixed = git_range(v)
        cwe = (ds.get("CWE") or {}).get("id", "")
        h1row = h1.get(rid) if rid else None
        rows.append({
            "cve": cve,
            "published": (v.get("published") or "")[:10],
            "summary": v.get("summary", ""),
            "severity": ds.get("severity", ""),
            "cwe": cwe,
            "affects": ds.get("affects", ""),
            "issue_source": ("hackerone" if "hackerone.com" in issue
                             else "github" if "github.com" in issue
                             else "other" if issue else "none"),
            "h1_report_id": rid or "",
            "h1_in_index": bool(h1row),
            "h1_substate": h1row["substate"] if h1row else "",
            "h1_created_at": (h1row["created_at"][:10] if h1row else ""),
            "git_introduced": intro or "",
            "git_fixed": fixed or "",
            "fixed_version": first_fixed_version(v) or "",
            "sanitizer_observable": cwe in SANITIZER_CWES,
            "exec_candidate": bool(h1row and intro and fixed and cwe in SANITIZER_CWES),
        })

    with OUT.open("w", newline="", encoding="utf-8") as fh:
        w = csv.DictWriter(fh, fieldnames=list(rows[0]))
        w.writeheader()
        w.writerows(sorted(rows, key=lambda r: r["published"]))

    n = len(rows)
    linked = [r for r in rows if r["h1_in_index"]]
    year = Counter(r["published"][:4] for r in rows)
    print(f"curl CVEs: {n}")
    print("issue source:", dict(Counter(r["issue_source"] for r in rows)))
    print(f"linked to a disclosed H1 report in our index: {len(linked)}")
    print(f"with GIT introduced+fixed commits: {sum(bool(r['git_introduced'] and r['git_fixed']) for r in rows)}")
    print(f"sanitizer-observable CWE: {sum(r['sanitizer_observable'] for r in rows)}")
    cands = [r for r in rows if r["exec_candidate"]]
    print(f"EXECUTION CANDIDATES (H1-linked + git range + sanitizer CWE): {len(cands)}")
    print("  by H1 report year:", dict(sorted(Counter(r["h1_created_at"][:4] for r in cands).items())))
    print("  by CWE:", dict(Counter(r["cwe"] for r in cands).most_common()))
    print("  by severity:", dict(Counter(r["severity"] for r in cands)))
    print("CVEs published per year:", dict(sorted(year.items())))
    return 0


if __name__ == "__main__":
    sys.exit(main())
