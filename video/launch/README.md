# Moss in a minute

A one-minute launch film in two native layouts with matching covers. Midnight chases the cursor and bats a ball of yarn into Inky’s lagoon. The rest of the cast joins them before a tour of the apps, npm package and playground. The story uses on-screen lettering and sound with no spoken narration.

## Preview and export

Use Node.js 24 or newer, npm, and FFmpeg with `ffmpeg` and `ffprobe` on the path. From `video/launch`, install the pinned dependencies with `npm ci`. Remotion downloads its browser on first use.

| Command | Result |
| --- | --- |
| `npm run dev` | Build the sound mix and open the editable timeline in Studio |
| `npm run lint` | Run ESLint and TypeScript checks |
| `npm run render` | Write `out/Moss-Launch.mp4` and the matching PNG at 1920 × 1080 |
| `npm run render:vertical` | Write `out/Moss-Launch-Vertical.mp4` and its PNG at 1080 × 1920 |
| `npm run mix` | Rebuild the 48 kHz music, effects and full mix in `public/mix/` |

Each master contains 3,600 frames at 60 fps. The exporter checks the dimensions, duration, frame count and stream timing. It encodes the 24-bit master once to stereo AAC and preserves the H.264 picture. It refuses to overwrite an existing film or cover. Use `npm run render -- --out out/cut-2.mp4` to keep an earlier cut.

To change only the sound, supply a matching **silent** picture master with `npm run render -- --from path/to/picture.mp4 --out out/remix.mp4`. Use `render:vertical` for the portrait composition. Pick a new output name for each render. Generated mixes, exports and dependency folders stay out of Git.

### Smaller sharing copies

This command keeps the original audio and frame rate. For the vertical cut, use the vertical master and a unique output filename. The scale expression preserves orientation.

```sh
ffmpeg -n -i out/Moss-Launch.mp4 -map 0:v:0 -map 0:a:0 -vf "scale=1280:1280:force_original_aspect_ratio=decrease:flags=lanczos" -c:v libx264 -profile:v high -preset fast -tune animation -crf 22 -threads:v 2 -maxrate 2750k -bufsize 4800k -g 120 -pix_fmt yuv420p -c:a copy -movflags +faststart out/Moss-Launch-share.mp4
```

## Edit map

The `Moss` and `Moss-Social` compositions share timing. Each scene chooses its own framing, sizes and motion for the active layout. The cover compositions are `Moss-Cover` and `Moss-Social-Cover`.

| Start in seconds | Scene | Source in `src/` |
| ---: | --- | --- |
| 0 | Two golden eyes, a click and the Moss reveal | `Hello.tsx` |
| 6.5 | A cursor chase, a pat and a yarn toss | `Chase.tsx`, `Yarn.tsx` |
| 16 | Inky catches the yarn underwater | `Tide.tsx` |
| 20.5 | All 40 pets | `Cast.tsx` |
| 24 | Coat, eyes, ears and anime style | `Looks.tsx` |
| 28.5 | Windows companion studio and music reactions | `Desktop.tsx`, `listen.ts` |
| 33.5 | Android overlay, app dismissal and rotation | `Phone.tsx` |
| 40 | `npm install getmoss` and the HTML embed option | `Install.tsx` |
| 44 | Playground gestures on desktop or mobile | `Online.tsx` |
| 48 | Clover hops, Ducky rolls and Ember naps | `Tricks.tsx` |
| 52.5 | Dance party | `Finale.tsx` |
| 54.5 | Download address and goodbye wave | `Finale.tsx` |

## Artwork and sound

The motion and painting functions come from `getmoss` 0.5.0. `Pet.tsx` and `movement.ts` rebuild each pose at the playhead so scrubbing and parallel renders use the same timing. Edit the scenes in React for choreography and use the Studio inspector for linked lettering. The three bundled fonts have licenses in `public/fonts/`. The terminal uses Consolas with a monospace fallback.

Windows, Android and web demos animate real Moss 2.7.0 and playground captures. The framing, cursor paths, music player and transitions are staged for the film. The phone sequence begins with overlay permission granted.

Sound supplied the original instrumental, foley and keyboard performances in `audio/`. The pet calls, footsteps and toy sounds come from the shipped package. `mix.mjs` places 80 cues in stereo and briefly lowers the theme around key sounds. Edit the cue times and levels there, then run `npm run mix`. Studio exposes music and effects separately for auditioning. The master export uses the mix from the script.
