import { AbsoluteFill } from "remotion";
import {
  Bloom,
  Brand,
  Burst,
  Dots,
  Heart,
  Plate,
  Radiate,
  Spark,
  Type,
  center,
  ink,
  iris,
  lemon,
  melon,
  milk,
  rose,
  sans,
  sea,
} from "./Art";
import { Pet } from "./Pet";
import { beat, ease, FRONT, noise, pop, TAU, useStage } from "./movement";

export function Dance() {
  const { w, h, t, tall } = useStage();
  const cast = tall
    ? ["puck", "inky", "pip", "moss", "tiger"]
    : ["puck", "moss", "inky", "pip", "tiger"];
  return (
    <Plate color="linear-gradient(168deg,#60467c 10%,#a96794 61%,#fa987c)">
      <svg width={w} height={h} style={{ position: "absolute", inset: 0 }}>
        <defs>
          <linearGradient id="spot" x1="0" x2="0" y1="0" y2="1">
            <stop stopColor="#f9e2a5" stopOpacity=".56" />
            <stop offset="1" stopColor={milk} stopOpacity=".04" />
          </linearGradient>
        </defs>
        {[0, 1, 2, 3].map((i) => (
          <path
            key={i}
            transform={
              "translate(" +
              w * (0.145 + i * 0.241) +
              " -20) rotate(" +
              22 * Math.sin(t * 3 + i * 2) +
              ")"
            }
            fill="url(#spot)"
            d={"M-30 0H30L330 " + h + "H-330Z"}
          />
        ))}
        <ellipse
          cx={w * 0.5}
          cy={h * 1.07}
          rx={w * 0.89}
          ry={h * 0.35}
          fill="#e78798"
        />
        {cast.map((_, i) => (
          <ellipse
            key={i}
            cx={w * (0.1 + 0.2 * i)}
            cy={h * (0.862 + 0.045 * Math.sin(i))}
            rx={w * 0.145}
            ry={h * 0.046}
            fill="#ffef9e52"
          />
        ))}
      </svg>
      <Dots time={t} colors={[milk, lemon, iris]} count={50} />
      {Array.from({ length: 14 }, (_, i) => {
        const r = noise(i + 45);
        const y = (noise(i + 3) + t * 0.19) % 1;
        return (
          <Spark
            key={i}
            x={w * r}
            y={h * y}
            size={21 + 36 * Math.sin(i + t * 4) ** 2}
            angle={i + t * 21}
            color={i % 2 === 0 ? lemon : milk}
          />
        );
      })}
      <Type
        name="Dance party"
        x={w * 0.5}
        y={h * (tall ? 0.197 : 0.254)}
        size={tall ? 215 : 274}
        fill={milk}
        rot={-7}
        lift={ink}
        enter={pop(t, 0.01, 0.38) * (1 + 0.055 * beat(t % 0.5, 0, 0.4))}
      >
        Dance!
      </Type>
      {cast.map((id, i) => {
        const front = tall ? i > 2 : i === 2;
        const x = tall
          ? front
            ? i === 3
              ? 0.286
              : 0.714
            : 0.179 + i * 0.317
          : 0.1 + i * 0.2;
        const size = tall
          ? front
            ? 392
            : i === 1
              ? 331
              : 278
          : i === 2
            ? 410
            : 340;
        const d = t + 0.17 * i;
        return (
          <Pet
            key={id}
            id={id}
            size={size}
            x={x * w}
            floor={
              h *
                (tall ? (front ? 0.832 : 0.574) : 0.848 + 0.035 * Math.sin(i)) -
              20 * Math.sin(d * TAU) ** 2
            }
            act="dance"
            age={1.05 * d}
            angle={FRONT}
            zoom={pop(t, 0.036 * i, 0.334)}
            anime={i === 3}
          />
        );
      })}
      <Burst
        x={w * 0.5}
        y={h * 0.33}
        age={t - 0.07}
        r={530}
        palette={[lemon, milk, rose]}
        count={17}
      />
      <div
        style={{
          ...center(w * 0.5, h * 0.6),
          width: 2640,
          height: 2640,
          scale: ease(t, 1.68, 2),
          borderRadius: "50%",
          background: lemon,
        }}
      />
    </Plate>
  );
}

export function Meadow({ cover = false }: { cover?: boolean }) {
  const { t, w, h, tall } = useStage();
  return (
    <>
      <Radiate x={w * 0.5} y={h * 0.4} color="#fff0a852" spin={t * 1.7} />
      <Dots time={t} count={25} />
      <svg width={w} height={h} style={{ position: "absolute", inset: 0 }}>
        <ellipse
          cx={w * 0.17}
          cy={h * 1.175}
          rx={w * 0.85}
          ry={h * 0.36}
          fill="#bfdb7f"
        />
        <ellipse
          cx={w * 0.941}
          cy={h * 1.137}
          rx={w * 0.77}
          ry={h * 0.342}
          fill="#97c76e"
        />
        <ellipse
          cx={w * 0.52}
          cy={h * 1.158}
          rx={w * 0.86}
          ry={h * 0.295}
          fill="#d6eb98"
        />
        {Array.from({ length: 27 }, (_, i) => {
          const x = w * noise(20 + i),
            y = h * (0.908 + 0.087 * noise(60 + i));
          return (
            <path
              key={i}
              d={"M" + x + " " + y + "l-7 -10m7 10l5 -13"}
              fill="none"
              stroke="#89ba64"
              strokeWidth={5}
              strokeLinecap="round"
            />
          );
        })}
      </svg>
      <Bloom
        x={w * 0.053}
        y={h * 0.124}
        size={tall ? 209 : 254}
        angle={t * 18}
        core={melon}
      />
      <Bloom
        x={w * 0.949}
        y={h * 0.131}
        size={tall ? 169 : 211}
        angle={-t * 19}
        color={rose}
        core={milk}
      />
      <Bloom x={w * 0.034} y={h * 0.96} size={154} angle={t * 9} color={milk} />
      <Bloom
        x={w * 0.966}
        y={h * 0.966}
        size={224}
        angle={-t * 11}
        color={melon}
      />
      <Spark
        x={w * (tall ? 0.13 : 0.287) - (cover ? 36 : 0)}
        y={h * (tall ? 0.3 : 0.255)}
        size={73 + 18 * Math.sin(t * 3)}
        color={milk}
        angle={t * 15}
      />
      <Spark
        x={w * (tall ? 0.83 : 0.714) + (cover ? (tall ? 67 : 24) : 0)}
        y={h * (tall ? 0.338 : 0.418)}
        size={88 + 18 * Math.sin(t * 3)}
        color={milk}
        angle={-t * 13}
      />
    </>
  );
}

export function End() {
  const { w, h, t, tall } = useStage();
  const settle = pop(t, 0.21, 0.67);
  const petY = h * (tall ? 0.843 : 0.897) + 240 * (1 - settle);
  const linkY = h * (tall ? 0.439 : 0.493);
  return (
    <Plate color={lemon}>
      <Meadow />
      <AbsoluteFill style={{ translate: "0px " + -35 * (1 - settle) + "px" }}>
        <Brand
          x={w * 0.5}
          y={h * (tall ? 0.251 : 0.245)}
          size={tall ? 322 : 292}
          age={t - 0.03}
        />
        <div
          style={{
            ...center(w * 0.5, linkY),
            width: tall ? 911 : 957,
            height: 132,
            borderRadius: 88,
            background: ink,
            scale: pop(t, 0.57, 0.47),
            boxShadow: "0 9px 0 #994f232d",
          }}
        >
          <Type
            name="Play or download"
            x={tall ? 455.5 : 478.5}
            y={61}
            size={tall ? 83 : 88}
            tracking={-0.034}
            face={sans}
            weight={805}
            fill={milk}
          >
            getmoss.pages.dev
          </Type>
        </div>
        <Type
          name="Where to find Moss"
          x={w * 0.5}
          y={linkY + (tall ? 144 : 123)}
          size={tall ? 51 : 52}
          face={sans}
          weight={725}
          tracking={-0.022}
          enter={pop(t, tall ? 0.83 : 1.45, 0.49)}
        >
          Windows · Android · Web · npm
        </Type>
      </AbsoluteFill>
      {!tall ? (
        <>
          <Pet
            id="clover"
            x={w * 0.294}
            floor={petY}
            size={249}
            age={Math.max(0, t - 0.25)}
            act={t > 0.25 && t < 0.83 ? "jump" : "idle"}
            angle={FRONT - 0.25}
          />
          <Pet
            id="retriever"
            x={w * 0.735}
            floor={petY}
            size={257}
            age={t}
            act={t < 1.45 ? "wave" : "idle"}
            angle={FRONT + 0.24}
          />
          <Pet
            id="ducky"
            x={w * 0.868}
            floor={petY - 10}
            size={276}
            age={t}
            act="dance"
            anime
          />
          <Pet
            id="axolotl"
            x={w * 0.159}
            floor={petY - 7}
            size={267}
            age={t}
            act="idle"
            angle={FRONT - 0.18}
          />
        </>
      ) : null}
      <Pet
        id="midnight"
        x={w * (tall ? 0.237 : 0.424)}
        floor={petY}
        size={tall ? 336 : 275}
        age={t}
        act={t < 1.45 ? "wave" : "idle"}
        angle={FRONT - 0.44 * ease(t, 2.38, 3.28)}
        pose={{ gazeX: 0.76, gazeY: -0.42 }}
      />
      <Pet
        id="inky"
        x={w * (tall ? 0.741 : 0.583)}
        floor={petY}
        size={tall ? 334 : 298}
        age={t > 1.43 ? t - 1.43 : t}
        act={t >= 1.43 && t < 2.88 ? "wave" : "idle"}
        angle={FRONT + 0.3}
        pose={{ gazeX: -0.82, gazeY: -0.28 }}
      />
      {tall ? (
        <Pet
          id="moss"
          x={w * 0.485}
          floor={petY + 105}
          size={273}
          age={t}
          act={t < 0.5 ? "jump" : "idle"}
        />
      ) : null}
      <Heart
        x={w * 0.5}
        y={petY - (tall ? 256 : 146) + 8 * Math.sin(t * 5)}
        size={(tall ? 144 : 103) * pop(t, 3.2, 0.41)}
        fill={melon}
        rot={-7}
      />
      <Burst
        age={t - 3.225}
        x={w * 0.5}
        y={petY - (tall ? 256 : 146)}
        r={tall ? 195 : 143}
        count={8}
        palette={[milk, melon, sea]}
      />
    </Plate>
  );
}
