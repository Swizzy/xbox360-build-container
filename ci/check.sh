#!/usr/bin/env bash
# Runs the tests, builds the image, and makes sure that there are no XDK files in the repo or the image.
# It needs only Docker, so it runs on your computer as well as on GitHub.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
image=xbox360-build

step() {
    echo "Step $1/4 [$((SECONDS / 60))m $((SECONDS % 60))s]: $2 ..."
}

step 1 "Running the tests"
docker build --target test --progress plain "$here"

step 2 "Building the image"
"$here/ci/build-image.sh" "$image"
docker run --rm "$image" --version

step 3 "Looking for XDK files in the repo and all of its commits"
docker run --rm --security-opt label=disable --volume "$here:/repo:ro" "$image" check-leaks /repo/xdk-checksums.txt /repo

step 4 "Looking for XDK files in the image"
docker run --rm --security-opt label=disable --volume "$here/xdk-checksums.txt:/xdk-checksums.txt:ro" "$image" check-folder /xdk-checksums.txt /

echo "All checks passed in $((SECONDS / 60))m $((SECONDS % 60))s."
