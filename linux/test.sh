#!/usr/bin/env bash
# Exercise the packages in disposable graphical sessions. Never send test
# input to the developer's own desktop or load a real Moss profile.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's:.*<Version>[[:space:]]*\([^<[:space:]]*\)[[:space:]]*</Version>.*:\1:p' Directory.Build.props)
[[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]
name="Moss-$version-linux-x64"
testdir=$(mktemp -d)
trap 'rm -rf "$testdir"' EXIT
SDL_AUDIODRIVER=dummy dotnet run --project tests/Moss.Linux.Tests -c Release -- --audio
tar -xzf "artifacts/$name.tar.gz" -C "$testdir"
dpkg-deb --extract "artifacts/$name.deb" "$testdir/deb"
export HOME="$testdir" XDG_CONFIG_HOME="$testdir/config" XDG_CACHE_HOME="$testdir/cache"
export XDG_RUNTIME_DIR="$testdir/runtime" SDL_AUDIODRIVER=dummy NO_AT_BRIDGE=1
mkdir -m 700 "$XDG_RUNTIME_DIR"
mkdir -p artifacts/linux-previews
unset WAYLAND_DISPLAY DBUS_SESSION_BUS_ADDRESS GDK_SCALE GDK_DPI_SCALE
export XDG_SESSION_TYPE=x11 GDK_BACKEND=x11
xvfb-run -a -s '-screen 0 1440x900x24 +extension Composite -nolisten tcp' \
    dbus-run-session -- bash -euo pipefail -s -- "$testdir/$name/Moss" "$testdir/deb/usr/bin/moss" <<'CHECKS'
export G_DEBUG=fatal-criticals
portable=$1
deb=$2
shots="$PWD/artifacts/linux-previews"
check() {
    local app=$1 expected=$2
    timeout 45 "$app" --smoke-test | tee "$HOME/smoke.log"
    grep -Fq "Studio smoke test passed (desktop overlay: $expected)" "$HOME/smoke.log"
    [[ ! -e "$XDG_CONFIG_HOME/moss/settings.json" ]]
}
check "$portable" False

xcompmgr -n &
compositor=$!
trap 'kill "$compositor" 2>/dev/null || true' EXIT
sleep .5
kill -0 "$compositor"
check "$deb" True
# A forced X11 client under Wayland must stay in the Studio.
XDG_SESSION_TYPE=wayland check "$portable" False

# Nest Weston in the test X server to give GTK an input seat. The client
# itself connects only to Wayland, with its X11 display cleared.
weston --backend=x11-backend.so --renderer=pixman --socket=moss-wayland --idle-time=0 --no-config \
    --log="$HOME/weston.log" &
weston=$!
for i in {1..100}; do [[ -S "$XDG_RUNTIME_DIR/moss-wayland" ]] && break; sleep .1; done
[[ -S "$XDG_RUNTIME_DIR/moss-wayland" ]] || { cat "$HOME/weston.log"; exit 1; }
DISPLAY= GDK_BACKEND=wayland WAYLAND_DISPLAY=moss-wayland XDG_SESSION_TYPE=wayland check "$deb" False
kill "$weston"
wait "$weston" || true

# Create a real X11 click receiver in the test server, behind the transparent pet.
stdbuf -oL xev -name Receiver -geometry 430x800+1000+0 -event button >"$HOME/events" &
receiver=$!
xdotool mousemove 1220 400
"$portable" &
moss=$!
trap 'kill "$moss" "$compositor" "$receiver" 2>/dev/null || true' EXIT
window() {
    local id
    for i in {1..150}; do
        id=$(xdotool search --onlyvisible --name "$1" | head -n1 || true)
        if [[ -n $id ]]; then echo "$id"; return; fi
        kill -0 "$moss" || break
        sleep .1
    done
    xwininfo -root -tree >&2
    return 1
}
studio=$(window 'Moss.*Companion Studio')
xdotool windowmove "$studio" 0 0 windowfocus "$studio"
overlay=$(window 'Moss.*Desktop pet')
sleep .5
for page in 1 2 3 4 5; do
    xdotool key "ctrl+$page"
    sleep .5
    import -window "$studio" "$shots/page-$page.png"
done
xdotool windowsize "$studio" 650 750
sleep .4
import -window "$studio" "$shots/narrow.png"
xdotool windowsize "$studio" 940 670
sleep .4

# Switch to the small, interactive meadow and back to the original size.
xdotool windowfocus "$studio" key ctrl+m
sleep .5
import -window "$studio" "$shots/mini.png"
[[ $(identify -format '%w' "$shots/mini.png") -lt 500 ]]
xdotool key space Right Home ctrl+1
sleep .5
[[ $(xdotool getwindowgeometry --shell "$studio" | sed -n 's/^WIDTH=//p') == 940 ]]
echo 'Mini view and Studio size restoration passed.'

location() { xdotool getwindowgeometry --shell "$overlay" | sed -n "s/^$1=//p"; }
before=$(location Y)
xdotool mousemove 1260 640
sleep 1
x=$(location X)
y=$(location Y)
[[ $y != "$before" ]]
cx=$((x + $(location WIDTH) / 2))
cy=$((y + $(location HEIGHT) / 2))
(( cx > 1000 && cx < 1430 && cy > 0 && cy < 800 ))
xdotool mousemove "$cx" "$cy" mousedown 1 sleep .10 mouseup 1
sleep .2
grep -q 'ButtonPress event' "$HOME/events"
grep -q 'ButtonRelease event' "$HOME/events"
echo 'Desktop pet moved and clicks reached the underlying window.'

# Closing to the desktop keeps the pet running. Relaunch reopens Studio.
xdotool windowfocus "$studio" key ctrl+w
sleep .3
if xdotool search --onlyvisible --name 'Moss.*Companion Studio' >/dev/null; then
    echo 'Studio stayed visible after closing to the desktop' >&2
    exit 1
fi
kill -0 "$moss"
timeout 8 "$portable"
studio=$(window 'Moss.*Companion Studio')
timeout 8 "$portable"
[[ $(xdotool search --onlyvisible --name 'Moss.*Companion Studio' | wc -l) == 1 ]]
xdotool windowfocus "$studio" key ctrl+q
for i in {1..60}; do kill -0 "$moss" 2>/dev/null || break; sleep .1; done
! kill -0 "$moss" 2>/dev/null || { echo 'Moss did not quit'; exit 1; }
wait "$moss"
echo 'Single-instance activation and keyboard quit passed.'
CHECKS
