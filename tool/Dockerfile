# ReportTruth GitHub Action image.
# Base images are pinned by digest; Dependabot proposes updates.
# Build stage compiles the CLI. Runtime stage contains only the .NET runtime and the app.
FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/ ./src/
RUN dotnet publish src/ReportTruth.Cli -c Release -o /app --nologo -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:11.0@sha256:2aab48e9619381d996363a9cdfc23d7f3b3c33a4d86f79e8c5c5b9be716ed7ab
LABEL org.opencontainers.image.source="https://github.com/singhharvendra/ReportTruth" \
      org.opencontainers.image.description="ReportTruth: asks for missing evidence in bug and security reports; never closes issues" \
      org.opencontainers.image.licenses="MIT"
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
COPY --from=build /app /app
# GitHub runs Docker actions as root and mounts the workspace; the app reads only the event
# file and environment, and talks only to the GitHub API.
ENTRYPOINT ["dotnet", "/app/reporttruth.dll"]
