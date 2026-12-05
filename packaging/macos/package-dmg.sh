#!/usr/bin/env bash
set -euo pipefail

if [ "$#" -ne 3 ]; then
    echo "Usage: $0 <publish_dir> <output_dmg> <version>" >&2
    exit 1
fi

PUBLISH_DIR="$1"
OUTPUT_DMG="$2"
VERSION="$3"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
ICON_PNG="$REPO_ROOT/packaging/icons/ywml.png"

WORK_DIR="$(mktemp -d)"
trap 'rm -rf "$WORK_DIR"' EXIT

APP_NAME="YWML"
APP_DIR="$WORK_DIR/$APP_NAME.app"
MACOS_DIR="$APP_DIR/Contents/MacOS"
RESOURCES_DIR="$APP_DIR/Contents/Resources"
ICONSET_DIR="$WORK_DIR/ywmlLogo.iconset"
DMG_STAGE="$WORK_DIR/dmg"

mkdir -p "$MACOS_DIR" "$RESOURCES_DIR" "$ICONSET_DIR" "$DMG_STAGE"

cp -R "$PUBLISH_DIR"/. "$MACOS_DIR"/
chmod +x "$MACOS_DIR/YWML.Desktop"

sed "s/__APP_VERSION__/$VERSION/g" "$SCRIPT_DIR/Info.plist" > "$APP_DIR/Contents/Info.plist"

for size in 16 32 64 128 256 512; do
    sips -z "$size" "$size" "$ICON_PNG" --out "$ICONSET_DIR/icon_${size}x${size}.png" >/dev/null
    double=$((size * 2))
    sips -z "$double" "$double" "$ICON_PNG" --out "$ICONSET_DIR/icon_${size}x${size}@2x.png" >/dev/null
done
rm -f "$ICONSET_DIR/icon_64x64.png" "$ICONSET_DIR/icon_64x64@2x.png"
iconutil -c icns "$ICONSET_DIR" -o "$RESOURCES_DIR/ywmlLogo.icns"

codesign --force --deep --sign - "$APP_DIR"

cp -R "$APP_DIR" "$DMG_STAGE/"
ln -s /Applications "$DMG_STAGE/Applications"

mkdir -p "$(dirname "$OUTPUT_DMG")"
hdiutil create -volname "$APP_NAME" -srcfolder "$DMG_STAGE" -ov -format UDZO "$OUTPUT_DMG"
