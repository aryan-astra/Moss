// Render either cut, or finish a silent master after adjusting the mix.
import { strict as assert } from "node:assert";
import { execFileSync } from "node:child_process";
import {
  existsSync,
  mkdirSync,
  mkdtempSync,
  rmdirSync,
  unlinkSync,
} from "node:fs";
import { dirname, join, resolve } from "node:path";
import { tmpdir } from "node:os";
import { fileURLToPath } from "node:url";
import { parseArgs } from "node:util";

const { values, positionals } = parseArgs({
  options: { from: { type: "string" }, out: { type: "string" } },
  allowPositionals: true,
});
const [id = "Moss"] = positionals;
assert(
  positionals.length <= 1 && ["Moss", "Moss-Social"].includes(id),
  "Choose Moss or Moss-Social",
);
const tall = id === "Moss-Social";
const project = fileURLToPath(new URL(".", import.meta.url));
const dest = resolve(
  values.out ??
    join(project, "out", tall ? "Moss-Launch-Vertical.mp4" : "Moss-Launch.mp4"),
);
const supplied = values.from ? resolve(values.from) : null;
assert(!existsSync(dest), "File already exists. Use --out to set a new path.");
const cover = dest.replace(/\.mp4$/i, ".png");
assert(
  cover !== dest && !existsSync(cover),
  "Choose a new .mp4 filename for the film and its .png cover.",
);
const cli = join(
  project,
  "node_modules",
  "@remotion",
  "cli",
  "remotion-cli.js",
);
const run = (binary, args) =>
  execFileSync(binary, args, {
    stdio: "inherit",
    windowsHide: true,
    cwd: project,
  });
const remotion = (...args) => run(process.execPath, [cli, ...args]);
function check(file, withAudio) {
  const { streams } = JSON.parse(
    execFileSync(
      "ffprobe",
      ["-v", "error", "-show_streams", "-of", "json", file],
      { encoding: "utf8", windowsHide: true },
    ),
  );
  const [v, a] = streams;
  assert.equal(streams.length, withAudio ? 2 : 1);
  assert.equal(v.codec_name, "h264");
  assert.equal(v.pix_fmt, "yuv420p");
  assert.equal(v.color_space, "bt709");
  assert.equal(v.width, tall ? 1080 : 1920);
  assert.equal(v.height, tall ? 1920 : 1080);
  assert.equal(v.avg_frame_rate, "60/1");
  assert.equal(Number(v.nb_frames), 3600);
  assert.equal(Number(v.start_time), 0);
  assert.equal(Number(v.duration), 60);
  if (withAudio) {
    assert.equal(a.codec_name, "aac");
    assert.equal(a.channels, 2);
    assert.equal(Number(a.sample_rate), 48000);
    assert.equal(Number(a.start_time), 0);
    assert(Math.abs(Number(a.duration) - 60) < 0.001);
  }
}

if (supplied) check(supplied, false);
mkdirSync(dirname(dest), { recursive: true });
await import("./mix.mjs");
const staging = supplied ? null : mkdtempSync(join(tmpdir(), "moss-picture-"));
const picture = supplied ?? join(staging, "picture.mp4");
if (!supplied) {
  remotion(
    "render",
    id,
    picture,
    "--muted",
    "--crf=15",
    "--codec=h264",
    "--color-space=bt709",
    "--pixel-format=yuv420p",
    "--image-format=png",
    "--x264-preset=fast",
    "--concurrency=3",
  );
  check(picture, false);
}
// Encode the 48 kHz stereo master just once, without touching the picture.
run("ffmpeg", [
  "-hide_banner",
  "-loglevel",
  "warning",
  "-nostdin",
  "-n",
  "-i",
  picture,
  "-i",
  join(project, "public", "mix", "Master.wav"),
  "-map",
  "0:v:0",
  "-map",
  "1:a:0",
  "-map_metadata",
  "-1",
  "-c:v",
  "copy",
  "-c:a",
  "aac",
  "-ar",
  "48000",
  "-b:a",
  "320k",
  "-t",
  "60",
  "-movflags",
  "+faststart",
  "-metadata",
  "title=Moss in a minute",
  "-metadata",
  "comment=getmoss.pages.dev",
  dest,
]);
check(dest, true);
if (staging) {
  unlinkSync(picture);
  rmdirSync(staging);
}
remotion("still", id + "-Cover", cover, "--image-format=png", "--log=warn");
console.log("Saved", dest, "and", cover);
