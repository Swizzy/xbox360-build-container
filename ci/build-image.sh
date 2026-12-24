#!/usr/bin/env bash
# Builds the image with the version and the commit it is made from. On a commit without a version tag, the version is 0.0.0-dev.
set -euo pipefail

if [ $# -lt 1 ]; then
    echo "Usage: ci/build-image.sh <image name> [options for docker build]" >&2
    exit 1
fi

name="$1"
shift

here="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
tag="$(git -C "$here" tag --points-at HEAD --list 'v[0-9]*' | tail -n 1)"
version="${tag#v}"
commit="$(git -C "$here" describe --always --dirty --abbrev=40 --exclude '*')"

docker build --target runtime --tag "$name" --build-arg "VERSION=${version:-0.0.0-dev}" --build-arg "COMMIT=$commit" --progress plain "$@" "$here"
