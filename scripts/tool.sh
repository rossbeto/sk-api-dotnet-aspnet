#!/usr/bin/env bash
# Run a toolchain command in the pinned SDK image, so Docker is the only requirement (D-87).
#   scripts/tool.sh <command> [args...]          e.g. scripts/tool.sh dotnet test
# TOOLCHAIN=local runs the command on the host instead; TOOL_IMAGE=<image> runs it in another pinned image (linters). Caches live under ~/.cache/skeletons/toolchains/dotnet
# (owned by you; never inside the repository). The Docker socket is shared so Testcontainers can start Postgres.
set -euo pipefail
cd "$(dirname "$0")/.."
if [ "${TOOLCHAIN:-docker}" = local ]; then exec "$@"; fi
image=${TOOL_IMAGE:-mcr.microsoft.com/dotnet/sdk:10.0}
cache=${SK_TOOL_CACHE:-$HOME/.cache/skeletons/toolchains}/dotnet
mkdir -p "$cache/home"
tty=(); if [ -t 0 ] && [ -t 1 ]; then tty=(-it); fi
sock=(); if [ -S /var/run/docker.sock ]; then
  sock=(-v /var/run/docker.sock:/var/run/docker.sock --group-add "$(stat -c %g /var/run/docker.sock)")
fi
exec docker run --rm "${tty[@]}" --init --user "$(id -u):$(id -g)" --network host "${sock[@]}" \
  -v "$PWD:/work" -w /work -v "$cache:/cache" -e HOME=/cache/home \
  -e NUGET_PACKAGES=/cache/nuget \
  -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  -e DOTNET_NOLOGO=1 \
  -e DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
  -e TESTCONTAINERS_HOST_OVERRIDE=127.0.0.1 \
  "$image" "$@"

