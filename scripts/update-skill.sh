#!/usr/bin/env bash
# Takes a copy of the skill eavfw from the EAVFW repository, where it is written, to the tool that carries it.
#
#   scripts/update-skill.sh [<repository>] [<commit>]    take a new copy. The newest commit on the main branch without <commit>
#   scripts/update-skill.sh --check [<repository>]       return 1 when the copy is not the one of the commit it came from
#
# <repository> is an address or a folder with a checkout. Only what is committed is taken.
set -euo pipefail

skill=.claude/skills/eavfw
here=$(cd "$(dirname "${BASH_SOURCE[0]}")/../src/EAVFW.Cli/Skill" && pwd)
copy=$here/content
source_file=$here/source-commit.txt

check=false
if [ "${1:-}" = --check ]; then
  check=true
  shift
fi
repository=${1:-https://github.com/EAVFW/EAVFW}
commit=${2:-HEAD}
if $check; then
  commit=$(tr -d '[:space:]' < "$source_file")
fi

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

if [ -d "$repository" ]; then
  checkout=$repository
else
  checkout=$work/repository
  git init -q --bare "$checkout"
  if ! git -C "$checkout" fetch -q --depth 1 "$repository" "$commit"; then
    echo "update-skill: error: $repository does not have the commit $commit. Take a new copy: scripts/update-skill.sh" >&2
    exit 1
  fi
  commit=FETCH_HEAD
fi

if ! commit=$(git -C "$checkout" rev-parse --verify -q "$commit^{commit}"); then
  echo "update-skill: error: $repository does not have that commit." >&2
  exit 1
fi
if ! git -C "$checkout" cat-file -e "$commit:$skill/SKILL.md" 2>/dev/null; then
  echo "update-skill: error: there is no $skill/SKILL.md in commit $commit." >&2
  exit 1
fi

mkdir "$work/skill"
git -C "$checkout" archive --format=tar "$commit:$skill" | tar -x -C "$work/skill"

if $check; then
  if ! diff -r --strip-trailing-cr "$work/skill" "$copy"; then
    echo "update-skill: error: the copy of the skill is not the one of commit $commit. Change the skill in the EAVFW repository, and take a new copy: scripts/update-skill.sh" >&2
    exit 1
  fi
  echo "The copy of the skill is the one of commit $commit."
  exit 0
fi

rm -rf "$copy"
mkdir "$copy"
cp -R "$work/skill/." "$copy/"
echo "$commit" > "$source_file"
echo "Took the skill of commit $commit: $(find "$copy" -type f | wc -l | tr -d ' ') files."
