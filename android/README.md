# Moss for Android

[Get the signed APK](https://github.com/aryan-astra/Moss/releases/latest/download/Moss-Android.apk) · [★ Star Moss](https://github.com/aryan-astra/Moss) · [Donate](https://buymeacoffee.com/ryanlovescaffeine) · [Play online](https://getmoss.pages.dev/)

Choose from 40 companions in Original or Anime. In the meadow, tap a destination, throw the yarn or play a trick. Open Settings to choose colors, resize features and change the size of the floating pet. Looks are saved on this device.

## Keep a pet over other apps

1. Install the APK on Android 8 or newer with an up-to-date Android System WebView. If prompted, allow your browser or file manager to install this APK.
2. Tap **Start floating pet**. In Android Settings, select Moss and allow **Display over other apps**. Return to Moss. The meadow is available without this permission.
3. Allow notifications for the Stop button and update notices. Leave Moss or swipe its card out of Recents. A small foreground-service window keeps your pet visible. Tap the pet to pat it, drag to move it or hold it to reopen Moss.
4. Use **Let your pet roam** to choose between walking and staying put. The pet adapts to safe display bounds, cutouts and navigation bars. **React to turns** adds a glance and a tilt when you rotate a supported phone, including when auto-rotate is locked. **Reduce motion** in Moss or **Remove animations** in Android pauses roaming and turn gestures. You can still drag the pet.

The floating window hides while you're in Moss or on the lock screen. Android can also hide it over sensitive apps. Stop from the notification or from Moss. Force stop, Android’s Active apps Stop button and restarting the device end the session. Some manufacturers restrict background apps. Open Moss to start a new session.

## Update in the app

Moss checks GitHub for stable releases when opened and schedules a daily check when a network is available and battery is sufficient. Open the update notification or **Settings → App updates**. Tap **Download update**. Android may ask you to allow installs from Moss and confirm the installation. Only approve it if you started the update. After reboot, opening Moss schedules checks again.

The updater uses the fixed `moss-android.json` and `Moss-Android.apk` assets in [the latest GitHub release](https://github.com/aryan-astra/Moss/releases/latest). It checks the download size, SHA-256, package ID, version, device compatibility and signing identity. It accepts only a higher version code signed like the installed copy. A debug build cannot install a production update.

The pet and voices run offline. The two WebViews load bundled assets only. Touch handling is confined to the pet window. The app uses no Accessibility service, screen capture or microphone. Turn detection uses a local orientation listener while the floating pet is active. The updater uses the network separately. GitHub and donation buttons open your browser.

## CLI build

Use a JDK 17, Node.js with npm, and Android SDK command-line tools. Set `JAVA_HOME` and `ANDROID_HOME` in the current environment. From this folder in PowerShell, run the following.

```powershell
& "$env:ANDROID_HOME/cmdline-tools/latest/bin/sdkmanager.bat" "platform-tools" "platforms;android-36" "build-tools;36.1.0"
npm ci --ignore-scripts
./gradlew.bat :app:testDebugUnitTest :app:lintDebug :app:assembleDebug :app:assembleDebugAndroidTest
./gradlew.bat :app:connectedDebugAndroidTest
```

The last command needs a test device or emulator. Use a separate test device with the debug build. The instrumentation checks load local files, validate the APK parser, open the update sheet and exercise all 40 IDs and appearance changes through the real WebView. On Linux or macOS use `./gradlew` and the corresponding `sdkmanager` executable.

The Gradle wrapper pins Gradle and verifies its distribution. The asset task copies only the runtime files and license from the locked [getmoss package](https://www.npmjs.com/package/getmoss). For development, pass `-PmossPetDir=/absolute/path/to/moss-npm-package` to Gradle to test a local change. Use the locked dependency for distribution.

## Release

Advance `versionCode` and `versionName` in `app/build.gradle`. Run the tests, then build and sign on the release machine.

```powershell
./gradlew.bat :app:assembleRelease
./scripts/package.ps1
```

The Windows signing helper uses a protected local key under `%LOCALAPPDATA%\MossRelease\Android`. The encrypted password is tied to the Windows account. Keep a separate secure, recoverable backup of the signing identity before migrating machines. Never put the store, password or encrypted password file in Git. The repository contains only the [public certificate fingerprint](release-certificate.sha256). Initial key creation requires an explicit switch and is disabled once the release certificate is pinned.

Verify the signed APK on the test device. Copy only `Moss-Android.apk` into an empty public staging folder and publish that folder to an immutable preview of the getmoss Pages project. Update `release.json` using the generated `../artifacts/moss-android.json` plus the preview's exact APK URL in `source`. Check the download and certificate with `./scripts/fetch-release.ps1 -VerifySigning`. The signed Git tag pins this content. The release workflow checks the file against that pin, omits the staging URL from the public descriptor and publishes both files alongside Windows, macOS and Linux. Retain the APK and descriptor in each subsequent stable release, including desktop-only updates.

## Layout

- `app/src/main/java/dev/aryanastra/moss/` holds Studio, settings, overlay movement and turn detection. The `updates/` subfolder handles GitHub, notifications and the Android installer.
- `app/src/main/assets/studio/` and `float/` contain the two local render surfaces. Gradle stages shared artwork separately.
- `app/src/test/` and `app/src/androidTest/` contain JVM tests and device tests.
- `scripts/` holds signing and release checks. The Windows and Linux projects live in the top-level `src/` folder. The Mac app lives in `macos/`.
