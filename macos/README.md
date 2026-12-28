# Moss for macOS

[★ Star Moss](https://github.com/aryan-astra/Moss) · [Donate](https://buymeacoffee.com/ryanlovescaffeine) · [Play online](https://getmoss.pages.dev/)

A native menu bar app for macOS 14 or newer, on Apple silicon and Intel. This checkout includes 47 companions in Original or Anime. Your pet follows the pointer over your other apps, naps when you stop and plays with a ball of yarn.

Get the **macos-universal.zip** from the [latest release](https://github.com/aryan-astra/Moss/releases/latest) or [build from source](#build). The [2.7.1 preview ZIP](https://github.com/aryan-astra/Moss/releases/download/v2.7.1/Moss-2.7.1-macos-universal.zip) and [its checksum](https://github.com/aryan-astra/Moss/releases/download/v2.7.1/Moss-2.7.1-macos-universal.sha256) come from [118bc5e](https://github.com/aryan-astra/Moss/tree/118bc5e20d208625642f1c459bb9f783c2560a58), which added the Mac app after the v2.7.1 tag. The app has an ad-hoc signature and no Apple notarization. See [First launch](#first-launch) before opening it.

## Play on your Mac

The studio opens the first time you start Moss, with Moss the woodland bean selected. Upgrading keeps your previous companion. Search by name, group or kind, such as “paper crane” for Quire or “moth” for Vesper. After that, look for the paw in the menu bar. There is no Dock icon. Opening Moss again also brings back the studio.

- **Move the pointer** and your pet follows, including onto other displays. Leave it still and your pet settles down for a nap.
- **Click your pet** for a pat, or rub back and forth. Shake faster for dizzy stars.
- **Click nearby** for a swat. Left and right start with one paw. Hold or drag to bring the other paw in, or use the middle button for both. Scroll for a roll.
- **Turn on the ball of yarn** in the studio or menu, then drag and throw it. A plain click tosses it.
- **Control + Option + Shift + M** pauses and resumes, unless another app already uses that shortcut.

Clicks and scrolling still reach the app underneath, so a pat on a button also presses the button. Only the ball of yarn takes the mouse for itself.

In the studio, pick a companion and try ten actions in the meadow and on the desktop. **Look** changes the coat, eye and ear colors and resizes eyes and ears from 75% to 125%. Under **Wardrobe**, choose a sweater, striped tee or scarf, add mittens and pick one of five thread colors. **Reset Look** clears the whole look, including clothes.

**Settings** holds size, speed, yarn, sounds, **Reduce motion**, **Show over full-screen apps** and **Open at login**. Moss also follows Reduce Motion in System Settings. A wave becomes a still greeting with one paw or wing raised. Your pet hides over full-screen apps until you allow it there.

## First launch

Download the ZIP and its matching `.sha256` file into one folder. Run `shasum -a 256 -c Moss-<version>-macos-universal.sha256` there, replacing `<version>` with the release number. After the ZIP passes, unzip it and move **Moss.app** to Applications. To update, quit the running copy before replacing it.

The default build has an ad-hoc signature. It has no Apple Developer ID or notarization, so Gatekeeper may block a downloaded copy. You can inspect the source and [build locally](#build). A matching checksum confirms the download matches the published archive. It does not establish the identity of the developer.

## On your Mac

Moss needs no Accessibility, Input Monitoring or Screen Recording permission. It reads the pointer position and mouse button and scroll events. It does not watch the keyboard, look at other windows or record the screen or sound. The one shortcut is registered with macOS.

The app makes no network requests. The GitHub, web and donation links open in your browser. Your choices are saved on this Mac in the `dev.aryanastra.moss` preferences.

The desktop overlay suspends its animation when hidden or paused, and responds to screen lock, sleep and user switching. The Studio preview can keep playing while the desktop pet is paused.

To uninstall, turn off **Open at login**, quit from the menu bar and delete the app. To remove your choices too, run `defaults delete dev.aryanastra.moss`.

## Build

You can check the drawing adapter on any platform with Node.js by running `node --test macos/Tests/Bridge.test.mjs` from the checkout root. This checks drawing commands for every pet in both styles. The native app and Swift tests require a Mac.

Use Xcode 27 or newer and Node.js with npm. npm only fetches the pinned pet sounds. The app itself contains no Node.js or browser. Run the following from the root of the checkout.

```sh
macos/scripts/build.sh --test
macos/scripts/build.sh
```

The first command runs the Swift tests. The second builds for Apple silicon and Intel, verifies both signatures and runs the extracted app with `--smoke-test`. That check renders every companion in both styles and checks the sound files without opening windows or playing audio. The outputs in `artifacts/` are `Moss.app`, `Moss-<version>-macos-universal.zip` and a SHA-256 file. The version comes from [Directory.Build.props](../Directory.Build.props). Use `--debug` for a quicker build that only runs on your kind of Mac.

The app gets an ad-hoc signature by default. To use a certificate and the hardened runtime, set `MOSS_SIGN_IDENTITY`. Notarization is a separate step.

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
