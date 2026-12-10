# ReportTruth execution harness: build curl at one commit with AddressSanitizer.
#
# Build args:
#   COMMIT      curl commit to build (vulnerable = parent of fix, fixed = fix commit)
#   TEST_FROM   commit to take the regression test file from (the fix commit)
#   TEST_ID     curl test number to run (e.g. 728)
#
# Only the build stage uses the network (apt + official curl source from GitHub).
# The test runs later with `docker run --network none`. It uses only curl's own
# test suite and local test servers; no third-party PoC code is executed.
# trixie (GCC 14): the bookworm GCC 12 ASan runtime hangs at startup when
# vm.mmap_rnd_bits=32, which the Docker Desktop WSL2 kernel uses.
FROM debian:trixie-slim@sha256:8aa5a7bf5a1955bddbe7d74fcdd0b91ab30e74362a8b73af672b0481b35b44a0

RUN apt-get update && apt-get install -y --no-install-recommends \
        ca-certificates git build-essential autoconf automake libtool \
        pkg-config perl python3 \
    && rm -rf /var/lib/apt/lists/*

ARG COMMIT
ARG TEST_FROM
ARG TEST_ID
RUN git clone --quiet https://github.com/curl/curl.git /src \
    && cd /src && git checkout --quiet "$COMMIT" \
    && git show "$TEST_FROM:tests/data/test$TEST_ID" > "tests/data/test$TEST_ID" \
    && git log -1 --format='built commit: %H %s' > /BUILD_INFO

WORKDIR /src
ENV CFLAGS="-fsanitize=address -fno-omit-frame-pointer -g -O1" \
    LDFLAGS="-fsanitize=address" \
    ASAN_OPTIONS="detect_leaks=0:abort_on_error=0"
RUN autoreconf -fi >/dev/null \
    && ./configure --disable-shared --without-ssl --without-libpsl \
         --without-zlib --without-brotli --without-zstd --without-nghttp2 \
         --without-libidn2 --disable-ldap >/dev/null \
    && make -j2 >/dev/null \
    && make -C tests -j2 >/dev/null

ENV TEST_ID=${TEST_ID}
CMD cat /BUILD_INFO && cd tests && perl runtests.pl -a -p "$TEST_ID"; \
    echo "--- curl stderr/valgrind/asan logs ---"; \
    cat log/stderr$TEST_ID log/*/stderr$TEST_ID 2>/dev/null | grep -A25 -m1 'AddressSanitizer' || echo "no AddressSanitizer report"
