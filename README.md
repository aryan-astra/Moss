![Moss, a little sprout peeking over a laptop](assets/branding/moss-banner.png)

# Moss

Snorlax, a little orange cat, follows your pointer across the Windows desktop. Toss a ball of yarn for Soot, watch Inky walk on eight arms or see how high Moss can bounce. Choose from **16 companions** on Windows 10 and 11 x64.

![Moss bounces, Inky crawls, Clover hops and Soot, Skipper and Sunny follow](assets/playtime.gif)

## Start with Snorlax

Run **Moss-2.1.0-windows-x64.exe** or extract the portable ZIP and run **Moss.exe**. Both include the .NET runtime.

- **Left-click the sprout** in the notification area to open the studio. Launching Moss again opens the same studio.
- **Right-click the sprout** to switch pets, play on the desktop, pause or exit. Look under the hidden icons arrow if needed.
- **Ctrl + Alt + Shift + M** pauses and resumes Moss when the shortcut is available.

The studio opens on **Companions**. Pick a pet and coat, drag to turn the preview, or select one of 29 actions. Use **Play on desktop** to try that action beside the pointer. Switch tabs with **Ctrl + Tab** or **Ctrl + 1**, **2** or **3**.

![Snorlax, Moss, Pip, Lark, Inky, Clover, Puck, Waffle, Maple, Ember, Boba, Soot, Skipper, Sunny, Pipkin and Bramble](assets/residents.png)

## Play on the desktop

Open **Play** and pick an activity. The studio minimizes so you can watch. Choose **Follow pointer** to bring your companion back at any time.

| Activity | What to try |
| --- | --- |
| Yarn | Sweep through the ball, or drag and release to toss it. Watch the pounce. |
| Football | Help kick the ball into the net. The goal switches sides after a score. A match lasts three goals. |
| Bubble and butterfly | Touch a bubble to pop it or nudge the butterfly into another flight. |
| Explore desktop | Tour the four corners or send the pet to one corner to settle down. |
| Jump to a window | Visit the nearest clear window ledge. With no suitable ledge, the pet heads to the top of the display. |
| Cottage | Build a home, return to its doorstep for a nap, or pack it up. Each pet has its own roof and crest. |

![Soot lays a foundation, builds a cottage and sleeps in the doorway](assets/cottage.png)

The completed cottage stays up while your companion follows you on that display. Packing it up stops automatic building until you choose **Build a cottage** or **Go home** again. Changing pets, pet size or displays clears the current cottage. Desktop activities last for the session.

**The overlays pass clicks through to the app underneath.** Try dragging toys over empty desktop space. Click away to leave an outing, or move away once your pet has settled.

## Everyday gestures

<p align="center"><img src="assets/snorlax.gif" width="640" alt="Snorlax chases the pointer, swats, rolls and settles down"></p>

| What you do | What your companion does |
| --- | --- |
| Move, sweep or change direction | Follows at a walk, run, hop or bound |
| Left, right or middle click | Reaches with the corresponding paw or both paws |
| Hold and drag | Grips the pointer while moving |
| Scroll | Rolls in the wheel direction |
| Wiggle slowly or quickly | Purrs or takes a tumble |
| Change output volume or mute | Speaks in a voice bubble |
| Wait on a busy pointer | Watches the loading dots |
| Leave the pointer alone | Sits, grooms, stretches, yawns and drifts off |

## Settings

New companions start at **56 px** and **80% tempo**. Tempo changes how long gestures last. Response controls how quickly the pet follows you. Saved sizes and coats carry over. Pets keep their full color while idle and while you type.

- Turn on **Sound** to hear your pet say hello. Adjust **Volume** independently of the Windows volume. Voices, footfalls, toy impacts and construction sounds play locally. Sound starts off.
- **Idle adventures** lets a pet pick a toy, visit a ledge or build a home after 42 seconds of quiet. Moving the pointer or typing ends an automatic outing.
- **Reduce motion** disables automatic outings, holds the preview still and replaces big leaps with gentle walks. Outline, particles and full-screen hiding have independent switches.

## On your computer

Moss uses nonactivating, click-through Windows layers and adapts to each display's scale. It uses mouse events, last-input timestamps, cursor state and the output volume level. A perch request checks visible window bounds. Moss does not collect typed text, capture the screen or record audio. No account, network connection or administrator access is required.

Preferences live in `%LOCALAPPDATA%\Moss\companion.json` with a backup alongside it. The previous desktop world, notebook and reminders remain in the legacy version. Moss 2 leaves those files alone. To remove Moss 2, exit from the tray and delete the executable or extracted folder. Keep the rest of the data folder if you have older notes.

## Build and test

Use PowerShell on Windows x64 with the .NET 8 SDK specified in [global.json](global.json).

```powershell
./scripts/build.ps1
```

The script runs the tests, publishes both packages, smoke-tests each distribution and writes the EXE, ZIP and SHA-256 checksums to `artifacts/`. To run just the tests or open the studio from source, use the following commands.

```powershell
dotnet run --project tests/Moss.Tests -c Release
dotnet run --project src/Moss.Windows -c Release -- --studio
```

The optional gallery exporter needs FFmpeg on PATH. Run `dotnet run --project tests/Moss.Tests -c Release -- --gallery assets` to regenerate the portraits, playtime loop and cottage sequence.

### Inside Moss

- [Moss.Core](src/Moss.Core) translates pointer samples and elapsed time into motion, expressions, a 3D skeleton and trips across the desktop.
- [Art](src/Moss.Windows/Art) projects the skeleton into a depth buffer with local coat patterns, lighting, contact shadows and a shared silhouette.
- [Desktop](src/Moss.Windows/Desktop) reads Windows input, finds clear edges and presents premultiplied pixels without capturing input.
- [Studio](src/Moss.Windows/Studio) uses the same renderer as the desktop for its portraits and rotating preview.
- [Audio](src/Moss.Windows/Audio) mixes short mono voice clips and synthesized effects at 24 kHz.
- [Tests](tests/Moss.Tests) exercise input, gestures, toys, trips, houses, display scaling, overlay windows, audio, settings recovery and rendered pixels.

[MIT license](LICENSE) · [Runtime notices](licenses)
