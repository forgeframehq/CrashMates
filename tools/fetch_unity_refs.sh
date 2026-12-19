#!/usr/bin/env bash
# Pulls Unity's managed DLLs and built-in package sources out of the official GameCI editor
# image (no Docker daemon needed) so tools/compile_check.py can compile the game's C#.
# About 5 GB is streamed; only ~2 GB is kept, in /tmp/unityeditor.
set -euo pipefail
VERSION=$(sed -n 's/^m_EditorVersion: *//p' "$(dirname "$0")/../ProjectSettings/ProjectVersion.txt")
TAG="${VERSION}-base-4"
OUT=${1:-/tmp/unityeditor}
REG=https://registry-1.docker.io/v2/unityci/editor
TOKEN=$(curl -s "https://auth.docker.io/token?service=registry.docker.io&scope=repository:unityci/editor:pull" | python3 -c 'import sys,json;print(json.load(sys.stdin)["token"])')
ACCEPT='application/vnd.oci.image.index.v1+json, application/vnd.oci.image.manifest.v1+json, application/vnd.docker.distribution.manifest.v2+json'
IDX=$(curl -s -H "Authorization: Bearer $TOKEN" -H "Accept: $ACCEPT" "$REG/manifests/$TAG")
DIGEST=$(python3 -c 'import sys,json;d=json.loads(sys.argv[1]);print([m["digest"] for m in d["manifests"] if m["platform"]["os"]=="linux"][0])' "$IDX")
MAN=$(curl -s -H "Authorization: Bearer $TOKEN" -H "Accept: $ACCEPT" "$REG/manifests/$DIGEST")
LAYER=$(python3 -c 'import sys,json;d=json.loads(sys.argv[1]);print(max(d["layers"],key=lambda l:l["size"])["digest"])' "$MAN")
echo "Unity $VERSION: streaming layer $LAYER"
mkdir -p "$OUT"
curl -sL -H "Authorization: Bearer $TOKEN" "$REG/blobs/$LAYER" | tar -xz -C "$OUT" --wildcards --no-anchored \
  '*/Editor/Data/Managed/*' '*/Editor/Data/NetStandard/*' \
  '*/Editor/Data/Resources/PackageManager/BuiltInPackages/*' \
  '*/Editor/Data/Resources/PackageManager/ProjectTemplates/*'
echo "Done: $OUT/opt/unity/Editor/Data"
