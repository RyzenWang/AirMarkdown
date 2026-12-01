#!/usr/bin/env bash
set -euo pipefail

rid="${1:?usage: pack.sh <linux-x64|linux-arm64|osx-arm64|osx-x64>}"
root="$(cd "$(dirname "$0")/../.." && pwd)"
version="$(sed -n 's/.*<Version>\([^<]*\)<\/Version>.*/\1/p' "$root/Directory.Build.props" | head -n1)"
if [ -z "$version" ]; then
  echo "Version not found in Directory.Build.props" >&2
  exit 1
fi

publish_dir="$root/artifacts/publish/$rid"
out_dir="$root/artifacts"
mkdir -p "$out_dir"
rm -rf "$publish_dir"

dotnet publish "$root/src/AirMarkdown.App/AirMarkdown.App.csproj" \
  -c Release -r "$rid" --self-contained true \
  -p:PublishAot=true -p:StripSymbols=true \
  -o "$publish_dir"

if [[ "$rid" == linux-* ]]; then
  asset="$out_dir/AirMarkdown-$version-$rid.tar.gz"
  stage="$root/artifacts/pack-$rid"
  rm -rf "$stage"
  mkdir -p "$stage"
  cp -R "$publish_dir/." "$stage/"
  cp "$root/packaging/linux/airmarkdown.desktop" "$stage/"
  chmod +x "$stage/AirMarkdown"
  tar -czf "$asset" -C "$stage" .
elif [[ "$rid" == osx-* ]]; then
  asset="$out_dir/AirMarkdown-$version-$rid.zip"
  stage="$root/artifacts/pack-$rid"
  rm -rf "$stage"
  app="$stage/AirMarkdown.app"
  mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
  cp -R "$publish_dir/." "$app/Contents/MacOS/"
  cp "$root/packaging/macos/Info.plist" "$app/Contents/Info.plist"
  cp "$root/src/AirMarkdown.App/Assets/airmarkdown.png" "$app/Contents/Resources/airmarkdown.png"
  chmod +x "$app/Contents/MacOS/AirMarkdown"
  (cd "$stage" && zip -qr "$asset" "AirMarkdown.app")
else
  echo "Unsupported RID: $rid" >&2
  exit 1
fi

if command -v sha256sum >/dev/null 2>&1; then
  sha256sum "$asset" > "$out_dir/SHA256SUMS.txt"
else
  shasum -a 256 "$asset" > "$out_dir/SHA256SUMS.txt"
fi
echo "Published $asset"
