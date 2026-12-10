# Dataset license

## What is licensed under CC BY 4.0

The **labels, annotations and index files created by this project** are licensed under the
[Creative Commons Attribution 4.0 International License (CC BY 4.0)](https://creativecommons.org/licenses/by/4.0/)
([legal code](https://creativecommons.org/licenses/by/4.0/legalcode)).

This covers:
- validity, invalid-reason and AI-involvement labels, verdicts and reasons
  (for example `dataset/index/gh_precision_sample.csv`)
- the project's selection, structure and curation of the index files in `dataset/index/`
- `dataset/LABELING.md` and the dataset design in `DATASET_PLAN.md`

You may share and adapt them for any purpose, including commercially, as long as you give
appropriate credit:

> ReportTruth Bench, Harvendra Singh, 2026. https://github.com/singhharvendra/ReportTruth

## What is not covered

The index files point to third-party records. Those records, and any facts copied from them,
remain under their sources' own terms:

| Source | Used for | Terms |
|---|---|---|
| HackerOne disclosed reports | report IDs, programs, states, dates | HackerOne's terms of service |
| GitHub issues | repository names, issue numbers, labels, dates | GitHub's terms of service |
| curl security advisories (`curl.se/docs/vuln.json`) | CVE IDs, CWEs, commits, versions | curl's license |
| `Hacker0x01/hackerone_disclosed_reports` (Hugging Face) | profiling counts | the dataset's own license |

**No report bodies and no reporter names are included.** The fetchers in `dataset/` retrieve
public content on demand from the original sources, and users are responsible for following
those sources' terms.

## Code

The fetchers, scripts, tool and execution harness are software, licensed under the
[MIT License](../LICENSE).
