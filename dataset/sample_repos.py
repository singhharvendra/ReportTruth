"""Draw a reproducible random sample of popular, active GitHub repos (pilot's random arm).

Sampling frame: public, non-archived, non-fork repos with issues enabled, pushed since
2026-06-01, in five star bands. For each band, fetch the first 300 search results ordered by
star count (GitHub search returns at most 1,000), then draw 10 at random with a fixed seed.
Repos already in the hand-picked list are excluded.

The frame is ordered by stars, so "random within the top 300 of each band" is the honest
description. It's not a uniform sample of all repos. The frame is saved for reproducibility.

Output: dataset/gh_repos_random.txt, dataset/index/gh_sampling_frame.csv
Run:    .venv/Scripts/python dataset/sample_repos.py
"""
import csv
import random
import sys
import time
import urllib.parse
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import fetch_gh_issues as g  # noqa: E402  (reuses auth, retries and rate limits)

ROOT = Path(__file__).resolve().parents[1]
SEED = 20261209
PER_BAND = 10
BANDS = ["1000..2999", "3000..9999", "10000..29999", "30000..79999", ">=80000"]
QUAL = "is:public archived:false fork:false pushed:>=2026-06-01"


def band_frame(stars: str) -> list[dict]:
    out = []
    for page in range(1, 4):  # 3 pages x 100 = top 300 of the band
        q = urllib.parse.quote(f"stars:{stars} {QUAL}")
        data, _ = g.get(f"{g.API}/search/repositories?q={q}&sort=stars&order=desc&per_page=100&page={page}")
        out += [{"repo": r["full_name"], "stars": r["stargazers_count"], "band": stars,
                 "has_issues": r["has_issues"], "open_issues": r["open_issues_count"],
                 "language": r.get("language") or ""} for r in data["items"]]
        time.sleep(g.SEARCH_DELAY)
        if len(data["items"]) < 100:
            break
    return out


def main() -> None:
    picked = {l.strip().lower() for l in (ROOT / "dataset/gh_repos.txt").read_text().splitlines()
              if l.strip() and not l.startswith("#")}
    rng = random.Random(SEED)
    frame, sample = [], []
    for band in BANDS:
        rows = band_frame(band)
        frame += rows
        # Need issues enabled and some issue activity to be a meaningful bug-report source.
        eligible = [r for r in rows if r["has_issues"] and r["open_issues"] >= 20
                    and r["repo"].lower() not in picked]
        chosen = rng.sample(eligible, min(PER_BAND, len(eligible)))
        sample += chosen
        print(f"band {band}: frame {len(rows)}, eligible {len(eligible)}, chosen {len(chosen)}")
    with (ROOT / "dataset/index/gh_sampling_frame.csv").open("w", newline="", encoding="utf-8") as fh:
        w = csv.DictWriter(fh, fieldnames=list(frame[0]) + ["sampled"])
        w.writeheader()
        chosen_names = {r["repo"] for r in sample}
        for r in frame:
            w.writerow({**r, "sampled": r["repo"] in chosen_names})
    (ROOT / "dataset/gh_repos_random.txt").write_text(
        f"# Random arm, seed {SEED}, {PER_BAND} per star band; see dataset/sample_repos.py\n"
        + "\n".join(r["repo"] for r in sample) + "\n", encoding="utf-8")
    for r in sample:
        print(f"  {r['band']:>13}  {r['stars']:>7}  {r['repo']}")


if __name__ == "__main__":
    main()
