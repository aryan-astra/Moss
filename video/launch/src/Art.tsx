import {
  AbsoluteFill,
  CanvasImage,
  Interactive,
  cancelRender,
  continueRender,
  delayRender,
  staticFile,
} from "remotion";
import {
  useLayoutEffect,
  useRef,
  type ReactNode,
  type CSSProperties,
} from "react";
import { beat, clamp, fraction, noise, pop, TAU, useStage } from "./movement";

export const ink = "#153833",
  milk = "#fffbed",
  lemon = "#ffdc62",
  melon = "#ff826e",
  sea = "#92e1d0",
  rose = "#ff9bb7",
  iris = "#bfb3ff";
export const round = "Fredoka, sans-serif",
  pen = "Caveat, cursive",
  sans = "DM, sans-serif";
if (typeof document !== "undefined") {
  const id = delayRender("Loading the Moss typefaces");
  Promise.all(
    [
      ["Fredoka", "fredoka", "300 700"],
      ["DM", "dm-sans", "100 1000"],
      ["Caveat", "caveat", "400 700"],
    ].map(async ([name, file, weight]) => {
      const font = await new FontFace(
        name,
        "url(" + staticFile("fonts/" + file + ".woff2") + ")",
        { weight },
      ).load();
      document.fonts.add(font);
    }),
  )
    .then(() => continueRender(id))
    .catch(cancelRender);
}

export const center = (x: number, y: number): CSSProperties => ({
  position: "absolute",
  left: x,
  top: y,
  translate: "-50% -50%",
});
export function Plate({
  color,
  children,
}: {
  color: string;
  children?: ReactNode;
}) {
  return (
    <AbsoluteFill
      style={{
        background: color,
        overflow: "hidden",
        fontFamily: round,
        color: ink,
      }}
    >
      {children}
    </AbsoluteFill>
  );
}

export function Picture({
  file,
  w,
  h,
  x = 0,
  y = 0,
}: {
  file: string;
  w: number;
  h: number;
  x?: number;
  y?: number;
}) {
  return (
    <CanvasImage
      name="Moss screen"
      src={staticFile("ui/" + file)}
      width={Math.round(w)}
      height={Math.round(h)}
      fit="fill"
      style={{ position: "absolute", left: x, top: y, width: w, height: h }}
    />
  );
}

type TypeProps = {
  children: string;
  x: number;
  y: number;
  size: number;
  rot?: number;
  fill?: string;
  stroke?: string;
  lift?: string;
  enter?: number;
  opacity?: number;
  face?: string;
  weight?: number;
  tracking?: number;
  style?: CSSProperties;
};
function Lettering({
  children,
  x,
  y,
  size,
  rot = 0,
  fill = ink,
  stroke = "",
  lift = "",
  enter = 1,
  opacity = 1,
  face = round,
  weight = 625,
  tracking = -0.042,
  style,
}: TypeProps) {
  return (
    <div
      style={{
        ...center(x, y),
        rotate: rot + "deg",
        scale: Math.max(0.0001, enter),
        opacity,
        color: fill,
        fontFamily: face,
        fontSize: size,
        fontWeight: weight,
        letterSpacing: tracking + "em",
        textAlign: "center",
        lineHeight: 1.04,
        whiteSpace: "pre",
        WebkitTextStroke: stroke ? size * 0.085 + "px " + stroke : undefined,
        paintOrder: "stroke fill",
        textShadow: lift ? "0 " + size * 0.062 + "px " + lift : undefined,
        ...style,
      }}
    >
      {children}
    </div>
  );
}
export const Type = Interactive.create({
  Component: Lettering,
  layout: "none",
  schema: {
    children: { type: "string", default: "", description: "Title" },
    fill: { type: "color", default: ink, description: "Ink" },
    size: {
      type: "number",
      hiddenFromList: false,
      default: 160,
      description: "Font size",
    },
    x: {
      type: "number",
      hiddenFromList: false,
      default: 960,
      description: "Horizontal center",
    },
    y: {
      type: "number",
      hiddenFromList: false,
      default: 540,
      description: "Vertical center",
    },
  },
});

export function Spark({
  x,
  y,
  size,
  color = milk,
  angle = 0,
  opacity = 1,
}: {
  x: number;
  y: number;
  size: number;
  color?: string;
  angle?: number;
  opacity?: number;
}) {
  return (
    <svg
      viewBox="-50 -50 100 100"
      width={size}
      height={size}
      style={{ ...center(x, y), rotate: angle + "deg", opacity }}
    >
      <path
        fill={color}
        d="M-4-44Q0-56 4-44C8-13 11-10 44-4Q56 0 44 4C12 9 8 10 4 44Q0 56-4 44C-10 12-12 9-44 4Q-56 0-44-4C-12-9-8-13-4-44Z"
      />
    </svg>
  );
}

export function Heart({
  x,
  y,
  size,
  rot = 0,
  fill = melon,
}: {
  x: number;
  y: number;
  size: number;
  rot?: number;
  fill?: string;
}) {
  return (
    <svg
      width={size}
      height={size}
      style={{ ...center(x, y), rotate: rot + "deg" }}
      viewBox="0 0 100 100"
    >
      <path
        d="M50 86 C-2 59 0 21 23 14 Q39 9 50 27 Q65 8 80 16 C105 26 92 61 50 86Z"
        stroke={milk}
        strokeWidth={6}
        fill={fill}
      />
      <path
        d="M19 37 Q20 28 29 26"
        stroke="#ffffffa8"
        fill="none"
        strokeLinecap="round"
        strokeWidth={6}
      />
    </svg>
  );
}

export function Bloom({
  x,
  y,
  size,
  angle = 0,
  color = milk,
  core = lemon,
}: {
  x: number;
  y: number;
  size: number;
  angle?: number;
  color?: string;
  core?: string;
}) {
  return (
    <svg
      viewBox="-50 -50 100 100"
      width={size}
      height={size}
      style={{ ...center(x, y), rotate: angle + "deg" }}
    >
      {[0, 1, 2, 3, 4, 5, 6, 7].map((i) => (
        <ellipse
          key={i}
          cx={0}
          cy={-26}
          rx={11}
          ry={22}
          fill={color}
          transform={"rotate(" + i * 45 + ")"}
        />
      ))}
      <circle r={17} fill={core} />
    </svg>
  );
}

export function Radiate({
  x,
  y,
  color,
  count = 18,
  spin = 0,
}: {
  x: number;
  y: number;
  color: string;
  count?: number;
  spin?: number;
}) {
  return (
    <svg
      viewBox="-50 -50 100 100"
      width={4800}
      height={4800}
      style={{ ...center(x, y), rotate: spin + "deg" }}
    >
      {Array.from({ length: count }, (_, i) => (
        <path
          key={i}
          d={"M0 0L-3.7 -52L3.7 -52Z"}
          transform={"rotate(" + (i * 360) / count + ")"}
          fill={color}
        />
      ))}
    </svg>
  );
}

export function Burst({
  x,
  y,
  age,
  r = 160,
  palette = [milk, lemon, rose],
  count = 10,
}: {
  x: number;
  y: number;
  age: number;
  r?: number;
  palette?: string[];
  count?: number;
}) {
  if (age < 0 || age > 0.8) return null;
  return (
    <>
      {Array.from({ length: count }, (_, i) => {
        const u = clamp(age / (0.5 + noise(9 + i) * 0.3)),
          a = ((i + 0.33) * TAU) / count;
        const distance =
          r *
          (0.27 + 0.73 * (1 - (1 - u) ** 3)) *
          (0.72 + 0.41 * noise(11 + i));
        const dx = x + Math.cos(a) * distance,
          dy = y + Math.sin(a) * distance + 0.21 * r * u * u;
        const size =
          r * (0.08 + noise(i + 8) * 0.12) * Math.sin(Math.PI * Math.sqrt(u));
        return i % 3 === 0 ? (
          <Spark
            key={i}
            x={dx}
            y={dy}
            size={size * 1.65}
            color={palette[i % palette.length]}
            angle={u * 94}
          />
        ) : (
          <div
            key={i}
            style={{
              ...center(dx, dy),
              width: size * 0.5,
              height: size * 1.6,
              background: palette[i % palette.length],
              borderRadius: 20,
              rotate: a + u * 2.7 + "rad",
            }}
          />
        );
      })}
    </>
  );
}

export function Brand({
  x,
  y,
  size,
  age,
  color = ink,
  edge = milk,
}: {
  x: number;
  y: number;
  size: number;
  age: number;
  color?: string;
  edge?: string;
}) {
  return (
    <div
      style={{
        ...center(x, y),
        rotate: "-4deg",
        display: "flex",
        fontSize: size,
        letterSpacing: "-.06em",
        fontWeight: 660,
        fontFamily: round,
        lineHeight: 1,
        paddingRight: ".07em",
        color,
      }}
    >
      {Array.from("Moss").map((char, i) => (
        <span
          key={i}
          style={{
            position: "relative",
            WebkitTextStroke: ".067em " + edge,
            paintOrder: "stroke fill",
            textShadow: "0 .038em 0 " + edge + ",0 .063em 0 #40253235",
            rotate: (-6 + 3 * i) * (1 - clamp(age * 2)) + "deg",
            scale: Math.max(0.001, pop(age, i * 0.064, 0.4)),
            transformOrigin: "50% 80%",
          }}
        >
          {char}
        </span>
      ))}
      <svg
        width={size * 0.52}
        height={size * 0.42}
        viewBox="0 0 110 90"
        style={{
          position: "absolute",
          left: "52%",
          top: "-21%",
          scale: pop(age, 0.21, 0.35),
          rotate: Math.sin(age * 3.4) * 5 + "deg",
          transformOrigin: "50% 90%",
        }}
      >
        <path
          d="M54 83Q48 47 25 38M54 79Q55 39 82 22"
          stroke={edge}
          strokeLinecap="round"
          fill="none"
          strokeWidth={18}
        />
        <path
          d="M52 61Q13 68 5 27Q53 20 52 61ZM54 55Q52 8 103 6Q105 51 54 55Z"
          fill="#8dcc57"
          stroke={edge}
          strokeWidth={9}
          strokeLinejoin="round"
        />
        <path
          d="M54 83Q48 47 25 38M54 79Q55 39 82 22"
          stroke={ink}
          strokeLinecap="round"
          fill="none"
          strokeWidth={6}
        />
      </svg>
    </div>
  );
}

export function Pointer({
  x,
  y,
  size = 100,
  rotate = 0,
  click = -2,
  hand = false,
}: {
  x: number;
  y: number;
  size?: number;
  rotate?: number;
  click?: number;
  hand?: boolean;
}) {
  const pulse = beat(click, 0, 0.23);
  const s = size * (1 - 0.21 * pulse);
  return (
    <>
      {click >= 0 && click < 0.38 ? (
        <div
          style={{
            ...center(x, y),
            borderRadius: "50%",
            width: click * size * 4,
            height: click * size * 4,
            border: "7px solid " + milk,
            opacity: 1 - clamp(click / 0.38),
          }}
        />
      ) : null}
      <svg
        viewBox="0 0 100 110"
        width={s}
        height={s * 1.1}
        style={{
          position: "absolute",
          left: x - s * (hand ? 0.4 : 0.1),
          top: y - 0.1 * s,
          transformOrigin: hand ? "40% 9%" : "10% 9%",
          rotate: rotate + "deg",
          overflow: "visible",
          filter: "drop-shadow(0 5px 0 #15383345)",
        }}
      >
        <path
          d={
            hand
              ? "M28 52V21C28-3 50-3 50 21V38C51 25 66 26 68 39C72 32 84 37 84 49Q96 43 96 62Q95 81 79 97L39 97Q14 80 5 62C-2 44 10 38 28 52Z"
              : "M10 10L88 52L53 59L72 92L54 102L35 68L13 94Z"
          }
          stroke={ink}
          fill={milk}
          strokeWidth={7.1}
          strokeLinejoin="round"
        />
      </svg>
    </>
  );
}

// A light stationary paper tooth, drawn once so the grain never crawls.
export function Paper() {
  const ref = useRef<HTMLCanvasElement>(null);
  const { w, h } = useStage();
  useLayoutEffect(() => {
    const ctx = ref.current!.getContext("2d")!;
    const pat = document.createElement("canvas");
    pat.width = pat.height = 256;
    const pc = pat.getContext("2d")!;
    const bytes = pc.createImageData(256, 256);
    for (let i = 0; i < 256 * 256; i++) {
      const v = noise(i) * 255;
      bytes.data.set([v, v, v, 255], i * 4);
    }
    pc.putImageData(bytes, 0, 0);
    ctx.fillStyle = ctx.createPattern(pat, "repeat")!;
    ctx.fillRect(0, 0, w, h);
  }, [w, h]);
  return (
    <canvas
      ref={ref}
      width={w}
      height={h}
      style={{
        position: "absolute",
        inset: 0,
        pointerEvents: "none",
        opacity: 0.036,
      }}
    />
  );
}

export function Dots({
  time,
  colors = [milk],
  count = 28,
}: {
  time: number;
  colors?: string[];
  count?: number;
}) {
  const { w, h } = useStage();
  return (
    <>
      {Array.from({ length: count }, (_, i) => {
        const x = fraction(noise(i + 3) + time * 0.008) * w,
          y =
            fraction(noise(i + 64) - time * (0.014 + 0.015 * noise(i + 4))) * h;
        const size = 4 + noise(i + 14) * 14;
        return (
          <div
            key={i}
            style={{
              ...center(x, y),
              width: size,
              height: size,
              borderRadius: "50%",
              background: colors[i % colors.length],
              opacity: 0.3 + 0.18 * Math.sin(time * 3 + i),
            }}
          />
        );
      })}
    </>
  );
}
