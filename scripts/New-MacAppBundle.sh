#!/usr/bin/env bash
set -euo pipefail

# Directory.Build.props のバージョンを用いて MonitorControl.Mac を単一実行ファイル化し、
# macOS 用の MonitorControl.app バンドルを生成します。

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
PROJECT_PATH="${REPO_ROOT}/src/MonitorControl.Mac/MonitorControl.Mac.csproj"
PROPS_PATH="${REPO_ROOT}/Directory.Build.props"
ICO_PATH="${REPO_ROOT}/src/MonitorControl/Assets/app.ico"

RID="osx-arm64"
OUTPUT_ROOT="${REPO_ROOT}/artifacts/mac"
NO_RESTORE=""
VERSION=""
SIGNING_IDENTITY="${MACOS_SIGNING_IDENTITY:--}"
ENTITLEMENTS_PATH="${SCRIPT_DIR}/MonitorControl.Mac.entitlements"

while [[ $# -gt 0 ]]; do
    case "$1" in
        -r|--rid)
            RID="$2"
            shift 2
            ;;
        -o|--output)
            OUTPUT_ROOT="$2"
            shift 2
            ;;
        -v|--version)
            VERSION="$2"
            shift 2
            ;;
        -i|--identity)
            SIGNING_IDENTITY="$2"
            shift 2
            ;;
        --no-restore)
            NO_RESTORE="--no-restore"
            shift
            ;;
        *)
            echo "不明な引数: $1" >&2
            echo "使い方: $0 [--rid osx-arm64|osx-x64] [--output <dir>] [--version <ver>] [--identity <cert>] [--no-restore]" >&2
            exit 1
            ;;
    esac
done

if [[ -z "${VERSION}" ]]; then
    VERSION="$(sed -n 's/.*<VersionPrefix>\([^<]*\)<\/VersionPrefix>.*/\1/p' "${PROPS_PATH}" | head -n 1)"
fi
if [[ -z "${VERSION}" ]]; then
    VERSION="0.0.0"
fi

PUBLISH_DIR="${OUTPUT_ROOT}/publish-${RID}"
APP_DIR="${OUTPUT_ROOT}/MonitorControl.app"
CONTENTS_DIR="${APP_DIR}/Contents"
MACOS_DIR="${CONTENTS_DIR}/MacOS"
RESOURCES_DIR="${CONTENTS_DIR}/Resources"

echo "==> MonitorControl.Mac v${VERSION} (${RID}) を単一ファイルとして公開しています..."
dotnet publish "${PROJECT_PATH}" \
    -c Release \
    -r "${RID}" \
    ${NO_RESTORE} \
    --self-contained true \
    -p:PublishSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:Version="${VERSION}" \
    -o "${PUBLISH_DIR}"

BINARY_SRC="${PUBLISH_DIR}/MonitorControl.Mac"
if [[ ! -f "${BINARY_SRC}" ]]; then
    echo "公開バイナリが見つかりません: ${BINARY_SRC}" >&2
    exit 1
fi

echo "==> MonitorControl.app バンドルを構築しています..."
rm -rf "${APP_DIR}"
mkdir -p "${MACOS_DIR}" "${RESOURCES_DIR}"

cp "${BINARY_SRC}" "${MACOS_DIR}/MonitorControl"
chmod +x "${MACOS_DIR}/MonitorControl"

# app.ico から macOS 用 icns アイコンを生成する
if [[ -f "${ICO_PATH}" ]] && command -v sips >/dev/null 2>&1; then
    BASE_PNG="/tmp/monitorcontrol-icon-base-$$.png"
    ICON_512_PNG="/tmp/monitorcontrol-icon-512-$$.png"
    if sips -s format png "${ICO_PATH}" --out "${BASE_PNG}" >/dev/null 2>&1 \
        && sips -z 512 512 "${BASE_PNG}" --out "${ICON_512_PNG}" >/dev/null 2>&1; then
        sips -s format icns "${ICON_512_PNG}" --out "${RESOURCES_DIR}/app.icns" >/dev/null 2>&1 || true
    fi
    rm -f "${BASE_PNG}" "${ICON_512_PNG}"
fi

cat > "${CONTENTS_DIR}/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleDevelopmentRegion</key>
    <string>ja</string>
    <key>CFBundleDisplayName</key>
    <string>MonitorControl</string>
    <key>CFBundleExecutable</key>
    <string>MonitorControl</string>
    <key>CFBundleIconFile</key>
    <string>app.icns</string>
    <key>CFBundleIdentifier</key>
    <string>com.monitorcontrol.mac</string>
    <key>CFBundleInfoDictionaryVersion</key>
    <string>6.0</string>
    <key>CFBundleName</key>
    <string>MonitorControl</string>
    <key>CFBundlePackageType</key>
    <string>APPL</string>
    <key>CFBundleShortVersionString</key>
    <string>${VERSION}</string>
    <key>CFBundleVersion</key>
    <string>${VERSION}</string>
    <key>LSMinimumSystemVersion</key>
    <string>13.0</string>
    <key>NSHighResolutionCapable</key>
    <true/>
</dict>
</plist>
PLIST

if command -v codesign >/dev/null 2>&1; then
    if [[ "${SIGNING_IDENTITY}" != "-" && -n "${SIGNING_IDENTITY}" ]]; then
        echo "==> Developer ID 署名（Hardened Runtime）を適用しています..."
        codesign --force --timestamp --options runtime \
            --entitlements "${ENTITLEMENTS_PATH}" \
            --sign "${SIGNING_IDENTITY}" \
            "${MACOS_DIR}/MonitorControl"
        codesign --force --timestamp --options runtime \
            --entitlements "${ENTITLEMENTS_PATH}" \
            --sign "${SIGNING_IDENTITY}" \
            "${APP_DIR}"
    else
        echo "==> アドホック署名を適用しています..."
        codesign --force --deep --sign - "${APP_DIR}"
    fi
    codesign --verify --deep --strict --verbose=2 "${APP_DIR}"
fi

ZIP_PATH="${OUTPUT_ROOT}/MonitorControl-${VERSION}-${RID}.zip"
if command -v ditto >/dev/null 2>&1; then
    echo "==> 配布用 ZIP を生成しています..."
    rm -f "${ZIP_PATH}"
    ditto -c -k --sequesterRsrc --keepParent "${APP_DIR}" "${ZIP_PATH}"
fi

DMG_PATH="${OUTPUT_ROOT}/MonitorControl-${VERSION}-${RID}.dmg"
if command -v hdiutil >/dev/null 2>&1; then
    echo "==> 配布用 DMG を生成しています..."
    DMG_STAGING_DIR="${OUTPUT_ROOT}/dmg-staging-${RID}"
    rm -rf "${DMG_STAGING_DIR}" "${DMG_PATH}"
    mkdir -p "${DMG_STAGING_DIR}"
    ditto "${APP_DIR}" "${DMG_STAGING_DIR}/MonitorControl.app"
    ln -s /Applications "${DMG_STAGING_DIR}/Applications"
    hdiutil create -volname "MonitorControl" -srcfolder "${DMG_STAGING_DIR}" -ov -format UDZO "${DMG_PATH}"
    rm -rf "${DMG_STAGING_DIR}"

    if command -v codesign >/dev/null 2>&1 && [[ "${SIGNING_IDENTITY}" != "-" && -n "${SIGNING_IDENTITY}" ]]; then
        codesign --force --timestamp --sign "${SIGNING_IDENTITY}" "${DMG_PATH}"
    fi
fi

echo "==> 完了: ${APP_DIR}"
echo "    単一実行ファイル: ${BINARY_SRC}"
if [[ -f "${ZIP_PATH}" ]]; then
    echo "    配布用 ZIP: ${ZIP_PATH}"
fi
if [[ -f "${DMG_PATH}" ]]; then
    echo "    配布用 DMG: ${DMG_PATH}"
fi
