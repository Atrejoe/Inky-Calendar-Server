#!/usr/bin/env bash
# Prints the version of the checked out commit, derived from the latest vX.Y.Z git tag:
# - on a release tag:          X.Y.Z
# - N commits after a tag:     X.Y.(Z+1)-dev.N  (pre-release of the next patch version)
# - when there is no tag yet:  0.0.0-dev.N
# Requires the full history and tags (actions/checkout with fetch-depth: 0).
set -euo pipefail

tag=$(git describe --tags --abbrev=0 --match 'v[0-9]*.[0-9]*.[0-9]*' 2>/dev/null || true)
if [[ -z "$tag" ]]; then
  echo "0.0.0-dev.$(git rev-list --count HEAD)"
  exit 0
fi

version=${tag#v}
count=$(git rev-list --count "$tag"..HEAD)
if [[ "$count" -eq 0 ]]; then
  echo "$version"
  exit 0
fi

IFS=. read -r major minor patch <<< "${version%%-*}"
echo "$major.$minor.$((patch + 1))-dev.$count"
