# Moss for macOS

[★ Star Moss](https://github.com/aryan-astra/Moss) · [Donate](https://buymeacoffee.com/ryanlovescaffeine) · [Play online](https://getmoss.pages.dev/)

A native menu bar app for macOS 14 or newer, on Apple silicon and Intel. Choose from 40 companions in Original or Anime. Your pet follows the pointer over your other apps, naps when you stop and plays with a ball of yarn. There is no macOS download yet, so [build it from source](#build).

## Play on your Mac

The studio opens the first time you start Moss. After that, look for the paw in the menu bar. There is no Dock icon. Opening Moss again also brings back the studio.

- **Move the pointer** and your pet follows, including onto other displays. Leave it still and your pet settles down for a nap.
- **Click your pet** for a pat, or rub back and forth. Shake faster for dizzy stars.
- **Click nearby** for a swat. Left and right use one paw, and the middle button uses both. Scroll for a roll.
- **Turn on the ball of yarn** in the studio or menu, then drag and throw it. A plain click tosses it.
- **Control + Option + Shift + M** pauses and resumes, unless another app already uses that shortcut.

Clicks and scrolling still reach the app underneath, so a pat on a button also presses the button. Only the ball of yarn takes the mouse for itself.

In the studio, pick a companion and try ten actions in the meadow and on the desktop. **Look** changes the coat, eye and ear colors and resizes eyes and ears from 75% to 125%. **Settings** holds size, speed, yarn, sounds, **Reduce motion**, **Show over full-screen apps** and **Open at login**. Moss also follows Reduce Motion in System Settings. Your pet hides over full-screen apps until you allow it there.

## First launch

A build made on your own Mac opens normally. A copy downloaded from elsewhere, such as a CI artifact, is not notarised, so macOS blocks it the first time. Only continue if you trust where it came from.

1. Move **Moss** to Applications and open it. Dismiss the warning.
2. Open **System Settings → Privacy & Security** and scroll down to the message about Moss.
3. Choose **Open Anyway** and confirm.

macOS remembers your choice for that copy. A newer build can ask again.

## On your Mac

Moss needs no Accessibility, Input Monitoring or Screen Recording permission. It reads the pointer position and mouse button and scroll events. It does not watch the keyboard, look at other windows or record the screen or sound. The one shortcut is registered with macOS.

The app makes no network requests. The GitHub, web and donation links open in your browser. Your choices are saved on this Mac in the `dev.aryanastra.moss` preferences.

Moss stops drawing while the pet is hidden or paused, or the screen is locked or asleep.

To uninstall, turn off **Open at login**, quit from the menu bar and delete the app. To remove your choices too, run `defaults delete dev.aryanastra.moss`.

## Build

Use Xcode 27 or newer and Node.js with npm. npm only fetches the pinned pet sounds. The app itself contains no Node.js or browser. Run the following from any folder in the checkout.

```sh
macos/scripts/build.sh --test
macos/scripts/build.sh
```

The first command runs the Swift tests. The second builds for Apple silicon and Intel, checks the finished app and writes three items to `artifacts/`: `Moss.app`, `Moss-<version>-macos-universal.zip` and a SHA-256 file. The version comes from [Directory.Build.props](../Directory.Build.props). Use `--debug` for a quicker build that only runs on your kind of Mac.

The app gets an ad-hoc signature by default. To use a certificate and the hardened runtime, set `MOSS_SIGN_IDENTITY`. The script does not notarise.

```sh
MOSS_SIGN_IDENTITY="Developer ID Application: Your Name (TEAMID)" macos/scripts/build.sh
```

## Differences from Windows

The Mac edition draws the same Live 2D pets. It does not have the Sculpted 3D style, homes, football, the bubble, the butterfly, window climbing or headphones. It has no updater.

## Layout

- `Sources/MossCore/` decides what the pet does. It holds motion, gestures, yarn physics, settings and screen geometry, without any drawing.
- `Sources/MossArt/` runs the shared drawing functions in JavaScriptCore, paints them with Core Graphics and plays sounds.
- `Sources/MossStudio/` is the SwiftUI studio.
- `Sources/Moss/` holds the menu bar item, the transparent windows, mouse input and launch at login.
- `Art/frame.js` adapts Mac poses to the shared drawings. The build takes the drawings from [`src/Moss.Windows/Art/Live`](../src/Moss.Windows/Art/Live) and the sounds from the locked [getmoss package](https://www.npmjs.com/package/getmoss).
- `Tests/` contains the Swift tests. `scripts/build.sh` tests, builds and packages the app.
