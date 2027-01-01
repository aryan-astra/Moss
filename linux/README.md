# Moss on Linux

Moss greets you the first time you open Studio. Choose from 52 companions, including Clippy, The Dot, Merlin, Rocky and F1 in the **Office** group. Studio remembers your selection. Try 31 actions in Original or Anime style and edit the colors and proportions. On a composited X11 desktop, your pet can also follow your pointer between monitors.

## Install

Choose a **linux-x64** download from the [latest release](https://github.com/aryan-astra/Moss/releases/latest) or [build from source](#build). Both packages target x86-64 Linux with glibc and include the .NET runtime.

The 2.7.1 preview is available as a [Debian package](https://github.com/aryan-astra/Moss/releases/download/v2.7.1/Moss-2.7.1-linux-x64.deb) or [portable archive](https://github.com/aryan-astra/Moss/releases/download/v2.7.1/Moss-2.7.1-linux-x64.tar.gz). Both downloads and [their checksums](https://github.com/aryan-astra/Moss/releases/download/v2.7.1/Moss-2.7.1-linux-x64.sha256) come from [118bc5e](https://github.com/aryan-astra/Moss/tree/118bc5e20d208625642f1c459bb9f783c2560a58), which added the Linux app after the v2.7.1 tag.

- **Debian or Ubuntu** — Download the `.deb` file. In its folder, run `sudo apt install ./Moss-<version>-linux-x64.deb`, replacing `<version>` with the release number. Launch **Moss** from your applications menu or run `moss`.
- **Portable** — Unpack the `.tar.gz` in your home directory and run `./Moss` from the extracted folder. Install the native libraries below if needed.

To check a download, place the matching `.sha256` file beside the package and run `sha256sum --check --ignore-missing Moss-<version>-linux-x64.sha256`. Check that the package you downloaded is listed as `OK`. The files use manual updates.

## Play

Pick a pet in **Companions**. Press **Wave** for a greeting, or select an action and press **Replay**. Try **Run** to see Quire and Vesper take flight.

Click the pet's head in the meadow to pat it, or rub back and forth for a reaction. Click the grass with the left, right or middle button to swat with the left paw, right paw or both. Hold still briefly, then move the pointer to guide the reach. Drag right away with the left button to turn the pet instead.

**Looks** changes the coat, eyes and ears. **Settings** controls size, pointer distance, speed, volume and reduced motion. With reduced motion on, you can still tap and turn the pet, and held clicks skip the moving reach.

Use **Mini view** for a small interactive meadow. Resize it or move it by its title bar. Moss asks to stay above other windows in this mode. Your window manager decides whether to honor that request. Click **Back to Studio** to restore the controls.

| Shortcut | What happens |
| --- | --- |
| Ctrl + 1, 2 or 3 | Open Companions, Looks or Settings |
| Ctrl + 4 | Open Contact |
| Ctrl + 5 | Open Privacy |
| Ctrl + Tab or Ctrl + Shift + Tab | Cycle through all five pages forward or backward |
| Left, Right or Home | Turn the pet or face forward when the meadow has focus |
| Space | Swat in the focused meadow |
| Ctrl + M | Switch between Mini view and Studio |
| Ctrl + W | Close to the desktop if the overlay is on, otherwise quit |
| Ctrl + Q | Quit Moss |

**Desktop pet** needs a composited X11 session with transparency and input shapes. The overlay samples pointer position and three mouse buttons. It lets clicks through, so patting over a button also clicks that button. Very quick taps can fall between samples. Select **Close to desktop** to leave the pet running. Launch Moss again to reopen Studio. Without a session bus, restore the minimized window instead. Use **Quit** to exit.

On Wayland, XWayland and X11 without a compositor, play in Studio. [Wayland keeps global positions private](https://wayland.freedesktop.org/docs/book/Protocol.html). Moss does not request screen sharing, raw input devices or administrator access for pointer tracking. Desktop toys, houses, window climbing, the sculpted renderer and media controls are currently Windows features. The Mac version also has yarn.

## Contact and privacy

Open **Contact** to write to [Aryan](mailto:aryan.connectit@gmail.com). Choose a topic, add a subject and write your message. Your name and reply email are optional. Check **Include** to share the displayed Moss version, Linux kernel major version and drawing mode. You can leave every report off.

**Email draft** opens your email app for review. Send the draft there when ready. If the draft is too long or no app opens, use **Copy message** and paste it into an email to `aryan.connectit@gmail.com`. Your email app uses your sending address.

When a build has an HTTPS service, **Send message** submits to the displayed destination. If receipt is uncertain, retry the unchanged message to reuse its reference. **Save locally** appears only with a local preview service and keeps the submission on your computer. Use the email option to reach Aryan from a preview. Unsent text stays in Studio until you quit.

In **Privacy**, all three reports start off. With no service configured, Moss collects and sends no reports. When a destination appears, choose each report separately or use **Turn off all**. Changes apply immediately and consent is specific to that destination.

- **Usage** includes time open, launches, Studio visits and pet choices. A random ID links usage reports for one calendar month.
- **Diagnostics** groups errors and crashes by feature, code and signature. It excludes error text.
- **Performance** groups startup and frame timings, CPU and memory use into ranges.

Each report includes the Linux platform and Moss version. Reports exclude message text, files, screenshots, clipboard contents, keyboard input and pointer activity.

## Native libraries

Moss uses GTK 3, Cairo, JavaScriptCoreGTK 4.1 and SDL 2. The drawing scripts and short pet sounds are bundled with the app. A browser, Node.js and an internet connection are unnecessary at runtime.

On Ubuntu 24.04, install the libraries for the portable build with the following command.

```sh
sudo apt install libgtk-3-0t64 libcairo2 librsvg2-common adwaita-icon-theme shared-mime-info libjavascriptcoregtk-4.1-0 libsdl2-2.0-0 libx11-6 libxext6
```

On Debian 12, use `libgtk-3-0` in place of `libgtk-3-0t64`. Minimal systems also need the [native dependencies for .NET](https://learn.microsoft.com/dotnet/core/install/linux-debian#dependencies). On a typical desktop these are already present.

Moss stores its profile in `$XDG_CONFIG_HOME/moss/` or `~/.config/moss/`. Pet settings live in `settings.json` and report choices in `privacy.json`. Depending on your choices, `insights/` can hold the monthly usage ID and one crash signature for the next launch. To uninstall, quit and run `sudo apt remove moss` or delete the portable directory. Your profile remains until you delete it.

## Build

Use the .NET 10 SDK from [global.json](../global.json). Run from the repository root. Building the packages also requires `desktop-file-utils`, `dpkg-dev` and `xz-utils`.

```sh
dotnet run --project src/Moss.Linux -c Release
dotnet run --project tests/Moss.Linux.Tests -c Release
./linux/build.sh
```

The packaging script publishes a trimmed, self-contained app. It unpacks both distributions, compares them with the publish tree, verifies the version and writes the downloads and SHA-256 file to `artifacts/`.

For the graphical tests, install `xvfb xauth xcompmgr xdotool x11-utils dbus-x11 weston imagemagick` and run `./linux/test.sh`. It uses temporary profiles, a dummy audio device, an isolated X server and a nested Wayland compositor. The captures under `artifacts/linux-previews/` contain only test windows.
