#!/usr/bin/env bash
# Checks that a commit message (or pull request title) follows Conventional Commits:
#   <type>[(scope)][!]: <description>
# See https://www.conventionalcommits.org/
# Usage: check-commit-message.sh "<message>"   or   check-commit-message.sh --file <path>
set -euo pipefail

if [[ "${1:-}" = "--file" ]]; then
  message=$(cat "$2")
else
  message=${1:-}
fi

# First line that is not a comment (git adds comments to the commit message file)
header=$(printf '%s\n' "$message" | grep -v '^#' | sed -n '/[^[:space:]]/{p;q}')

types='feat|fix|perf|refactor|docs|style|test|build|ci|chore|revert'
pattern="^($types)(\([a-zA-Z0-9_./-]+\))?!?: [^[:space:]].*$"

# Allow commits git (or GitHub) generates
if [[ $header =~ ^(Merge |Revert \"|fixup! |squash! |amend! ) ]]; then
  exit 0
fi

if [[ ! $header =~ $pattern ]]; then
  cat >&2 <<MSG
Not a Conventional Commit: "$header"

Expected: <type>[(scope)][!]: <description>
  type:  one of ${types//|/, }
  !:     marks a breaking change (major version bump)
Examples:
  feat(calendar): show week numbers         -> minor version bump
  fix: prevent crash on empty calendar      -> patch version bump
  feat!: drop support for v1 panels         -> major version bump
  chore(deps): update ImageSharp            -> no release
See https://www.conventionalcommits.org/
MSG
  exit 1
fi

if [[ ${#header} -gt 100 ]]; then
  echo "Commit header is ${#header} characters, keep it at most 100: \"$header\"" >&2
  exit 1
fi
