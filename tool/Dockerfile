# ReportTruth GitHub Action image (D23: .NET only).
# Build stage compiles the CLI. Runtime stage contains only the .NET runtime and the app.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/ ./src/
RUN dotnet publish src/ReportTruth.Cli -c Release -o /app --nologo -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
COPY --from=build /app /app
# GitHub runs Docker actions as root and mounts the workspace; the app reads only the event
# file and environment, and talks only to the GitHub API.
ENTRYPOINT ["dotnet", "/app/reporttruth.dll"]
