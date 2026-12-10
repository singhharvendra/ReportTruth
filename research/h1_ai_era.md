# HackerOne AI-era disclosure survey (2026-12-09)

*Generated from `dataset/fetch_h1.py` (metadata only, unauthenticated, 1.5 s between pages).
Indexes: `dataset/index/<program>.csv`. 18 open-source programs, 3,858 disclosed reports.*

Labels: **valid** = resolved. **invalid** = informative / not-applicable / spam / duplicate.
**slop-documented** = listed in curl's published AI-slop archive (49 IDs, all found).

| program | ≤2023 valid | ≤2023 invalid | 2024–26 valid | 2024–26 invalid | 2024–26 slop-documented |
|---|---|---|---|---|---|
| curl | 65 | 66 | 99 | 420 | 47 |
| nextcloud | 433 | 91 | 100 | 5 | 0 |
| ibb | 730 | 2 | 85 | 0 | 0 |
| nodejs | 87 | 10 | 70 | 7 | 0 |
| weblate | 132 | 13 | 23 | 0 | 0 |
| wordpress | 68 | 13 | 22 | 1 | 0 |
| rails | 55 | 6 | 9 | 4 | 0 |
| brave | 79 | 32 | 6 | 1 | 0 |
| gitlab | 231 | 21 | 4 | 2 | 0 |
| rubygems | 21 | 6 | 4 | 1 | 0 |
| liberapay | 15 | 31 | 3 | 1 | 0 |
| kubernetes | 49 | 27 | 1 | 0 | 0 |
| mattermost | 18 | 1 | 1 | 0 | 0 |
| owncloud | 84 | 9 | 1 | 0 | 0 |
| ruby | 43 | 33 | 1 | 0 | 0 |
| concretecms | 82 | 5 | 0 | 0 | 0 |
| nodejs-ecosystem | 296 | 11 | 0 | 0 | 0 |
| paragonie | 17 | 58 | 0 | 0 | 0 |
| **total** | 2505 | 435 | 429 | 442 | 47 |

## Findings

1. **curl is almost the only public source of AI-era invalid security reports.** Of 489
   invalid or slop-documented reports created 2024–2026, **467 (95.5%) are curl's**. All
   17 other programs together disclosed 22.
2. **curl's own trajectory shows the slop wave clearly:**
   - Invalid reports created per year: 2019: 24, 2020: 12, 2021: 2, 2022: 21, 2023: 5,
     2024: 18 (+6 slop-documented), **2025: 129 (+37)**, **2026: 273 (+4)**.
   - curl still receives and discloses reports after ending its bounty in January 2026:
     354 reports created in 2026.
   - The slop archive mostly covers 2025, so 2026 invalid reports have **no documented AI label**.
3. **Other programs disclose mostly valid reports**, consistent with HackerOne auto-disclosing
   only resolved reports. Their *pre-2024* invalid reports (nextcloud 91, paragonie 58,
   ruby 33, brave 32, liberapay 31, kubernetes 27) still support a historical baseline.
4. **The curl listing has grown from 557 (SlopCheck, Sept 2026) to 697 reports.** A fresh
   corpus is ~25% larger than the existing one.

## curl CVE ↔ HackerOne linkage (`dataset/curl_cves.py` → `dataset/index/curl_cves.csv`)

- 258 curl CVEs. Advisory issue links: HackerOne 161, GitHub 7, none 90 (older CVEs).
- **180 CVEs link to a disclosed report in our index** (161 by advisory URL, the rest via the
  report's `cve_ids`). 232 CVEs have GIT introduced and fixed commits.
- **33 execution candidates** so far: H1-linked + git range + a sanitizer-observable CWE (UAF 15,
  double free 5, out-of-bounds read 3, heap overflow 3, …). 14 are from 2026.
  Non-memory CVEs need other oracles (later).
- **CVE surge:** curl published **88 CVEs in 2026** vs 9 in 2025. Real findings rose alongside
  junk, consistent with Liu et al.'s point that AI-assisted *reproduction* raises validity.
- **Label-noise finding:** 10 reports linked to real CVEs have **non-resolved substates**
  (7 informative, 2 not-applicable, 1 duplicate). So substate alone mislabels some genuine
  vulnerabilities. The labeling guide must use CVE linkage to override substate.

## Implications

- The AI-era security-report core is **a curl case study** (2019–2026: 164 valid, 486
  invalid, 47 documented slop). That's deep, longitudinal, and has CVE JSON with fix commits,
  but it's one project. Cross-project generalization can't come from HackerOne disclosures.
- **Options for cross-project AI-era data:**
  1. **Public issue trackers** (GitHub issues, project Bugzillas), where rejected bug reports are
     public by default. Adapt the label-mining method of Raskin et al. (arXiv 2611.15159) from
     PRs to issues. These are bug reports, not security reports. Needs a pilot.
  2. **Accept the scope:** a curl longitudinal benchmark + a historical cross-project baseline,
     with the limitation stated plainly.
