![Moss, a little sprout peeking over a laptop](assets/branding/moss-banner.png)

# Moss

Snorlax trots after your pointer, catches a drag with both paws and falls asleep when you stop. Keep the cat or choose another of sixteen companions. Moss runs locally on **Windows 10 and 11, x64**.

<p align="center"><img src="assets/snorlax.gif" width="640" alt="Snorlax chases the pointer, swats, rolls and settles down"></p>

## Start with Snorlax

Run **Moss-2.0.0-windows-x64.exe** or extract the portable ZIP and run **Moss.exe**. Both packages include the .NET runtime. You can also build them from this checkout.

- **Left-click the sprout** in the notification area to open the studio. Launching Moss a second time opens the same studio.
- **Right-click the sprout** to switch pets, toss yarn, dance, say hello, pause or exit. The sprout may be under the hidden icons arrow.
- **Ctrl + Alt + Shift + M** pauses and resumes Moss when the shortcut is available.

The studio lets you rotate the preview by dragging, try 19 actions and play them on the desktop. Set the coat, size, pointer gap and response speed. Changes apply immediately. Sound starts off.

![Snorlax, Moss, Pip, Lark, Inky, Clover, Puck, Waffle, Maple, Ember, Boba, Soot, Skipper, Sunny, Pipkin and Bramble](assets/residents.png)

## Play

| What you do | What your companion does |
| --- | --- |
| Move, sweep or change direction | Walks, runs or bounds after the pointer, with a trailing tail |
| Left, right or middle click | Swats with the corresponding paw or both paws |
| Hold and drag | Grips the pointer while the hind legs keep moving |
| Scroll | Rolls in the wheel direction |
| Wiggle slowly or quickly | Purrs or takes a tumble |
| Change the output volume or mute | Speaks in its own voice bubble |
| Wait on a busy pointer | Watches the loading dots |
| Leave the pointer alone | Looks up, sits, stretches, lies down and sleeps |
| Toss yarn from the tray | Chases the ball until it settles or you move away |

**Your regular pointer stays active.** Both the pet and yarn pass input through to the application underneath. Nudge the yarn with a quick sweep, or drag it over empty desktop space. Choose *Reduce motion* to quiet the activity, or turn off the outline and particles separately.

## On your computer

Moss uses a nonactivating Windows overlay. It follows the pointer across monitors, scales with the display, fades during typing and can hide over full-screen apps. It uses mouse events, the last-input timestamp, cursor state and the output volume level. It does not read typed text, capture the screen or record audio. Pet sounds are synthesized locally. No account, network connection or administrator access is required.

Preferences live in `%LOCALAPPDATA%\Moss\companion.json` with a backup alongside it. The previous desktop world, notebook and reminder tools remain in the legacy version. Moss 2 leaves those files alone. To remove Moss 2, exit from the tray and delete the downloaded executable or its extracted folder. Keep the rest of the local data folder if you have older notes.

## Build and test

On Windows x64 with the .NET 8 SDK specified in [global.json](global.json), run PowerShell from the repository root.

```powershell
./scripts/build.ps1
```

The script runs the tests, publishes both packages, launches each in smoke-test mode and writes the EXE, ZIP and SHA-256 checksums to `artifacts/`. To run just the tests or open the studio directly, use the following commands.

```powershell
dotnet run --project tests/Moss.Tests -c Release
dotnet run --project src/Moss.Windows -c Release -- --studio
```

### Inside Moss

- [Moss.Core](src/Moss.Core) translates pointer samples into movement, expressions and a 3D skeleton. The simulation accepts elapsed time and has no Windows dependencies.
- [Art](src/Moss.Windows/Art) projects the skeleton into a depth buffer. Coat patterns follow local body coordinates. Lighting, contact shadows, a shared silhouette and gesture marks finish each frame.
- [Desktop](src/Moss.Windows/Desktop) reads Windows input and presents premultiplied pixels in a click-through layered window. The window can move independently of the rendering worker.
- [Studio](src/Moss.Windows/Studio) uses the same renderer for the pet picker and the rotating preview.
- [Tests](tests/Moss.Tests) cover movement, gesture recognition, poses, contact at screen edges, settings recovery and the rendered pixels.

[MIT license](LICENSE) · [Runtime notices](licenses)
