#!/bin/bash
# Test, build and package Moss for macOS, locally and in CI.
set -euo pipefail

usage() {
    cat <<'EOF'
Usage: macos/scripts/build.sh [--debug | --test]

  (no option)  Build the universal release app, zip and checksum in artifacts/
  --debug      Build a debug app for this Mac only, without a zip
  --test       Run the Swift tests without packaging

Set MOSS_SIGN_IDENTITY to sign with a certificate and the hardened runtime.
Without it the app gets an ad-hoc signature.
EOF
}

fail() {
    echo "error: $*" >&2
    exit 1
}

mode=release
[ $# -le 1 ] || { usage >&2; exit 2; }
case "${1:-}" in
    '') ;;
    --debug) mode=debug ;;
    --test) mode=test ;;
    -h|--help) usage; exit 0 ;;
    *) usage >&2; exit 2 ;;
esac

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)
macos="$root/macos"
artifacts="$root/artifacts"
live="$root/src/Moss.Windows/Art/Live"
pet="$macos/node_modules/getmoss"

[ "$(uname -s)" = Darwin ] || fail 'Moss for macOS must be built on a Mac'
for tool in swift node npm sips iconutil plutil lipo strip codesign ditto shasum; do
    command -v "$tool" >/dev/null || fail "$tool is missing. Install Xcode and Node.js with npm."
done

version=$(sed -n 's:.*<Version>[[:space:]]*\([^<[:space:]]*\)[[:space:]]*</Version>.*:\1:p' "$root/Directory.Build.props")
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || fail "Invalid Moss version '$version'"

# Seal the repository setting into the signed bundle. Never take a server from
# a build agent's environment, user preferences or command-line arguments.
origin=$(node - "$root/config/service-origin.txt" <<'NODE'
const value = require("node:fs").readFileSync(process.argv[2], "utf8").replace(/\r?\n$/, "");
if (value !== "disabled") {
    const host = value.slice(8);
    const parts = host.split(".");
    if (!value.startsWith("https://") || host.length > 253 || host.endsWith(".localhost") ||
        parts.length < 2 || !/[a-z]/.test(parts.at(-1)) ||
        parts.some(part => !/^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$/.test(part)) ||
        new URL(value).origin !== value) throw Error("Invalid Moss service origin");
}
process.stdout.write(value);
NODE
)

echo 'Installing the pinned pet sounds'
(cd "$macos" && npm ci --ignore-scripts --no-audit --no-fund)

# Stage on the destination filesystem so we can rename the verified bundle
# into place. Only the private staging directory is ever recursively removed.
mkdir -p "$artifacts"
stage=$(mktemp -d "$artifacts/.moss-mac.XXXXXX")
cleanup() {
    # A failed rename must leave the previous app available for recovery.
    if [ -e "$stage/previous.app" ] && [ ! -e "$artifacts/Moss.app" ]; then
        mv "$stage/previous.app" "$artifacts/Moss.app" || return 1
    fi
    rm -rf "$stage"
}
trap cleanup EXIT
app="$stage/Moss.app"
resources="$app/Contents/Resources"
mkdir -p "$app/Contents/MacOS" "$resources/art" "$resources/licenses"

# Windows and macOS share the same generated drawing functions.
cp "$live/commands.js" "$live/companions.js" "$macos/Art/frame.js" "$resources/art/"
cp -R "$pet/sounds" "$resources/sounds"
cp "$root/LICENSE" "$resources/licenses/Moss-LICENSE.txt"
cp "$pet/LICENSE" "$resources/licenses/getmoss-LICENSE.txt"
find "$resources" -name .DS_Store -delete

if [ "$mode" = test ]; then
    MOSS_ART_DIR="$resources/art" MOSS_SOUND_DIR="$resources/sounds" \
        swift test --package-path "$macos"
    echo 'All macOS tests passed'
    exit 0
fi

if [ "$mode" = debug ]; then
    archs=$(uname -m)
else
    archs='arm64 x86_64'
fi
for arch in $archs; do
    echo "Building Moss $version ($mode, $arch)"
    swift build --package-path "$macos" -c "$mode" --arch "$arch" --product Moss
    bin=$(swift build --package-path "$macos" -c "$mode" --arch "$arch" --show-bin-path)
    cp "$bin/Moss" "$stage/Moss-$arch"
done
lipo -create "$stage"/Moss-* -output "$app/Contents/MacOS/Moss"
# Local source paths stay out of the release binary.
[ "$mode" = debug ] || strip -S -x "$app/Contents/MacOS/Moss"

iconset="$stage/Moss.iconset"
mkdir "$iconset"
for size in 16 32 128 256 512; do
    for scale in 1 2; do
        pixels=$((size * scale))
        name="icon_${size}x${size}"
        [ "$scale" = 1 ] || name="$name@2x"
        sips -z "$pixels" "$pixels" "$root/assets/branding/moss-logo.png" \
            --out "$iconset/$name.png" >/dev/null
    done
done
iconutil -c icns "$iconset" -o "$resources/Moss.icns"

plist="$app/Contents/Info.plist"
cp "$macos/Info.plist" "$plist"
plutil -replace CFBundleShortVersionString -string "$version" "$plist"
plutil -replace CFBundleVersion -string "$version" "$plist"
plutil -insert MossServiceOrigin -string "$origin" "$plist"

chmod -R u+w,go-w "$app"
xattr -cr "$app"
if [ -n "${MOSS_SIGN_IDENTITY:-}" ]; then
    codesign --force --options runtime --timestamp --sign "$MOSS_SIGN_IDENTITY" "$app"
else
    codesign --force --sign - "$app"
fi

verify() {
    local bundle="$1" file arch
    [ -z "$(find "$bundle" -type l -print)" ] || fail 'Unexpected link inside the app'
    plutil -lint "$bundle/Contents/Info.plist"
    [ "$(plutil -extract CFBundleShortVersionString raw "$bundle/Contents/Info.plist")" = "$version" ] ||
        fail 'The app has the wrong version'
    [ "$(plutil -extract MossServiceOrigin raw "$bundle/Contents/Info.plist")" = "$origin" ] ||
        fail 'The app has the wrong service origin'
    for file in MacOS/Moss Resources/Moss.icns \
        Resources/licenses/Moss-LICENSE.txt Resources/licenses/getmoss-LICENSE.txt; do
        [ -s "$bundle/Contents/$file" ] || fail "The app is missing $file"
    done
    cmp "$live/commands.js" "$bundle/Contents/Resources/art/commands.js"
    cmp "$live/companions.js" "$bundle/Contents/Resources/art/companions.js"
    cmp "$macos/Art/frame.js" "$bundle/Contents/Resources/art/frame.js"
    diff -r "$pet/sounds" "$bundle/Contents/Resources/sounds"
    for arch in $archs; do
        lipo "$bundle/Contents/MacOS/Moss" -verify_arch "$arch" || fail "The app does not support $arch"
    done
    codesign --verify --all-architectures --strict --verbose=2 "$bundle"
}
verify "$app"

# Replace only this script's own output. Other packages share artifacts/.
target="$artifacts/Moss.app"
[ ! -L "$target" ] || fail "Refusing to replace a symlink at $target"
if [ -e "$target" ]; then
    [ "$(plutil -extract CFBundleIdentifier raw "$target/Contents/Info.plist")" = dev.aryanastra.moss ] ||
        fail "Unexpected bundle at $target"
fi
if [ "$mode" = release ]; then
    name="Moss-$version-macos-universal"
    (cd "$stage" && ditto -c -k --norsrc --noextattr --noqtn --keepParent Moss.app "$name.zip")
    ditto -x -k "$stage/$name.zip" "$stage/unpacked"
    verify "$stage/unpacked/Moss.app"
    "$stage/unpacked/Moss.app/Contents/MacOS/Moss" --smoke-test
    (cd "$stage" && shasum -a 256 "$name.zip" >"$name.sha256")
    (cd "$stage" && shasum -a 256 -c "$name.sha256")
    for file in "$artifacts/$name.zip" "$artifacts/$name.sha256"; do
        [ ! -d "$file" ] && [ ! -L "$file" ] || fail "Unexpected output at $file"
    done
    mv -f "$stage/$name.zip" "$stage/$name.sha256" "$artifacts/"
fi
if [ -d "$target" ]; then mv "$target" "$stage/previous.app"; fi
mv "$app" "$target"

echo "Built $artifacts/Moss.app ($(lipo -archs "$target/Contents/MacOS/Moss"))"
if [ "$mode" = release ]; then
    cat "$artifacts/$name.sha256"
fi
