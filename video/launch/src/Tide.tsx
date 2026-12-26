import { AbsoluteFill } from "remotion";
import {
  Burst,
  Heart,
  Plate,
  Spark,
  Type,
  center,
  milk,
  ink,
  lemon,
  rose,
  pen,
} from "./Art";
import {
  FRONT,
  ease,
  fraction,
  hop,
  lerp,
  line,
  noise,
  pop,
  useStage,
} from "./movement";
import { Pet } from "./Pet";
import { Yarn } from "./Yarn";

function Kelp({
  x,
  h,
  height,
  seconds,
  green,
  slant,
}: {
  x: number;
  h: number;
  height: number;
  seconds: number;
  green: string;
  slant: number;
}) {
  return (
    <g
      transform={
        "translate(" +
        x +
        " " +
        h +
        ") rotate(" +
        (slant + 4 * Math.sin(seconds * 2 + x)) +
        ") scale(" +
        height / 500 +
        ")"
      }
    >
      <path
        d="M0 45Q-22-116 6-201Q44-328 0-436"
        fill="none"
        stroke={green}
        strokeWidth={16}
      />
      {Array.from({ length: 7 }, (_, i) => (
        <path
          key={i}
          d="M3 0 Q86 2 101 -114 Q-2 -104 3 0"
          fill={green}
          transform={
            "translate(" +
            10 * Math.sin(i - 2) +
            " " +
            (-45 - i * 60) +
            ") rotate(" +
            (Math.cos(i + seconds) * 9 - 5) +
            ") scale(" +
            (1 - 0.054 * i) * (i % 2 ? 1 : -1) +
            " " +
            (1 - 0.058 * i) +
            ")"
          }
        />
      ))}
    </g>
  );
}
function Starfish({
  x,
  y,
  s,
  rot,
}: {
  x: number;
  y: number;
  s: number;
  rot: number;
}) {
  return (
    <g
      transform={
        "translate(" + x + " " + y + ") scale(" + s + ") rotate(" + rot + ")"
      }
    >
      <path
        d="M-15-14Q1-84 16-14Q80-23 27 9Q57 75 0 27Q-55 73-26 10Q-84-17-15-14"
        fill="#ff8769"
        stroke="#fc8769"
        strokeWidth="9"
        strokeLinejoin="round"
      />
      <g fill="#ffc593">
        <circle cy="-17" r="4" />
        <circle cx="-13" cy="4" r="6" />
        <circle cx="12" cy="9" r="5" />
      </g>
    </g>
  );
}

function Lagoon() {
  const { w, h, t } = useStage();
  return (
    <>
      <svg width={w} height={h} style={{ position: "absolute", inset: 0 }}>
        <defs>
          <linearGradient id="ocean" x1="0" y1="0" x2=".2" y2="1">
            <stop offset="0" stopColor="#abf5e2" />
            <stop offset=".68" stopColor="#50c2ce" />
            <stop offset="1" stopColor="#3a99b7" />
          </linearGradient>
          <linearGradient id="light" x1="0" y1="0" x2="0" y2="1">
            <stop stopColor={milk} stopOpacity=".49" />
            <stop offset=".82" stopColor={milk} stopOpacity="0" />
          </linearGradient>
        </defs>
        <rect width={w} height={h} fill="url(#ocean)" />
        {[0, 1, 2, 3, 4].map((i) => (
          <path
            key={i}
            transform={
              "translate(" +
              (w * (0.17 + i * 0.23) + 52 * Math.sin(t + i)) +
              " 0) skewX(-25)"
            }
            fill="url(#light)"
            d={"M0 0h" + (58 + 75 * noise(i)) + "l90 " + h + "h-280Z"}
          />
        ))}
        <path
          fill="#298e9c"
          d={
            "M0 " +
            h * 0.79 +
            "q" +
            w * 0.2 +
            " -115 " +
            w * 0.55 +
            " 8T" +
            w +
            " " +
            h * 0.77 +
            "V" +
            h +
            "H0Z"
          }
        />
        {[0.01, 0.066, 0.877, 0.958, 0.99].map((v, i) => (
          <Kelp
            key={i}
            x={w * v}
            h={h * 0.9}
            height={225 + 212 * noise(i + 7)}
            seconds={t}
            green="#288996"
            slant={i % 2 ? -19 : 19}
          />
        ))}
        <path
          fill="#eed594"
          d={
            "M0 " +
            h * 0.8 +
            "Q" +
            w * 0.26 +
            " " +
            h * 0.72 +
            " " +
            w * 0.58 +
            " " +
            h * 0.824 +
            "T" +
            w +
            " " +
            h * 0.77 +
            "V" +
            h +
            "H0Z"
          }
        />
        <path
          fill="#ffe9b7"
          d={
            "M0 " +
            h * 0.91 +
            "Q" +
            w * 0.37 +
            " " +
            h * 0.795 +
            " " +
            w * 0.66 +
            " " +
            h * 0.851 +
            "T" +
            w +
            " " +
            h * 0.852 +
            "V" +
            h +
            "H0Z"
          }
        />
        {Array.from({ length: 64 }, (_, i) => (
          <ellipse
            key={i}
            cx={noise(i) * w}
            cy={h * (0.88 + 0.12 * noise(200 + i))}
            rx={3 + noise(i) * 7}
            ry={3}
            fill="#cc853946"
          />
        ))}
        <Starfish x={w * 0.25} y={h * 0.927} s={1.18} rot={27} />
        <Starfish x={w * 0.783} y={h * 0.953} s={0.81} rot={-23} />
        <Kelp
          x={w * 0.028}
          h={h + 40}
          height={295}
          green="#166c73"
          seconds={t}
          slant={19}
        />
        <Kelp
          x={w * 0.997}
          h={h + 12}
          height={401}
          green="#146371"
          seconds={t}
          slant={-20}
        />
      </svg>
      {Array.from({ length: 28 }, (_, i) => {
        const v = fraction(noise(i + 3) + t * (0.075 + 0.075 * noise(i + 1))),
          y = (1 - v) * h,
          x = noise(180 + i) * w + Math.sin(v * 9 + i) * 32;
        const radius = 7 + noise(31 + i) ** 3 * 48;
        return (
          <div
            key={i}
            style={{
              ...center(x, y),
              width: radius * 2,
              height: radius * 2,
              background:
                "linear-gradient(140deg,#ffffff47,#dcf9ff00 55%,#c8fffd66)",
              borderRadius: "50%",
              border: "3px solid #e9fffa94",
            }}
          >
            <div
              style={{
                ...center(radius * 0.56, radius * 0.49),
                background: milk,
                borderRadius: "50%",
                rotate: "-41deg",
                width: 0.52 * radius,
                height: 0.21 * radius,
              }}
            />
          </div>
        );
      })}
    </>
  );
}

export function Tide() {
  const { w, h, t, tall } = useStage();
  const x = w * (tall ? 0.52 : 0.669);
  const floor =
    h * (tall ? 0.751 : 0.838) +
    h * 0.58 * (1 - pop(t, 0.068, 0.78)) -
    23 * Math.sin(4 * t);
  const size = tall ? 754 : 809;
  const contactX = x - size * 0.376,
    contactY = h * (tall ? 0.751 : 0.838) - 0.31 * size + 17;
  const flight = line(t, 0, 1.51);
  const rebound = line(t, 1.51, tall ? 2.95 : 2.56);
  const bx = lerp(0.705 * w, contactX, flight) - (contactX + 222) * rebound;
  const by =
    lerp(-116, contactY, flight * flight) -
    hop(rebound) * (tall ? 392 : 127) +
    (tall ? 352 : 408) * rebound;
  const hit = t > 1.35 && t < 1.8;
  const dance = t >= 2.83;
  return (
    <Plate color="#7cd7d8">
      <Lagoon />
      <div
        style={{
          ...center(x, h * (tall ? 0.782 : 0.875)),
          width: size * 0.97,
          height: 98,
          borderRadius: "50%",
          background:
            "radial-gradient(ellipse closest-side,#27505b4c,transparent)",
        }}
      />
      <Pet
        id="inky"
        x={x}
        floor={floor}
        size={size}
        angle={FRONT + 0.19 * Math.sin(t * 3)}
        act={hit ? "swat" : dance ? "dance" : t > 1.8 ? "wave" : "idle"}
        age={hit ? t - 1.35 : dance ? t - 2.83 : t > 1.8 ? t - 1.8 : t}
        pose={{
          time: t,
          gazeX: -0.52 + 0.6 * Math.sin(t * 4),
          gazeY: t < 1.46 ? -0.52 : 0.19,
        }}
        reach={[-13, -12]}
      />
      {t < 3.05 ? (
        <Yarn
          x={bx}
          y={by}
          r={tall ? 70 : 85}
          spin={t * 241}
          tailAngle={72 - 237 * ease(t, 0.9, 1.98)}
        />
      ) : null}
      <Burst
        x={contactX + 54}
        y={contactY}
        age={t - 1.51}
        palette={[lemon, milk, rose]}
        r={280}
      />
      <Type
        name="Inky's entrance"
        x={w * (tall ? 0.5 : 0.267)}
        y={h * (tall ? 0.223 : 0.393)}
        size={tall ? 192 : 225}
        fill={ink}
        stroke={milk}
        lift="#17788842"
        rot={-7}
        enter={pop(t, tall ? 1.25 : 1.84, 0.5)}
      >
        {tall ? "Hi, Inky!" : "Hi,\nInky!"}
      </Type>
      {t > 2 ? (
        <>
          <Type
            name="The octopus"
            x={w * (tall ? 0.48 : 0.292)}
            y={h * (tall ? 0.333 : 0.694)}
            size={tall ? 78 : 85}
            face={pen}
            weight={700}
            rot={-6}
            fill={ink}
            enter={pop(t, 2.48)}
          >
            Eight little arms.
          </Type>
          <Heart
            x={w * (tall ? 0.826 : 0.873)}
            y={h * (tall ? 0.438 : 0.236) + 15 * Math.sin(t * 4)}
            size={100 * pop(t, 2.03)}
            rot={17}
          />
          <Spark
            x={w * (tall ? 0.24 : 0.482)}
            y={h * (tall ? 0.403 : 0.292)}
            angle={t * 24}
            size={82 * pop(t, 2.3)}
          />
          <Spark
            x={w * (tall ? 0.152 : 0.899)}
            y={h * (tall ? 0.54 : 0.412)}
            angle={-t * 30}
            size={49 * pop(t, 2.47)}
            color={lemon}
          />
        </>
      ) : null}
      <AbsoluteFill
        style={{
          opacity: ease(t, 4.21, 4.5),
          clipPath:
            "circle(" +
            ease(t, 4.17, 4.5) * 124 +
            "% at " +
            x +
            "px " +
            (floor - size * 0.39) +
            "px)",
          background: milk,
        }}
      />
    </Plate>
  );
}

export function Splash() {
  const { w, h, t } = useStage();
  if (t < 15.47 || t > 16.59) return null;
  const high = ease(t, 15.48, 16.52);
  return (
    <svg width={w} height={h} style={{ position: "absolute", inset: 0 }}>
      {[milk, "#7be8e0", "#45b7c7"].map((color, j) => {
        const base = lerp(h + 190, -h - 920, high) + j * 116;
        const d =
          "M0 " +
          base +
          Array.from(
            { length: 6 },
            (_, i) =>
              "q" +
              w / 12 +
              " " +
              (158 * Math.cos(i + t * 6) + 47) +
              " " +
              w / 6 +
              " 0",
          ).join("") +
          "v" +
          (h + 610) +
          Array.from(
            { length: 6 },
            (_, i) =>
              "q-" +
              w / 12 +
              " " +
              (150 * Math.sin(i + t * 6) - 48) +
              " -" +
              w / 6 +
              " 0",
          ).join("") +
          "Z";
        return <path key={color} fill={color} d={d} />;
      })}
      {Array.from({ length: 20 }, (_, i) => (
        <circle
          key={i}
          cx={w * noise(i + 17)}
          cy={lerp(h + 100, -h - 198, high) + noise(i + 5) * 265}
          r={noise(i + 2) * 35}
          fill="#ffffff88"
        />
      ))}
    </svg>
  );
}
