# Drawing a Moss companion

The desktop artwork lives in [artists](artists). The first local snapshot came from the Moss web project's `getmoss` artists. Update the source modules here and commit the generated [desktop bundle](../../src/Moss.Windows/Art/Live/companions.js) with the changes. A Windows launch reads embedded resources, so it needs neither Node nor an internet connection.

## How a gesture reaches the screen

For a wave or a tap without a pointer target, use `localHand` from [reach.js](artists/reach.js) to project the paw from its shoulder as the body turns. Use `clearFace` to guide the wrist past the cheek. A dragged target already has screen coordinates. Keep it there while the body leans into the grip.

1. [Follower](../../src/Moss.Core/Follower.cs) tracks pursuit, gait and the press that started a catch. A long press can add the second paw without starting a fresh strike. The pointer only pins the window during a moving grip or a toy impact.
2. [LiveArtists](../../src/Moss.Core/LiveFrame.cs) writes a compact pose to the shared numeric buffer. [desktop.js](../../src/Moss.Windows/Art/Live/desktop.js) converts heading, depth, timing and clothing into the artist's coordinate system. The artist draws around the feet. At scale 1 the origin is (110, 145) and a drawing unit spans 2.36 pixels.
3. Start with [reach.js](artists/reach.js). Cats use `reachPose` and `shiftWeight` in [felines.js](artists/felines.js) to keep a low stance. For pets that rear up, use `rise(p)` to transfer weight to the hind feet. Move the torso and shoulder first. Apply `limitReach` from the final shoulder, then draw the elbow, forearm and tip. Inky has a larger range, and a bird can bend its wing at the elbow while maintaining contact at the tip.
4. Use `supportWeight(p, side)` to bring the second limb in. Keep the contact anchor on the loaded tip while its partner is still on the way. A midpoint works once both pads meet. Emit one paw anchor and a head anchor, plus supporting feet with their pressure. Use [footing.js](artists/footing.js) to keep the planted feet from sliding.
5. Fit [clothing](artists/wardrobe.js) to the moving torso before the face and foreground limbs. Place mittens at the final painted tips. Check sideways views, the back, folded limbs and the point where a sleeve crosses a cheek. Give listening its own small detail such as an ear flick, tail wave or feather lift.
6. [VectorCanvas](../../src/Moss.Windows/Art/VectorCanvas.cs) paints the commands. [CompanionView](../../src/Moss.Windows/CompanionView.cs) resolves the scaled contact and fits the visible silhouette to the monitor. A numerically correct anchor can still fall on an empty gap, so inspect the painted grip as well.

## Adding a visitor

Give the visitor a stable lowercase ID in [companions.js](artists/companions.js) and the [roster](../../src/Moss.Core/Roster.cs). Select a resident family for its home and fallback. Add its travel mode, stride, leap, habit and favorite activity to [Personality](../../src/Moss.Core/Personality.cs). Match coat pigments in LiveFrame and choose an appropriate wrist or wing shape in [WorkArt](../../src/Moss.Windows/Art/WorkArt.cs). Voice and contact materials live in [Audio](../../src/Moss.Core/Audio).

Keep individual drawing modules deterministic. The recorder supports a small set of vector operations. Avoid browser APIs and per-pet animation timers. Studio seeks directly to poses and can draw between two desktop frames.

## Verification

For an interactive comparison, launch `./scripts/DesignLab.ps1` at the repository root. Changes to drawing modules reload in the same tab. Add `-Watch` when working on C# code. The optional `-Review` switch uses a separate loopback port and a Debug build so you can keep the regular preview open. Use **Compare** to see one timestamp in both renderers and **Expand stage** for a closer inspection. In **Reach** for cats or **Stand** for other pets, select **Center** to reset a drag.

To inspect a saved pose, open a Studio link such as [Moss waving at −35°](http://127.0.0.1:53217/#study=moss&action=Wave&time=0.84&angle=-35&anime=true&softness=80) while the lab runs. These links open a paused comparison in a temporary copy. **Save frame** exports the image and **Exit preview** returns to the regular library. The link can also set `reach` and `aimY` for a standing pose or `outfit`, `thread` and `mittens` for a fitting. The fragment stays in the browser.

The Android build uses [browser](browser) and the modules in [artists](artists) while a new npm version is being developed. Run `npm --prefix scripts/art run check:package` to compare both sets with the adjacent `moss-npm-package` checkout. You can also run `node scripts/art/verify-package.mjs path/to/package` on an unpacked npm tarball. Both checks are read-only.

Run from the checkout root on Windows with the pinned .NET SDK.

```powershell
npm ci --prefix scripts/art --ignore-scripts
npm --prefix scripts/art test
npm --prefix scripts/art run sync
npm --prefix scripts/art run check
dotnet run --project tests/Moss.Tests -c Release
dotnet run --project tests/Moss.Tests -c Release -- --motion-qa artifacts/motion
```

Each row on a motion sheet follows the same timed press, raised hold, pull and release. The pink ring represents the stationary cursor position within each cell. Check the actual tip, supporting foot and head across the transition. The CSV files measure contact error, connected pixels, frame edges and head displacement. The normal Windows suite also checks small and large renders, the sculpted fallback, both styles and control hit regions.

## Interaction references

The reference review compared these public examples and their available source. Moss uses its own artwork, code and sounds.

- [0xlau/CatCursor](https://github.com/0xlau/CatCursor/tree/3fce9a372faf1710adb437d3466d3161b50f4a3b) demonstrates pursuit, dragging and rest across a desktop. Its [third-party notices](https://github.com/0xlau/CatCursor/blob/main/THIRD_PARTY_NOTICES.md) distinguish the app wrapper from the vendor artwork.
- [brocketdesign/cat-cursor](https://github.com/brocketdesign/cat-cursor/tree/320436985a25f86e9e4518ab54f4dce4d7f83117) provided a comparison for Windows and macOS overlays, animal-specific sounds and thrown yarn.
- [Cat Cursor](https://www.catcursor.space/) shows how a visible pointer can coexist with pets, clicks, rolling, dragging and naps. Its [playground](https://cat-cursor-xi.vercel.app/) makes it possible to compare an isolated action with the way it starts and ends in motion.
- [Microsoft Agent states](https://learn.microsoft.com/en-us/windows/win32/lwef/agent-states) describes selecting different animations for a state. In Moss, personality and current activity determine which reactions can interrupt a pose.
