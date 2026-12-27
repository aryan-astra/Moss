![Moss, a little sprout peeking over a laptop](assets/branding/moss-banner.png)

# Moss

[★ Star Moss](https://github.com/aryan-astra/Moss) · [Donate](https://buymeacoffee.com/ryanlovescaffeine) · [Play online](https://getmoss.pages.dev/) · [npm](https://www.npmjs.com/package/getmoss)

Midnight is a little black cat who follows your pointer. Lead her around a meadow, toss her a ball of yarn or watch her settle down for a nap. Choose from **40 companions**, including cats, dogs, birds and a tiny hermit crab. Each comes in **Original** and **Anime** styles.

| Where to play | Get Moss |
| --- | --- |
| Windows 10 (1809+) and Windows 11 x64 | [Install with automatic updates](https://github.com/aryan-astra/Moss/releases/download/v2.7.1/Moss-2.7.1-windows-x64-Setup.exe) · [Standalone EXE](https://github.com/aryan-astra/Moss/releases/download/v2.7.1/Moss-2.7.1-windows-x64.exe) · [Portable ZIP](https://github.com/aryan-astra/Moss/releases/download/v2.7.1/Moss-2.7.1-windows-x64.zip) |
| Android 8 or newer | [Download the signed APK](https://github.com/aryan-astra/Moss/releases/latest/download/Moss-Android.apk) · [Android guide](android/README.md) |
| macOS 14 or newer | [Build it from source](macos/README.md#build) · [macOS guide](macos/README.md) |
| Web | [Play with Midnight](https://getmoss.pages.dev/?pet=midnight) · [Movement Studio](https://getmoss.pages.dev/#motion) · [Embed guide](https://github.com/aryan-astra/moss-npm-package#readme) |

![Moss bounces, Inky crawls, Clover hops and Soot, Skipper and Ayush follow](assets/playtime.gif)

## Meet the companions

![Forty companions drawn by the Windows renderer](assets/residents-live.png)

**Live 2D** is the default. Each frame uses the same drawings as the [web playground](https://getmoss.pages.dev/). Watch Clover tuck her paws mid-hop or follow the wave down Inky’s arms. Windows draws the paths locally and adds a shadow, an optional outline and interactive headphones.

On Windows, the 16 original residents also have an optional **Settings → Sculpted 3D** style. [See the sculpted companions](assets/residents.png) and [their Anime style](assets/anime.png). Other pets always use Live 2D. Switching back to a sculpted resident restores your choice.

## Float over other apps on Android

Choose **Start floating pet** and grant **Display over other apps**. The pet can walk over other apps even after you swipe Moss away from Recents. Tap to pat, drag to move and hold to reopen Moss. Turn your phone to see your pet look up. Use the notification or Studio to stop. Force stop, Android’s active-apps Stop control and a reboot end the session. Some sensitive screens temporarily hide overlays.

## Put a pet on your website

Run `npm install getmoss`, add `import 'getmoss';` to your browser entry point and place a `<moss-pet>` on the page. For plain HTML, paste both lines below. The [playground](https://getmoss.pages.dev/) copies the code for a custom look, including coat, eyes and ears.

```html
<script type="module" src="https://getmoss.pages.dev/v0.5.0/moss-pet.js"></script>
<moss-pet pet="midnight" eye-color="#ffcd58" ear-size="1.08" yarn></moss-pet>
```

## Start on Windows

Run **Moss-2.7.1-windows-x64-Setup.exe** for automatic updates. The tray’s **Updates** menu controls daily checks for stable GitHub releases. Verified downloads install when you exit normally or choose to restart. To run without installing, use the standalone EXE or extract the portable ZIP and run **Moss.exe**. All downloads include the .NET runtime. Portable builds link to GitHub for manual updates. Windows may show a SmartScreen warning because the binaries have no Authenticode signature.

- **Left-click the sprout** in the notification area to open the studio. Launching Moss again opens the same studio.
- **Right-click the sprout** to switch pets, play on the desktop, pause or exit. Look under the hidden icons arrow if needed.
- **Ctrl + Alt + Shift + M** pauses and resumes Moss when the shortcut is available.

The studio opens on **Companions**. Pick a pet and coat, drag the meadow to turn the preview, or select one of 31 actions. Use **Play on desktop** to try that action beside the pointer. Switch tabs with **Ctrl + Tab** or **Ctrl + 1** through **Ctrl + 4**.

Open **Looks** to pick custom colors or change eye and ear sizes from 75% to 125%. The look follows you across Live 2D pets. Use **Reset look** to restore each pet’s colors and proportions. A bird’s crest or an axolotl’s gills can take the place of ears.

**Try a swat.** Click the grass beside your companion in the studio. Your pet reaches for that spot with the left or right paw. Middle-click to see both paws, or use Space while the meadow has focus. On the desktop, quick double clicks produce two swats. Drag the pointer with a button down to engage both paws. Try the same gestures with [Snorlax in the browser](https://getmoss.pages.dev/?pet=snorlax).

**Try patting the duck.** Move toward Waffle, Skipper or Ducky, then click or rub the head to see a blush and hearts. Wiggle quickly back and forth over the cheeks for dizzy stars. This works with all 40 pets, in the meadow and on the desktop. The **Pat** and **Dizzy** buttons give you a preview without the gesture.

![Inky climbs with alternating arms, Waffle leans into a pat and Moss sees stars](assets/reactions.gif)

## Try the Anime style

Choose **Companions → Anime** in the studio or toggle **Anime style** in the tray menu. All 40 pets switch together, keeping your coat choice, home and activities. Look for sparkling eyes and details like Maple’s leaf or Boba’s bamboo. Choose **Original** to switch back.

![Snorlax waves, Inky sees stars, Soot dances, Skipper gets a pat and Moss listens to music](assets/spring.gif)

[See all 40 anime portraits](assets/residents-live-anime.png). To preview them on a fresh launch, run `Moss.exe --studio --anime`. This starts in Anime without saving a change until you adjust a setting.

## Play on the desktop

Open **Play** and pick an activity. The studio minimizes so you can watch. Choose **Follow pointer** to bring your companion back at any time.

| Activity | What to try |
| --- | --- |
| Yarn | Hold the ball and swing it to see the thread trail behind. Toss it onto a window ledge, then move the window to let it fall. |
| Football | Tap to kick or drag and release to throw. The goal switches sides after a score. A match lasts three goals. |
| Bubble | Brush it with the pointer or click to pop it. |
| Butterfly | Approach to slow its flight. Hold to catch it, carry it across the screen and release to let it fly away. |
| Explore desktop | Tour the four corners or send the pet to one corner to settle down. |
| Visit a window | Climb, hop or fly to a clear ledge. If none is available, the pet heads to the top of the display. |
| Home | Build a home, go back for a nap, or pack it up. Your companion gathers and arranges its own materials. |

Look for the hand cursor over a toy or your companion's head. Use your primary mouse button, including if you’ve swapped buttons in Windows. A drag that starts in another window passes through Moss. Click away to leave an outing, or move away once your pet has settled.

## A home for every pet

Snorlax kneads a velvet cushion. Soot curls up in a moonlit basket. Ayush, the yellow canary, nests among blossoms. Pipkin shelters in a hollow branch, and Inky settles among corals. Ducky shares Skipper’s floating dock. Midnight shares Soot’s basket.

![Lark, Soot, Skipper and Clover step inside, curl up to sleep and come back out](assets/homecoming.gif)

![The sixteen habitats, from a forest burrow to a coral reef](assets/homes.png)

You can pat a sleeping pet on the exposed part of its head. The front of a bed or doorway lets clicks through to the desktop.

Homes last for the current session. Switching pets, size or displays clears the home. Packing it up stops automatic building until you choose **Build a home** or **Go home** again.

## Listen along

![Six companions wearing headphones and nodding along](assets/listening.gif)

Start a song or video in a Windows player or browser. Hover over the headphones for the title and controls, or click the headphones to keep the panel open while you move to it. You can also use **Now playing** in the tray menu. Preview the headphones in the studio without starting playback.

- Previous, play or pause, and next depend on the commands the active player provides to Windows. Moss rechecks the session before each command.
- For audio without a media session, the pet can respond to sound on the default output. The panel shows the available source. It cannot provide missing titles or transport controls.
- Aim at an earcup or the band for controls. Pat the visible cheek, especially when your pet turns sideways. **Settings → Headphones** turns media monitoring off. Full-screen hiding still applies.
- Moss lowers its own effects during playback and restores them when you pause, even while the headphones are still visible. Your Windows volume stays unchanged.
- Pet sounds follow the default Windows output. Moss reuses it between footsteps, pauses the audio engine after 1.2 seconds of quiet and releases the device after 12 seconds. If the output stalls or disconnects, Moss retries once. Your next interaction can start playback again.

## Everyday gestures

[Watch Snorlax chase and roll in Sculpted 3D](assets/snorlax.gif)

| What you do | What your companion does |
| --- | --- |
| Move, sweep or change direction | Follows at a walk, run, hop or bound |
| Left, right or middle click away from a toy or pet | Reaches with the corresponding paw or both paws |
| Hold and drag | Grips the pointer while moving |
| Scroll | Rolls in the wheel direction |
| Wiggle slowly or quickly away from the head | Purrs or takes a tumble |
| Change output volume or mute | Speaks in a voice bubble |
| Wait on a busy pointer | Watches the loading dots |
| Leave the pointer alone | Sits, grooms, stretches, yawns and drifts off |

## Settings

Windows starts with **Midnight**, a **56 px** size, an **18 px** pointer gap and **80% tempo**. Tempo changes how long gestures last. Response controls how quickly the pet follows you. Saved pets, sizes and coats carry over. Ayush keeps his yellow plumage with preset coats and accepts custom colors in Looks. Pets keep their full color while idle and while you type.

- **Sound** and **Headphones** start on. Pet volume starts at 45%. Existing preferences, including mute, carry over. Use **Volume** for voices, footfalls, petting, toys and home sounds.
- **Idle adventures** chooses a favorite toy, a surprise ball, a ledge or a home after 32–58 seconds of quiet. Approach a ball to join in. A pet on an outing returns to the pointer when you resume work.
- A bird uses its wings on long climbs. Cats plant their claws, Inky alternates tentacle holds and Moss springs up in small hops. On an empty screen the desktop itself provides support.
- **Reduce motion** disables automatic outings, holds the preview still and replaces big leaps with gentle walks. Outline, particles and full-screen hiding have independent switches.

## On your computer

Moss draws the pet and its home in nonactivating Windows layers and adapts to each display's scale. It uses mouse events, last-input timestamps, cursor state and the output volume level. To find perches and rolling surfaces, Moss checks window positions and exposed edges. It leaves a perch that moves or becomes covered. With headphones enabled it reads playback metadata, process names and numeric audio levels locally. Moss does not collect typed text, capture the screen or record audio. You can play offline without an account. Update checks and downloads contact GitHub.

Preferences live in `%LOCALAPPDATA%\Moss\companion.json` with a backup alongside it. The previous desktop world, notebook and reminders remain in the legacy version. Moss 2 leaves those files alone. To uninstall, exit from the tray and choose Moss in Windows **Installed apps**. For a portable copy, delete the standalone executable or extracted folder. Keep the rest of the data folder if you have older notes.

## Build and test

Use PowerShell on Windows x64 with the .NET 8 SDK specified in [global.json](global.json).

```powershell
./scripts/build.ps1
```

The script runs the tests and writes the EXE, ZIP, Velopack installer, update package, stable feed and SHA-256 checksums to `artifacts/`. Pass `-OutputDirectory` to choose another location. Both portable packages run `--smoke-test` to check the pets, habitat layers, toys and audio in memory without opening the studio or playing a sound. The installer build verifies the feed and checks the packaged binaries against the tested publish directory.

To run just the tests or open the studio from source, use the following commands.

```powershell
dotnet run --project tests/Moss.Tests -c Release
dotnet run --project src/Moss.Windows -c Release -- --studio
```

To check Windows resource use, run these optional tests on an interactive desktop. The first draws the headphones and player offscreen and measures memory and Windows handles. The second requires a working output device and sends silent audio through it.

```powershell
dotnet run --project tests/Moss.Tests -c Release -- --media-stress
dotnet run --project tests/Moss.Tests -c Release -- --audio-device
```

Use `--live-gallery assets` with the test project to regenerate both 40-pet portrait sheets. The optional `--gallery assets` command needs FFmpeg on PATH and exports the habitat gallery and animation loops.

### Shared drawings

The [web component](https://github.com/aryan-astra/moss-npm-package/tree/c761876d47b35a7d28c2adc9a5ca0d30201810af/art), Android and Windows use the same drawing functions. The desktop app embeds a snapshot of the artwork so ordinary builds and runtime work without Node.js or a browser. If the Windows script engine is unavailable, Moss falls back to the sculpted model for the corresponding resident.

To reproduce the snapshot from the pinned package, run the following from the root. To work on a sibling checkout of `moss-npm-package`, omit the directory argument to `sync`.

```powershell
npm ci --prefix scripts/art --ignore-scripts
npm ci --prefix android --ignore-scripts
npm --prefix scripts/art run sync -- ../../android/node_modules/getmoss/art
dotnet run --project tests/Moss.Tests -c Release
```

### Inside Moss

- [Android](android) contains the offline playground, overlay service, rotation handling, update installer and Android build scripts.
- [macOS](macos) contains the native Swift app, its tests and its build script. It uses the same drawing functions as Windows.
- [Moss.Core](src/Moss.Core) translates pointer samples and elapsed time into motion, expressions, a 3D skeleton and trips across the desktop.
- [Art](src/Moss.Windows/Art) converts each pose into vector paths and paints them into a transparent Windows bitmap. The sculpted renderer uses a 3D skeleton and depth buffer.
- [Desktop](src/Moss.Windows/Desktop) reads Windows input, finds clear edges and presents premultiplied pixels. [DirectPlay](src/Moss.Windows/DirectPlay.cs) routes presses on toys and faces.
- [Media](src/Moss.Windows/Media) reads Windows playback sessions, samples app-level peak meters and presents the compact player.
- [Studio](src/Moss.Windows/Studio) uses the same renderer as the desktop for its portraits and rotating preview.
- [Audio](src/Moss.Windows/Audio) mixes short mono voice clips and synthesized effects at 24 kHz.
- [Tests](tests/Moss.Tests) exercise input, gestures, toys, trips, houses, display scaling, overlay windows, audio, settings recovery and rendered pixels.

[MIT license](LICENSE) · [Runtime notices](licenses)
