"""Replay tool v0.1.0 on the held-out sample and compute the protocol's measures
(research/heldout_eval_protocol.md, measures 1, 3 and 4 plus the bias checks).

Run: .venv/Scripts/python dataset/heldout_analyze.py [--round 2]
Writes dataset/raw/heldout/replay_*.csv (local) and prints the tables.
"""
from __future__ import annotations

import csv
import json
import math
import shutil
import subprocess
import sys
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ROUND = int(sys.argv[sys.argv.index("--round") + 1]) if "--round" in sys.argv else 1
TAG = "heldout" if ROUND == 1 else f"heldout{ROUND}"
RAW = ROOT / "dataset" / "raw" / TAG
SAMPLE = ROOT / "dataset" / "index" / f"{TAG}_sample.csv"
CLI = ROOT / "tool" / "src" / "ReportTruth.Cli"
ASK = {"NeedsInfo", "Empty"}


def wilson(k: int, n: int, z: float = 1.96) -> tuple[float, float]:
    if n == 0:
        return (0.0, 0.0)
    p = k / n
    d = 1 + z * z / n
    c = (p + z * z / (2 * n)) / d
    h = z * math.sqrt(p * (1 - p) / n + z * z / (4 * n * n)) / d
    return (max(0.0, c - h), min(1.0, c + h))


def pct(k: int, n: int) -> str:
    lo, hi = wilson(k, n)
    return f"{k}/{n} = {100 * k / n:.1f}% (95% CI {100 * lo:.1f}–{100 * hi:.1f}%)" if n else "n/a"


def replay(folder: Path, out: Path) -> dict[str, dict]:
    subprocess.run(["dotnet", "run", "-c", "Release", "--project", str(CLI), "--",
                    "replay", str(folder), "--out", str(out)], check=True,
                   capture_output=True, text=True)
    with out.open(encoding="utf-8") as f:
        return {r["file"]: r for r in csv.DictReader(f)}


def strip_labels(src: Path, dst: Path) -> None:
    if dst.exists():
        shutil.rmtree(dst)
    dst.mkdir(parents=True)
    for p in src.glob("*.json"):
        d = json.loads(p.read_text(encoding="utf-8"))
        d["labels"] = []
        (dst / p.name).write_text(json.dumps(d), encoding="utf-8")


def main() -> None:
    rows = list(csv.DictReader(SAMPLE.open(encoding="utf-8")))
    for r in rows:
        r["file"] = f"{r['repo'].replace('/', '__')}__{r['number']}"

    results, nolabel = {}, {}
    for group in ("accepted", "rejected"):
        results[group] = replay(RAW / group, RAW / f"replay_{group}.csv")
        strip_labels(RAW / group, RAW / f"{group}_nolabels")
        nolabel[group] = replay(RAW / f"{group}_nolabels", RAW / f"replay_{group}_nolabels.csv")

    def asks(group: str, subset=lambda r: True, res=results) -> tuple[int, int]:
        sel = [r for r in rows if r["group"] == group and subset(r)]
        return sum(res[group][r["file"]]["verdict"] in ASK for r in sel), len(sel)

    print("## Measure 1: ask rate on ACCEPTED issues (primary)")
    print(pct(*asks("accepted")))
    print("\n## Measure 3: ask rate on REJECTED issues (contrast)")
    print(pct(*asks("rejected")))

    print("\n## Verdicts")
    for group in ("accepted", "rejected"):
        c = Counter(results[group][r["file"]]["verdict"] for r in rows if r["group"] == group)
        print(group, dict(c))

    print("\n## Measure 4: by kind (accepted)")
    by = defaultdict(lambda: [0, 0])
    for r in rows:
        if r["group"] == "accepted":
            x = results["accepted"][r["file"]]
            by[x["kind"]][0] += x["verdict"] in ASK
            by[x["kind"]][1] += 1
    for k, (a, n) in sorted(by.items()):
        print(f"  {k}: {pct(a, n)}")
    print("   ask rate among accepted issues the tool checks (bug/security):")
    chk = [r for r in rows if r["group"] == "accepted" and results["accepted"][r["file"]]["kind"] in ("Bug", "Security")]
    print("  ", pct(sum(results["accepted"][r["file"]]["verdict"] in ASK for r in chk), len(chk)))

    print("\n## Measure 4: by star band (accepted / rejected)")
    for band in dict.fromkeys(r["band"] for r in rows):
        a = asks("accepted", lambda r: r["band"] == band)
        j = asks("rejected", lambda r: r["band"] == band)
        print(f"  {band:>13}: accepted {a[0]}/{a[1]}, rejected {j[0]}/{j[1]}")

    print("\n## Which required items were requested (accepted asks)")
    miss = Counter()
    for r in (r for r in rows if r["group"] == "accepted"):
        x = results["accepted"][r["file"]]
        if x["verdict"] in ASK:
            miss.update(i for i in x["missing_required"].split(";") if i)
    print(" ", dict(miss))

    print("\n## Bias checks")
    print("  never-edited accepted:", pct(*asks("accepted", lambda r: r["edited"] == "0")))
    print("  edited accepted:      ", pct(*asks("accepted", lambda r: r["edited"] == "1")))
    print("  accepted, labels removed:", pct(*asks("accepted", res=nolabel)))
    print("  rejected, labels removed:", pct(*asks("rejected", res=nolabel)))

    with (RAW / "asks_accepted.csv").open("w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["file", "url", "kind", "verdict", "missing_required"])
        for r in (r for r in rows if r["group"] == "accepted"):
            x = results["accepted"][r["file"]]
            if x["verdict"] in ASK:
                w.writerow([r["file"], r["url"], x["kind"], x["verdict"], x["missing_required"]])


if __name__ == "__main__":
    main()
