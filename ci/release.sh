#!/usr/bin/env bash
# Publishes the image of a version, and makes the zip for users. GitHub runs it after ci/check.sh.
# Docker must be logged in to the registry.
set -euo pipefail

if [ $# -ne 3 ]; then
    echo "Usage: ci/release.sh <version tag> <owner/repo> <zip file>" >&2
    exit 1
fi

tag="$1"
repo="$2"
zip="$3"

if [[ ! "$tag" =~ ^v[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
    echo "Error: The tag '$tag' is not a version such as v1.0.0." >&2
    exit 1
fi

here="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
if [ "$(git -C "$here" tag --points-at HEAD --list 'v[0-9]*')" != "$tag" ]; then
    echo "Error: The commit must have the tag $tag, and no other version." >&2
    exit 1
fi

version="${tag#v}"
owner="${repo%%/*}"

# Names of images are always in lower case.
image="${REGISTRY:-ghcr.io}/${owner,,}/xbox360-build"

labels=(
    --label "org.opencontainers.image.source=https://github.com/$repo"
    --label "org.opencontainers.image.version=$version"
    --label "org.opencontainers.image.revision=$(git -C "$here" rev-parse HEAD)"
)

step() {
    echo "Step $1/4 [$((SECONDS / 60))m $((SECONDS % 60))s]: $2 ..."
}

step 1 "Building the image of version $version"
"$here/ci/build-image.sh" "$image:$version" "${labels[@]}"

step 2 "Publishing the image"
docker push "$image:$version"

step 3 "Checking that everybody can download it"
nobody="$(mktemp --directory)"
if ! DOCKER_CONFIG="$nobody" docker buildx imagetools inspect "$image:$version" >/dev/null; then
    echo "Error: $image:$version cannot be downloaded without a login. GitHub makes new packages private." >&2
    echo "Set the package to public once, in its settings on GitHub, and run this job again." >&2
    exit 1
fi

step 4 "Making the zip"
# The scripts ask for exactly this image, also if the version's name is given to another one later.
work="$(mktemp --directory)"
digests="$(docker inspect --format '{{range .RepoDigests}}{{println .}}{{end}}' "$image:$version")"
grep --max-count 1 "^$image@" <<<"$digests" >"$work/image.txt"
git -C "$here" archive --format zip --output "$(realpath "$zip")" --prefix "xbox360-build-$version/" --add-file "$work/image.txt" HEAD \
    build.ps1 build.sh setup-xdk.ps1 setup-xdk.sh README.md LICENSE THIRD-PARTY.md

echo "Version $version is published as $(cat "$work/image.txt")."
