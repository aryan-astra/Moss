import {
  Bloom,
  Burst,
  Dots,
  Picture,
  Plate,
  Spark,
  Type,
  center,
  ink,
  lemon,
  milk,
  sea,
  rose,
} from "./Art";
import {
  beat,
  ease,
  FRONT,
  hop,
  lerp,
  line,
  out,
  pop,
  TAU,
  useStage,
} from "./movement";
import { Pet } from "./Pet";

function Android({ size }: { size: number }) {
  return (
    <svg
      viewBox="0 0 200 122"
      width={size}
      height={size * 0.61}
      style={center(0, -135)}
    >
      <path
        d="M56 49L34 10 M144 49L166 10"
        stroke={ink}
        strokeWidth="11"
        strokeLinecap="round"
      />
      <path
        d="M6 113 C11 1 189 1 194 113Z"
        fill="#70d380"
        stroke={ink}
        strokeWidth="8"
        strokeLinejoin="round"
      />
      <circle cx="58" cy="82" r="10" fill={ink} />
      <circle cx="142" cy="82" r="10" fill={ink} />
    </svg>
  );
}

function Tap({ t }: { t: number }) {
  const pulse = out(t, 0, 0.66);
  return (
    <div
      style={{
        ...center(450, 1320),
        width: 103,
        height: 103,
        background: "#ffffffa6",
        border: "6px solid white",
        borderRadius: "50%",
        scale: pop(t, -0.24, 0.26) * (1 - ease(t, 0.1, 0.42)),
      }}
    >
      <div
        style={{
          ...center(44, 44),
          width: 90 + 180 * pulse,
          height: 90 + 180 * pulse,
          opacity: 1 - pulse,
          border: "9px solid white",
          borderRadius: "50%",
        }}
      />
    </div>
  );
}

function OverApps() {
  const { t } = useStage();
  const turn = ease(t, 3.73, 4.79);
  const landscape = t >= 4.31;
  const travel = line(t, 1.94, 3.81);
  const across = line(t, 4.65, 5.86);
  const stroll = landscape ? across : travel;
  const x = landscape ? 1152 - 840 * across : 175 + 370 * Math.sin(travel * 3);
  const y = landscape
    ? 585 - 50 * Math.sin(across * Math.PI)
    : 994 + 178 * travel;
  const active = stroll > 0 && stroll < 1;
  const angle = landscape
    ? Math.PI - (FRONT + 0.16) * ease(t, 5.69, 6.01)
    : lerp(0.3, Math.PI - 0.28, ease(travel, 0.4, 0.64)) -
      (FRONT - 0.05) * ease(t, 3.55, 4.12);
  const distance = landscape
    ? across * 840
    : travel < 0.5236
      ? x - 175
      : 740 - (x - 175);
  const size = landscape ? 193 : 197;
  const h = landscape ? 720 : 1512,
    w = landscape ? 1512 : 720;
  return (
    <div
      style={{
        ...center(360, 756),
        width: w,
        height: h,
        overflow: "hidden",
        rotate: landscape ? "90deg" : "0deg",
        background: "#1a237e",
      }}
    >
      {landscape ? (
        <>
          <Picture file="android-final-clock.png" w={1512} h={720} />
          {/* Use the same Clock digits through the turn. Both captures came from the release test. */}
          <div
            style={{
              position: "absolute",
              left: 501,
              top: 241,
              width: 558,
              height: 168,
              overflow: "hidden",
            }}
          >
            <Picture
              file="android-final-after-swipe.png"
              w={720}
              h={1512}
              x={-80}
              y={-309}
            />
          </div>
          <div
            style={{
              position: "absolute",
              left: 146,
              top: 0,
              width: 88,
              height: 42,
              overflow: "hidden",
            }}
          >
            <Picture
              file="android-final-after-swipe.png"
              w={720}
              h={1512}
              x={-151}
              y={-47}
            />
          </div>
          <div
            style={{
              position: "absolute",
              left: 1044,
              top: 414,
              width: 231,
              height: 211,
              background: "#1a237e",
            }}
          />
        </>
      ) : (
        <>
          <Picture file="android-final-after-swipe.png" w={720} h={1512} />
          <div
            style={{
              position: "absolute",
              left: 305,
              top: 795,
              width: 211,
              height: 265,
              background: "#1a237e",
            }}
          />
        </>
      )}
      <Pet
        id="midnight"
        anime
        x={x}
        floor={y}
        size={size}
        quality={1.5}
        age={t > 5.83 ? t - 5.83 : t}
        act={active ? (landscape ? "run" : "walk") : t > 5.83 ? "wave" : "idle"}
        angle={angle}
        phase={(TAU * distance) / (size * (landscape ? 1.2 : 0.6))}
        pose={{
          time: t,
          look: { earColor: "#ef8296", earSize: 1.09 },
          tilt: 0.19 * Math.sin(turn * Math.PI) + 0.046 * Math.sin(t * 4),
          gazeY: -0.28 - (1 - turn) * 0.22,
          gazeX: Math.cos(angle),
        }}
      />
      <div
        style={{
          position: "absolute",
          inset: 0,
          background: "#1a237e",
          opacity: 0.9 * beat(t, 4.18, 0.26),
        }}
      />
    </div>
  );
}

export function Phone() {
  const { w, h, t, tall } = useStage();
  const arrive = pop(t, 0, 0.61),
    turn = ease(t, 3.73, 4.79);
  const next = ease(t, 1.57, 1.805),
    over = ease(t, 3.43, 3.7);
  const change = ease(t, 1.46, 2.05);
  const scale =
    lerp(tall ? 0.776 : 0.595, tall ? 0.603 : 0.694, turn) *
    (0.83 + 0.17 * arrive) *
    (1 + 0.068 * hop(line(t, 0.5, 1.65)) - 0.11 * hop(turn));
  const x = w * (tall ? 0.5 : 0.681) - turn * w * (tall ? 0 : 0.007);
  const y = h * (tall ? 0.585 : 0.5) + h * (1 - arrive) * 0.65;
  const textX = w * (tall ? 0.5 : 0.236) - turn * w * (tall ? 0 : 0.042);
  const textY = h * (tall ? 0.166 : 0.505);
  const angle =
    -6 * (1 - ease(t, 0.28, 0.99)) - 90 * turn - 3.6 * beat(t, 4.6, 0.58);
  return (
    <Plate color="#daefad">
      <Dots time={t} colors={[milk, sea]} count={34} />
      <Bloom
        x={w * 0.039}
        y={h * 0.923}
        size={339}
        angle={7 * t}
        color="#fffcce"
        core={lemon}
      />
      <Bloom
        x={w * 0.993}
        y={h * 0.13}
        size={284}
        angle={-8 * t}
        color="#fffcce"
        core={rose}
      />
      <Spark
        x={w * (tall ? 0.091 : 0.45)}
        y={h * (tall ? 0.34 : 0.194)}
        color={milk}
        size={91}
        angle={t * 22}
      />
      {t < 2.1 ? (
        <div
          style={{ ...center(textX, textY + 9), scale: arrive * (1 - next) }}
        >
          <Android size={168} />
          <Type name="Android" x={0} y={35} size={tall ? 165 : 161}>
            Android
          </Type>
        </div>
      ) : null}
      {t > 1.69 && t < 4 ? (
        <Type
          name="The floating pet"
          x={textX}
          y={textY}
          rot={-4}
          size={tall ? 132 : 140}
          fill={ink}
          stroke={milk}
          lift="#22461825"
          enter={pop(t, 1.79, 0.48) * (1 - over)}
        >
          {"Floats over\nother apps."}
        </Type>
      ) : null}
      {t > 3.55 ? (
        <Type
          name="Orientation"
          x={textX}
          y={textY}
          size={tall ? 148 : 136}
          stroke={milk}
          lift="#22461825"
          rot={-4}
          enter={pop(t, 3.7, 0.43)}
        >
          {"Turns\nwith you."}
        </Type>
      ) : null}
      <div
        style={{
          ...center(x, y),
          width: 764,
          height: 1556,
          borderRadius: 93,
          background: "#141721",
          border: "6px solid #414d5d",
          boxShadow:
            "inset 0 0 0 5px #6e7783,0 10px 0 #262933,0 42px 70px #344b3049",
          scale,
          rotate: angle + "deg",
        }}
      >
        <div
          style={{
            position: "absolute",
            right: -10,
            top: 352,
            width: 11,
            height: 123,
            borderRadius: 6,
            background: "#353943",
          }}
        />
        <div
          style={{
            position: "absolute",
            right: -10,
            top: 512,
            width: 11,
            height: 212,
            borderRadius: 6,
            background: "#353943",
          }}
        />
        <div
          style={{
            ...center(376, 772),
            width: 720,
            height: 1512,
            borderRadius: 70,
            overflow: "hidden",
            background: ink,
          }}
        >
          {t > 1.32 ? <OverApps /> : null}
          {change < 1 ? (
            <div
              style={{
                position: "absolute",
                inset: 0,
                overflow: "hidden",
                borderRadius: change * 80,
                scale: 1 - 0.24 * change,
                translate: "0px " + -1590 * change + "px",
              }}
            >
              <Picture file="android-gpu-warm.png" w={720} h={1512} />
              <Tap t={t - 1.05} />
            </div>
          ) : null}
          <div
            style={{
              ...center(360, 31),
              width: 28,
              height: 28,
              borderRadius: 40,
              background: "#0f1019",
              boxShadow: "inset 2px 2px 4px #4f4c5a",
            }}
          />
        </div>
      </div>
      <Burst
        age={t - 4.76}
        x={x}
        y={y}
        count={15}
        r={tall ? 515 : 493}
        palette={[milk, rose, lemon, ink]}
      />
      <div
        style={{
          position: "absolute",
          background: ink,
          left: 0,
          top: h * (1 - ease(t, 6.24, 6.5)),
          height: h,
          width: w,
        }}
      />
    </Plate>
  );
}
