# Execution subset — step 1 pilot (2026-12-09)

**Question:** does the build-and-run recipe works: build curl at a CVE's vulnerable and fixed commits
with AddressSanitizer (ASan), run a check in a network-less throwaway container, and compare.

**Harness:** [bench/exec/curl/Dockerfile](../bench/exec/curl/Dockerfile) +
[run_cve.sh](../bench/exec/curl/run_cve.sh). Run logs: `bench/exec/curl/results/<CVE>/`.
- Build stage only uses the network (Debian packages + official curl source from GitHub).
- Test runs with `--network none --cap-drop ALL --security-opt no-new-privileges --memory 2g
  --pids-limit 512 --rm`, no host mounts.
- Only curl's own test suite runs. No third-party PoC code.

## Candidate choice
Of 33 sanitizer-observable curl CVEs (`dataset/index/curl_cves.csv`), only **4 fix commits add a
regression test** (CVE-2019-5435 → test1559, CVE-2023-38545 → test728, CVE-2024-7264 →
test1656, CVE-2026-111480 → test3235/3236). Picked **CVE-2023-38545** (SOCKS5 heap overflow,
CWE-122, High): fix `fb4415d8ae`, vulnerable = its parent `09e25b9d94`.

## Result

| Build | Commit | test 728 | ASan |
|---|---|---|---|
| vulnerable | `09e25b9d94` | **FAILED** (`connection to proxy closed`; trace shows the buggy path "server resolving disabled for hostnames of length > 255") | no report |
| fixed | `fb4415d8ae` | **OK** (clean error "destination hostname is too long") | no report |

**The recipe works:** both builds compile reproducibly (~3–4 min each) and the maintainers'
regression test **distinguishes vulnerable from fixed**.

**But this is not a memory-error reproduction.** Test 728 checks the fix's behaviour. The heap
overflow needs a hostname longer than curl's receive buffer (tens of KB, not 256 bytes) plus a
slow SOCKS handshake, which the test does not create. ASan therefore saw no memory error.

## Findings
1. **Two different execution labels are needed:** `differential` (behaviour differs
   between vulnerable and fixed builds) vs `sanitizer-confirmed` (ASan/UBSan report on
   vulnerable, clean on fixed). Calling the first "reproduced" would overstate results.
2. **Maintainer regression tests are scarce:** 4 of 33 candidates (12%). Most CVE fixes
   ship without a test, so most execution ground truth will need a separate PoC, which means
   the untrusted-code sandbox rules apply in full.
3. **Toolchain pitfall (affects anyone reproducing on Docker Desktop/WSL2):** the WSL2
   kernel (6.6.87.2) uses `vm.mmap_rnd_bits=32`. With that setting, the ASan runtime in
   Debian 12's GCC 12 loops forever at startup, which hung `./configure` (first attempt froze the
   engine). Fix: Debian 13 (GCC 14) base image. Verified with a minimal heap-overflow program
   before rebuilding.

