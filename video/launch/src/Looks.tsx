import {
  Bloom,
  Burst,
  Plate,
  Pointer,
  Spark,
  Type,
  center,
  ink,
  lemon,
  melon,
  milk,
  pen,
  rose,
  sea,
} from "./Art";
import { Pet } from "./Pet";
import { beat, ease, FRONT, keys, lerp, pop, useStage } from "./movement";

const choices = [
  ["#11101e", "#e68e55", "#6854a6", "#ff92be"],
  ["#ffca58", "#74ffe0", "#92c0ff", "#daff8b"],
  ["#181922", "#b17bdc", "#ee9265", "#ff88a4"],
];
const times = [0.75, 1.5, 2.5, 3.5];
const selection = [2, 1, 3];
export function Looks() {
  const { t, w, h, tall } = useStage();
  const px = tall ? w * 0.5 : w * 0.273,
    py = tall ? h * 0.385 : h * 0.51;
  const swatchX = w * (tall ? 0.406 : 0.674),
    swatchY = h * (tall ? 0.625 : 0.363);
  const dx = tall ? 142 : 122,
    dy = tall ? 138 : 146;
  const size = tall ? 654 : 728;
  const reveal = pop(t, 0, 0.57);
  const ear = pop(t, 2.5, 0.46),
    switchOn = ease(t, 3.44, 3.68);
  const aimX = selection.map((i) => swatchX + dx * i);
  const lastX = swatchX + dx * 2.61,
    lastY = swatchY + dy * 3;
  const pxs = keys(
    t,
    [0.05, 0.65, 0.94, 1.41, 1.74, 2.39, 2.66, 3.41, 3.71, 4.15],
    [
      w + 215,
      aimX[0],
      aimX[0],
      aimX[1],
      aimX[1],
      aimX[2],
      aimX[2],
      lastX,
      lastX,
      w + 215,
    ],
  );
  const pys = keys(
    t,
    [0.05, 0.65, 0.94, 1.41, 1.74, 2.39, 2.66, 3.41, 3.71, 4.15],
    [
      h * 0.72,
      swatchY,
      swatchY,
      swatchY + dy,
      swatchY + dy,
      swatchY + dy * 2,
      swatchY + dy * 2,
      lastY,
      lastY,
      h * 0.87,
    ],
  );
  const tapped = times.filter((time) => t >= time).length;
  const age = t - (times[tapped - 1] ?? -1);
  return (
    <Plate color={milk}>
      <div
        style={{
          ...center(px, py),
          width: (tall ? 763 : 854) * reveal,
          aspectRatio: "1",
          rotate: t * 8 + "deg",
        }}
      >
        <svg width="100%" height="100%" viewBox="-50 -50 100 100">
          <circle r="44.3" fill="#cee9bb" />
          {Array.from({ length: 17 }, (_, i) => (
            <circle
              key={i}
              transform={"rotate(" + (360 * i) / 17 + ")"}
              cy="-40"
              r="9.5"
              fill="#cee9bb"
            />
          ))}
        </svg>
      </div>
      <Pet
        id="midnight"
        x={px}
        floor={py + 0.415 * size}
        size={size}
        age={t >= 3.5 ? t - 3.5 : t}
        act={t >= 3.5 ? "wave" : "idle"}
        anime={t >= 3.5}
        angle={FRONT - 0.36 * Math.cos(t * 2.3)}
        zoom={
          reveal *
          (1 + 0.033 * beat(age, 0, 0.24) - 0.064 * ear - 0.055 * switchOn)
        }
        pose={{
          time: t,
          look: {
            coatColor: tapped >= 1 ? choices[0][2] : undefined,
            eyeColor: tapped >= 2 ? choices[1][1] : undefined,
            eyeSize: lerp(1, 1.205, pop(t, 1.5)),
            earColor: tapped >= 3 ? choices[2][3] : undefined,
            earSize: 1 + 0.195 * ear,
          },
          gazeX: tall ? 0.44 * Math.sin(t * 5) : 0.8,
          gazeY: tall ? 0.6 : (pys / h - 0.45) * 1.3,
        }}
      />
      <Spark
        x={px - size * 0.45}
        y={py - size * 0.36}
        size={83 * pop(t, 0.45)}
        angle={t * 24}
        color={milk}
      />
      <Spark
        x={px + size * 0.369}
        y={py - size * 0.25}
        size={55 * pop(t, 0.61)}
        angle={-t * 21}
        color={milk}
      />
      <Bloom
        x={px + size * 0.433}
        y={py + size * 0.273}
        size={132 * pop(t, 0.4)}
        angle={t * 17}
        core={lemon}
      />
      <Type
        name="Custom looks"
        x={tall ? w * 0.5 : w * 0.718}
        y={h * (tall ? 0.114 : 0.164)}
        rot={-3}
        size={tall ? 132 : 129}
        enter={pop(t, 0, 0.39)}
      >
        Make it yours.
      </Type>
      {["Coat", "Eyes", "Ears"].map((label, i) => (
        <div
          key={label}
          style={{
            position: "absolute",
            left: 0,
            top: swatchY + dy * i,
            width: w,
            scale: Math.max(0.001, pop(t, 0.09 + i * 0.08)),
            transformOrigin: swatchX + dx + "px center",
          }}
        >
          <div
            style={{
              ...center(swatchX - dx * 1.38, 0),
              fontSize: 81,
              fontWeight: 700,
              fontFamily: pen,
              rotate: "-4deg",
            }}
          >
            {label}
          </div>
          {choices[i].map((color, j) => {
            const selected = j === (tapped > i ? selection[i] : 0);
            return (
              <div
                key={color}
                style={{
                  ...center(swatchX + dx * j, 0),
                  width: 96,
                  height: 96,
                  display: "grid",
                  placeItems: "center",
                  borderRadius: 80,
                  border: "5px solid " + (selected ? ink : "transparent"),
                  scale: selected ? 1 + 0.16 * beat(t, times[i], 0.26) : 0.93,
                }}
              >
                <div
                  style={{
                    width: 73,
                    height: 73,
                    borderRadius: "50%",
                    background: color,
                    boxShadow: "inset 0 -5px 0 #10283a17",
                  }}
                />
                {selected ? (
                  <svg
                    style={center(48, 48)}
                    width="46"
                    height="46"
                    viewBox="0 0 48 48"
                  >
                    <path
                      d="M10 24L20 34 39 13"
                      stroke={
                        color === "#6854a6" || (j === 0 && i !== 1) ? milk : ink
                      }
                      strokeWidth={7}
                      strokeLinecap="round"
                      strokeLinejoin="round"
                      fill="none"
                    />
                  </svg>
                ) : null}
              </div>
            );
          })}
        </div>
      ))}
      <Type
        name="Style switch"
        x={swatchX - dx * 0.54}
        y={lastY}
        size={76}
        face={pen}
        rot={-3}
        tracking={-0.04}
        enter={pop(t, 0.33)}
      >
        Anime style
      </Type>
      <div
        style={{
          ...center(lastX, lastY),
          width: 179,
          height: 95,
          borderRadius: 74,
          scale: pop(t, 0.32),
          background: t > 3.5 ? ink : "#d7ded4",
        }}
      >
        <div
          style={{
            ...center(lerp(48, 131, switchOn), 47.5),
            width: 73,
            height: 73,
            borderRadius: "50%",
            background: t > 3.5 ? lemon : milk,
          }}
        />
      </div>
      <Burst
        x={px}
        y={py}
        age={age}
        r={size * 0.601}
        palette={[milk, melon, rose, lemon, sea]}
        count={14}
      />
      <Pointer x={pxs} y={pys} size={96} click={age} rotate={-8} />
    </Plate>
  );
}
