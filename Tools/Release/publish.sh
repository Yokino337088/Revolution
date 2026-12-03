#!/usr/bin/env bash
# 将全部已验收的附件放到草稿。GitHub 回读一致后才公开，重试沿用这轮的草稿。
set -euo pipefail

output=$1
tag="revolution-build-$GITHUB_RUN_ID"
metadata="$RUNNER_TEMP/revolution-release.json"
remote_assets="$RUNNER_TEMP/revolution-uploaded-assets.json"
notes="$RUNNER_TEMP/revolution-release-notes.md"

# 若同名标签已存在，只接受它指向本轮构建提交。
refs=$(git ls-remote --tags origin "refs/tags/$tag" "refs/tags/$tag^{}")
if [[ -n "$refs" ]]; then
  target=$(printf '%s\n' "$refs" | awk '$2 ~ /\^\{\}$/ { peeled=$1; next } { tag=$1 } END { print peeled != "" ? peeled : tag }')
  [[ "$target" == "$GITHUB_SHA" ]]
fi

if ! gh release view "$tag" --json databaseId,isDraft,targetCommitish,url > "$metadata"; then
  {
    printf '源码提交 `%s`\n\n[本次 Actions 构建](%s/%s/actions/runs/%s)\n\n' "$GITHUB_SHA" "$GITHUB_SERVER_URL" "$GITHUB_REPOSITORY" "$GITHUB_RUN_ID"
    printf '%s\n' '先导入 Revolution.unitypackage，再按需导入 Gal、HotUpdate 或 RevAsset。' \
      'Python 工具压缩包包含启动脚本。Windows 桌面工具解压后运行对应 EXE。Android 测试台 APK 是调试构建。' \
      'release-manifest.json 列出全部成品。可用 SHA256SUMS.txt 核对下载的文件。'
  } > "$notes"
  gh release create "$tag" --target "$GITHUB_SHA" --draft \
    --title "Revolution 全部产物 #$GITHUB_RUN_NUMBER" --notes-file "$notes"
  gh release view "$tag" --json databaseId,isDraft,targetCommitish,url > "$metadata"
fi
[[ $(jq -er .targetCommitish "$metadata") == "$GITHUB_SHA" ]]
release_id=$(jq -er .databaseId "$metadata")
draft=$(jq -r .isDraft "$metadata")
if [[ "$draft" == true ]]; then
  gh release upload "$tag" "$output"/* --clobber
fi
gh api "repos/$GH_REPO/releases/$release_id/assets?per_page=100" > "$remote_assets"
python -B Tools/Release/release.py verify-remote "$output" "$remote_assets"
if [[ "$draft" == true ]]; then
  gh release edit "$tag" --draft=false >/dev/null
fi
url=$(gh release view "$tag" --json isDraft,url --jq 'select(.isDraft == false) | .url')
test -n "$url"
printf '### Revolution 成品已公开\n\n- [打开 Release](%s)\n- 源码提交 `%s`\n' "$url" "$GITHUB_SHA" >> "$GITHUB_STEP_SUMMARY"
