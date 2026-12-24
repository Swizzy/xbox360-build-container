#!/usr/bin/env bash
# Builds an Xbox 360 solution in its own folder, with the tools in a container.
set -euo pipefail

usage() {
    cat <<'TEXT'
Usage: ./build.sh <project folder> [options]

  <project folder>         the folder with the .sln file
  --configuration <name>   what to build, Release_LTCG if not given
  --solution <file.sln>    which solution, if the folder has several or it is in a folder below
  --include-disabled       also build the projects that are switched off in this configuration
  --rebuild                run every custom build command again, also those that are up to date

Run ./setup-xdk.sh once before the first build.
TEXT
}

fail() {
    echo "Error: $*" >&2
    exit 1
}

case "${1:-}" in
    -h | --help)
        usage
        exit 0
        ;;
    "" | -*)
        usage >&2
        exit 1
        ;;
esac

case "$(uname -s)" in
    MINGW* | MSYS* | CYGWIN*) fail "This script is for Linux. On Windows, run build.ps1 in PowerShell." ;;
esac

[ -e "$1" ] || fail "Folder not found: $1"
[ -d "$1" ] || fail "Not a folder: $1. Give the folder that contains the .sln file."

project="$(cd -- "$1" && pwd -P)"
shift

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
volume="${XBOX360_XDK_VOLUME:-xbox360-xdk}"
image=xbox360-build

command -v docker >/dev/null || fail "Docker is not installed. See https://docs.docker.com/get-started/get-docker/"

if ! answer="$(docker version --format '{{.Server.Version}}' 2>&1)"; then
    echo "Docker says: $answer" >&2
    fail "Docker cannot be used. Is it running, and may your user use it?"
fi

docker image inspect "$image" >/dev/null 2>&1 || fail "The build image is missing. Run setup-xdk.sh first."
docker volume inspect "$volume" >/dev/null 2>&1 || fail "There is no XDK in the Docker volume '$volume'. Run setup-xdk.sh first."

# New files must belong to the user, not to root. In rootless Docker they do so when the container uses root.
user=(--user "$(id -u):$(id -g)")
for group in $(id -G); do
    user+=(--group-add "$group")
done

case "$(docker info --format '{{.SecurityOptions}}' 2>/dev/null)" in
    *name=rootless*) user=() ;;
esac

# The container sees only the project folder, so it cannot find a git repository that starts above it.
repo=()
folder="$project"
while [ "$folder" != / ]; do
    folder="$(dirname "$folder")"
    if [ -e "$folder/.git" ]; then
        repo=(--part-of-repo)
    fi
done

mkdir -p "$here/logs"
log="$(basename "$project")-$(date +%Y%m%d-%H%M%S).log"
echo "Project: $project"

# The container only sees a pipe, so it is told when a terminal shows its output.
color=()
if [ -t 1 ] && [ -z "${NO_COLOR:-}" ]; then
    color=(--env XBOX360_BUILD_COLOR=1)
fi

status=0
# The quotes allow commas in the path. The label option lets the container read the folder on systems with SELinux.
docker run --rm --init --security-opt label=disable ${user[@]+"${user[@]}"} ${color[@]+"${color[@]}"} \
    --mount "type=bind,\"source=${project//\"/\"\"}\",target=/src" \
    --mount "type=bind,\"source=${here//\"/\"\"}/logs\",target=/logs" \
    --mount "type=volume,source=$volume,target=/xdk,readonly" \
    "$image" build --log "/logs/$log" ${repo[@]+"${repo[@]}"} "$@" || status=$?

if [ -f "$here/logs/$log" ]; then
    echo "Full log: $here/logs/$log"
fi

exit "$status"
