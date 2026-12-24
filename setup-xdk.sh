#!/usr/bin/env bash
# Sets up your own XDK installer for builds. The files stay in a Docker volume on this computer.
set -euo pipefail

if [ $# -ne 1 ]; then
    echo "Usage: ./setup-xdk.sh <XDKSetupXenon21256.17.exe>" >&2
    exit 1
fi

if [ ! -f "$1" ]; then
    echo "Not found: $1" >&2
    exit 1
fi

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
installer="$(realpath "$1")"
name="$(basename "$installer")"
volume="${XBOX360_XDK_VOLUME:-xbox360-xdk}"

# A release names its finished image in image.txt. In a clone of the repo there is no such file, so the image is built.
if [ -f "$here/image.txt" ]; then
    published="$(<"$here/image.txt")"
    echo "[1/2] Downloading the image (more than 1 GB the first time) ..."
    docker pull "$published"
    docker tag "$published" xbox360-build
else
    echo "[1/2] Building the image (a few minutes the first time) ..."
    commit=""
    if [ -e "$here/.git" ] && command -v git >/dev/null; then
        commit="$(git -C "$here" describe --always --dirty --abbrev=40 --exclude '*')" || echo "Without the commit in its version, because git cannot tell it."
    fi

    docker build --target runtime --tag xbox360-build --build-arg "COMMIT=$commit" "$here"
fi

echo "[2/2] Setting up the XDK in the Docker volume '$volume' ..."
# The container only sees a pipe, so it is told when a terminal shows its output.
color=()
if [ -t 1 ] && [ -z "${NO_COLOR:-}" ]; then
    color=(--env XBOX360_BUILD_COLOR=1)
fi

# The label option lets the container read the installer on systems with SELinux.
docker run --rm --security-opt label=disable ${color[@]+"${color[@]}"} --mount "type=bind,source=$installer,target=/installer/$name,readonly" \
    --volume "$volume:/xdk" xbox360-build install-xdk "/installer/$name" /xdk
