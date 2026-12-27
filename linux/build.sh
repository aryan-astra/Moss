#!/usr/bin/env bash
# Build two distributions from the same self-contained publish tree.
set -euo pipefail
root=$(cd "$(dirname "$0")/.." && pwd -P)
cd "$root"
if [[ $(uname -sm) != 'Linux x86_64' ]]; then
    echo 'Build these packages on x86-64 Linux.' >&2
    exit 1
fi
version=$(sed -n 's:.*<Version>[[:space:]]*\([^<[:space:]]*\)[[:space:]]*</Version>.*:\1:p' Directory.Build.props)
[[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo 'Invalid project version.' >&2; exit 1; }
name="Moss-$version-linux-x64"
desktop=linux/dev.aryanastra.Moss.desktop
desktop-file-validate "$desktop"
mkdir -p artifacts
stage=$(mktemp -d "$root/artifacts/.moss-linux.XXXXXX")
trap 'rm -rf "$stage"' EXIT
app="$stage/$name"

dotnet publish src/Moss.Linux -c Release -r linux-x64 --self-contained true \
    -p:PublishTrimmed=true -p:DebugType=None -warnaserror -o "$app"
install -m 644 assets/branding/moss-logo.png "$app/moss.png"
install -m 644 LICENSE linux/README.md "$app/"
install -d "$app/licenses"
install -m 644 licenses/dotnet-runtime-{LICENSE,ThirdPartyNotices}.txt "$app/licenses/"
[[ "$("$app/Moss" --version)" == "Moss $version" ]]
[[ -z $(find "$app" \( -type l -o -name '*.pdb' \) -print) ]]

pkg="$stage/debian"
install -d "$pkg/usr/lib" "$pkg/usr/bin" "$pkg/usr/share/applications" \
    "$pkg/usr/share/pixmaps" "$pkg/usr/share/doc/moss" "$pkg/DEBIAN"
cp -a "$app" "$pkg/usr/lib/moss"
ln -s ../lib/moss/Moss "$pkg/usr/bin/moss"
ln -s ../../lib/moss/moss.png "$pkg/usr/share/pixmaps/moss.png"
install -m 644 "$desktop" "$pkg/usr/share/applications/"
install -m 644 LICENSE "$pkg/usr/share/doc/moss/copyright"
cat >"$pkg/DEBIAN/control" <<EOF
Package: moss
Version: $version
Architecture: amd64
Maintainer: Moss contributors <aryan-astra@users.noreply.github.com>
Section: games
Priority: optional
Homepage: https://getmoss.pages.dev/
Installed-Size: $(du -sk "$pkg/usr" | cut -f1)
Depends: libc6 (>= 2.35), libgcc-s1, libstdc++6, libgssapi-krb5-2, ca-certificates, tzdata, zlib1g, libicu72 | libicu74 | libicu76 | libicu78, libssl3 | libssl3t64, libgtk-3-0 | libgtk-3-0t64, libcairo2, librsvg2-common, adwaita-icon-theme, shared-mime-info, libjavascriptcoregtk-4.1-0 (>= 2.38), libsdl2-2.0-0, libx11-6, libxext6
Description: A small animated desktop companion and a native pet studio
 Choose a companion, change its appearance and play in the meadow.
 On a composited X11 desktop the pet also follows the pointer.
EOF

cd "$stage"
tar --sort=name --owner=0 --group=0 --numeric-owner -czf "$name.tar.gz" "$name"
dpkg-deb --root-owner-group -Zxz -z5 --build "$pkg" "$name.deb"
[[ $(dpkg-deb --field "$name.deb" Version) == "$version" ]]
[[ $(dpkg-deb --field "$name.deb" Architecture) == amd64 ]]
mkdir portable installed
tar -xzf "$name.tar.gz" -C portable
dpkg-deb --extract "$name.deb" installed
diff -r "$app" "portable/$name"
diff -r "$app" installed/usr/lib/moss
cmp installed/usr/share/pixmaps/moss.png "$app/moss.png"
[[ $(installed/usr/bin/moss --version) == "Moss $version" ]]
[[ $("portable/$name/Moss" --version) == "Moss $version" ]]
sha256sum "$name.tar.gz" "$name.deb" >"$name.sha256"
sha256sum --check --strict "$name.sha256"
for file in "$name.tar.gz" "$name.deb" "$name.sha256"; do
    mv -T "$file" "$root/artifacts/$file"
done
