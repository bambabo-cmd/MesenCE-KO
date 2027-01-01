#!/usr/bin/env bash
# 이전 저장소의 릴리스를 오래된 것부터 옮겨 온다. 이미 있는 태그는 건너뛴다.
# DRY_RUN=1 이면 내려받아 해시만 확인한다.
set -euo pipefail
SRC=bambabo-cmd/retro-korean-patches
work=$(mktemp -d)
gh api "repos/$SRC/releases?per_page=100" > "$work/all.json"
jq -c --arg p "$PREFIX" '[.[] | select((.tag_name | startswith($p)) and (.draft | not))] | sort_by(.published_at) | .[]' "$work/all.json" > "$work/list"
[ -s "$work/list" ] || { echo "옮길 릴리스가 없습니다"; exit 1; }
while IFS= read -r rel <&3; do
  tag=$(jq -r .tag_name <<< "$rel"); title=$(jq -r .name <<< "$rel")
  if [ -z "${DRY_RUN:-}" ] && gh release view "$tag" -R "$GITHUB_REPOSITORY" > /dev/null 2>&1; then
    echo "이미 있음: $tag"; continue
  fi
  dir="$work/$tag"; mkdir "$dir"
  jq -r '.assets[] | [.name, .browser_download_url, .digest] | @tsv' <<< "$rel" > "$work/assets"
  while IFS=$'\t' read -r name url digest <&4; do
    curl -fsSL --retry 3 -o "$dir/$name" "$url" < /dev/null
    echo "${digest#sha256:}  $dir/$name" | sha256sum -c --quiet
  done 4< "$work/assets"
  echo "확인함: $tag ($(ls "$dir" | wc -l)개)"
  [ -n "${DRY_RUN:-}" ] && continue
  jq -r '.body // ""' <<< "$rel" > "$work/body.md"
  flags=(); [ "$(jq -r .prerelease <<< "$rel")" = true ] && flags+=(--prerelease)
  # 파일을 모두 올린 뒤에 공개한다.
  gh release create "$tag" "$dir"/* -R "$GITHUB_REPOSITORY" --target "$GITHUB_SHA" --title "$title" --notes-file "$work/body.md" --draft "${flags[@]}"
  gh release edit "$tag" -R "$GITHUB_REPOSITORY" --draft=false
done 3< "$work/list"
