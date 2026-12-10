# Feasibility Research: Is there enough public data for ReportTruth Bench?

*Date: 2026-12-09. Method: web search plus reading primary pages through a fetch agent.
Long pages were partly read through model summaries; anything marked "(unverified)" needs a
direct check.*

## Verdict

**Conditional GO.** There is enough public data for **cross-project validity labels** and a
realistic route to an **execution subset**. **AI-era labels are thin outside curl**, so
AI-involvement analysis stays secondary. Two checks must pass
before collection starts: (1) HackerOne terms allow research use, and (2) the Hugging Face
dataset holds enough open-source-program reports with non-resolved substates.

## 1. SlopCheck (prior work to extend)

Source: https://github.com/GaganGanesh98/SlopCheck. Read: README, FINDINGS.md, fetcher,
CITATION.cff, partial index.

- **Corpus:** 557 curl HackerOne reports. Labels: `vuln` 126 (substate resolved), `slop` 49
  (in curl's AI-slop gist), `unlabelled` 382. The slop label overrides the HackerOne substate.
- **Index fields (index.json):** id, title, substate, state (always null), url, created_at,
  disclosed_at, cve_ids, body_chars, in_slop_archive, label. Report bodies are **not**
  redistributed ("published under HackerOne's terms"), but they remain in git history.
- **Fetch method:**
  - Report list: `POST https://hackerone.com/graphql`, a paginated `reports(handle, …)` query,
    25 per page, 1.5 s between pages.
  - Report bodies: `GET https://hackerone.com/reports/<id>.json` (field
    `vulnerability_information`), 1 s apart.
  - Slop IDs: parsed from the gist's raw text.
  - No authentication. Honest User-Agent. Resumable. **The fetcher accepts any HackerOne
    handle**, so it can be reused directly for other programs.
- **Citation:** version "1.0-negative-result", DOI 10.5281/zenodo.22545408, released 2026-09-06,
  MIT license.
- **Activity:** last commit Sep 6, 2026 (~3 months idle). No contact email. FINDINGS invites
  others to "start from this corpus and prove me wrong".
- **Roadmap:** "execution grounding" using ARVO. Cites arXiv 2602.04165 (71.5% of
  harness-"successful" PoCs invalid; 44% didn't touch the vulnerable location).

**Implication:** reuse their fetcher pattern and curl index, and cite their DOI.

## 2. HackerOne data sources

| Source | What | Usefulness | Caveats |
|---|---|---|---|
| HF `Hacker0x01/hackerone_disclosed_reports` ([link](https://huggingface.co/datasets/Hacker0x01/hackerone_disclosed_reports)) | **12,618 reports** (train 10,094 / val 1,262 / test 1,262), parquet ~18.7 MB | Fields include `substate`, `team.handle`, `weakness` (CWE), `structured_scope.max_severity`, `vulnerability_information`, `created_at`, `disclosed_at`. Sampled substates: resolved, duplicate, not-applicable, informative. | **Coverage ends ~2023–early 2024** (pre-slop era). Last upload "over 2 years ago". License: "made available under HackerOne's Terms of Service". HackerOne-branded org, uploaded by an individual account; not explicitly stated as official. |
| HackerOne GraphQL + `/reports/<id>.json` | Fresh data for 2024–2026 | Same method as SlopCheck | Terms for automated access **unverified**; must read the HackerOne ToS before using it |
| Ayala et al., [arXiv 2501.17748](https://arxiv.org/html/2501.17748v1) | 1,390 HackerOne reports mentioning github.com (97 programs); **900 manually linked to GitHub repos** | Ready-made map from HackerOne reports to OSS repos, which helps pick programs and find fix commits | Data at an anonymous review link (from a summary; unverified) |
| Zheng et al., [arXiv 2511.18608](https://arxiv.org/html/2511.18608v1) | 9,942 reports (1,400 invalid), 316 programs | Invalid-reason taxonomy to extend | No public release found |

**Ecosystem shift (important):** the AI-slop period is closing public bounty programs.
- curl ended its bounty (Jan 2026).
- The Internet Bug Bounty is paused (Mar/Apr 2026, per [The Register](https://www.theregister.com/security/2026/05/21/hackerone-takes-an-axe-to-its-bug-bounty-rewards/5244458)).
- Nextcloud reportedly shut its bounty (unverified, [dev.to](https://dev.to/dmaxdev/ai-bug-bounty-in-2026-76-more-reports-programs-shutting-down-1a59)).
- Node.js reportedly requires HackerOne Signal ≥ 1.0 (unverified, [Habr](https://habr.com/ru/post/988134)).
- HackerOne now requires identity verification ([blog](https://www.hackerone.com/blog/ai-driven-report-volume-insights-and-actions)).

**Consequence:** fresh public AI-era report data will **shrink** as programs close or move to
private channels. The dataset is worth more now, as a historical record of the 2024–2026 slop
period, but collection should start soon.

## 3. GitHub-side labels

- No standard GitHub "ai-slop" label exists. Maintainers create their own.
- [Raskin et al., arXiv 2611.15159](https://arxiv.org/html/2611.15159v1): searched 10,000 repos;
  label terms `slop, ai-pr, ai-spam, ai spam, rejected ai`; title terms `slop, ai junk, ai spam`.
  Result: 1,786 maintainer-flagged slop **PRs** across 76 repos. 42% come from two repos
  (huggingface/transformers 454, pallets/click 291). Precision 91.17%. **PRs only, not issues.**
  Replication package "to be uploaded" (no URL found).
- **Implication:** their label-mining method can be reused for **issues** (bug reports), which
  nobody seems to have done. That's a cheap second domain. Expect concentration in a few repos.

## 4. Execution subset

- **ARVO** ([GitHub n132/arvo](https://github.com/n132/arvo), [paper, EuroS&P 2026](https://arxiv.org/pdf/2606.17283)):
  6,138 reproducible OSS-Fuzz vulnerabilities across 311 projects, with **paired `-vul` / `-fix`
  Docker images** (12,276 images). Used in DARPA AIxCC and CyberGym.
  **Limit:** these are fuzzer crashes, not human/AI-written reports, so ARVO provides
  *infrastructure and pairing*, not report labels.
- **curl route (most promising):** curl is in OSS-Fuzz, and SlopCheck's 126 resolved reports carry
  CVE IDs. curl publishes per-CVE advisories with affected versions and fix commits (verify the
  format). That gives vulnerable and fixed versions to pin. Slop reports with PoCs can be run
  against the same builds to confirm they **don't** reproduce.
- **Plan:** start the execution subset with curl (~50 valid + ~50 slop-with-PoC), then add reports
  that match ARVO entries.

## 5. OpenSSF issue #178

- Opened Feb 4, 2026 by `oej`. Open. Sub-issues #179–#182 (1 of 4 done). Proposed deliverables:
  best-practices doc, policy templates, community survey, blog post.
- Active participants include `david-a-wheeler`, `potiuk`, `zmanion`, `taladrane`, `jdemblin`,
  `markt-asf`, `tobie`, `NicoleSchwartz`. A draft Google Doc exists (Jun 2026). Last comments
  ~Aug–Sep 2026.
- **No dataset or benchmark has been proposed there, and SlopCheck isn't mentioned.**
- Related: [OpenSSF "Securing Open Source in the Age of AI" (May 2026)](https://openssf.org/wp-content/uploads/2026/05/Securing-Open-Source-in-the-Age-of-AI.pdf),
  [CSA research note on OSS disclosure strain (Oct 2026)](https://labs.cloudsecurityalliance.org/wp-content/uploads/2026/10/CSA_research_note_oss_disclosure_system_strain_20261007-csa-styled.pdf).

## 7a. Results of the blocking checks (2026-12-09)

### HF dataset counts ([full table](hf_profile.md), from `dataset/profile_hf.py`)
- 12,618 reports, 360 programs, created 2011–2024, **last disclosure 2024-05-15**.
  Only 89 reports are from 2024 and **none from the 2024–2026 slop peak**.
- Overall: resolved 11,012 (87%), informative 995, not-applicable 313, duplicate 271,
  spam 27. 25% have no body (`no-content` disclosures).
- **26 open-source programs: 2,813 reports, but only 426 invalid** (85% resolved).
  Open-core (GitLab, Mattermost, Bitwarden): 276 more, 23 invalid.
- Programs with ≥25 invalid: nextcloud 90, curl 67, paragonie 58, ruby 33, brave 32,
  liberapay 31, kubernetes 27. ibb (750) and nodejs-ecosystem (307) are almost all resolved.
- **Key finding: disclosure is biased toward valid reports.** HackerOne's default auto-discloses
  only *resolved* reports, and other states need mutual agreement. Invalid reports are public
  only where a program chooses to disclose them. curl discloses widely: SlopCheck's fresh
  fetch found 557 curl reports, against 136 in HF.
  ⇒ The invalid class must come from programs that **disclose rejections**. The benchmark must
  report this selection bias and must not present itself as a random sample of all reports.

### HackerOne terms (read May 2026 versions; not legal advice)
- No clause on scraping or crawling. robots.txt has **no Disallow** rules (/reports/ and
  /graphql are not blocked).
- Community Member T&C §3.3 bars copying or distributing "the Platform", which includes
  databases and APIs. Some of those restrictions don't apply to "good faith security research"
  (safe-harbor article not yet read).
- HackerOne claims no ownership of submissions (§8.1). There is **no public license** to
  reproduce disclosed reports. Disclosure guidelines forbid third-party PII in reports.
- **Bottom line:** (i) publishing **report IDs + our labels + a fetcher** looks likely OK if we stay
  unauthenticated, rate-limit and don't bypass controls. (ii) **Redistributing report bodies
  is not cleared**: don't, unless HackerOne or the program gives written permission. This matches
  SlopCheck's approach.

### curl CVE advisories: excellent for the execution subset
- `https://curl.se/docs/<CVE>.json` follows the **OSV schema** (1.5.0). 258 curl CVEs are listed.
- Per CVE: `affected[].ranges` with a **GIT range giving the introducing and fixing commits**,
  SEMVER introduced/fixed, a flat `versions` list, `database_specific.issue` (often the
  **HackerOne report URL**, sometimes a GitHub issue), `CWE`, `severity`, `award`.
- Example: CVE-2023-38545 → HackerOne report 2187833, introduced `4a4b63da…`, fixed `fb4415d8…`,
  CWE-122, High.
- ⇒ Joining SlopCheck's `vuln` reports to curl CVE JSON gives **vulnerable and fixed commits to
  pin automatically**. That's the execution subset's backbone.

### Data strategy
1. **AI-era core (2024–2026):** fresh fetch, IDs and labels only, from programs that disclose
   invalid reports. curl is confirmed. Next, check whether nextcloud, paragonie, ruby, brave,
   liberapay and kubernetes still disclose rejections after 2024.
2. **Historical baseline (2014–2024):** HF dataset, OSS programs (426 invalid / 2,387 valid),
   to compare pre-slop and slop eras.
3. **Execution subset:** curl first (CVE JSON + vul/fix builds), using ARVO tooling.

