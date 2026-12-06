#!/usr/bin/env bash
set -euo pipefail

if [ "$#" -lt 2 ] || [ "$#" -gt 3 ]; then
    echo "Usage: $0 <publish_dir> <output_appimage> [appimagetool_path]" >&2
    exit 1
fi

PUBLISH_DIR="$1"
OUTPUT_APPIMAGE="$2"
APPIMAGETOOL="${3:-appimagetool}"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
ICON_PNG="$REPO_ROOT/packaging/icons/ywml.png"
DESKTOP_FILE="$SCRIPT_DIR/ywml.desktop"

WORK_DIR="$(mktemp -d)"
trap 'rm -rf "$WORK_DIR"' EXIT

APPDIR="$WORK_DIR/YWML.AppDir"
BIN_DIR="$APPDIR/usr/bin"
APPS_DIR="$APPDIR/usr/share/applications"

mkdir -p "$BIN_DIR" "$APPS_DIR"

cp -R "$PUBLISH_DIR"/. "$BIN_DIR"/
chmod +x "$BIN_DIR/YWML.Desktop"

cat > "$APPDIR/AppRun" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
HERE="$(dirname "$(readlink -f "$0")")"
exec "$HERE/usr/bin/YWML.Desktop" "$@"
EOF
chmod +x "$APPDIR/AppRun"

cp "$DESKTOP_FILE" "$APPDIR/ywml.desktop"
cp "$DESKTOP_FILE" "$APPS_DIR/ywml.desktop"

cp "$ICON_PNG" "$APPDIR/ywml.png"
cp "$ICON_PNG" "$APPDIR/.DirIcon"

mkdir -p "$(dirname "$OUTPUT_APPIMAGE")"

if "$APPIMAGETOOL" --appimage-extract-and-run --version >/dev/null 2>&1; then
    ARCH=x86_64 "$APPIMAGETOOL" --appimage-extract-and-run "$APPDIR" "$OUTPUT_APPIMAGE"
else
    ARCH=x86_64 "$APPIMAGETOOL" "$APPDIR" "$OUTPUT_APPIMAGE"
fi

chmod +x "$OUTPUT_APPIMAGE"
