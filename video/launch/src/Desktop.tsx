import { AbsoluteFill } from "remotion";
import {
  Bloom,
  Burst,
  Dots,
  Picture,
  Plate,
  Pointer,
  Spark,
  Type,
  center,
  ink,
  iris,
  lemon,
  melon,
  milk,
  round,
  sans,
} from "./Art";
import { Pet } from "./Pet";
import {
  beat,
  ease,
  FRONT,
  keys,
  lerp,
  line,
  pop,
  TAU,
  useStage,
} from "./movement";

function WindowsMark({ x, y, s }: { x: number; y: number; s: number }) {
  return (
    <svg viewBox="0 0 100 100" width={s} height={s} style={center(x, y)}>
      <path
        fill="#1264ca"
        d="M1 1h46v46H1z M53 1h46v46H53z M1 53h46v46H1z M53 53h46v46H53z"
      />
    </svg>
  );
}

function Studio() {
  const { t, tall, w, h } = useStage();
  const move = ease(t, 1.96, 2.41);
  const scale =
    (tall ? 0.868 : 1.02) * (0.87 + 0.13 * pop(t, 0, 0.54)) * (1 - move * 0.89);
  const x = w * (tall ? 0.5 : 0.68) + w * 0.19 * (1 - pop(t, 0, 0.58));
  const y = h * (tall ? 0.57 : 0.51) + h * 0.96 * move;
  const click = t > 0.88;
  const cx = keys(
    t,
    [0.06, 0.74, 1.06, 1.75, 2.02, 2.33],
    [1200, 667, 667, 357, 357, 1350],
  );
  const cy = keys(
    t,
    [0.06, 0.74, 1.06, 1.75, 2.02, 2.33],
    [536, 115, 115, 555, 555, 829],
  );
  return (
    <>
      <div
        style={{
          ...center(x, y),
          width: 1098,
          height: 798,
          scale,
          borderRadius: 22,
          overflow: "hidden",
          background: "#fcfcf5",
          boxShadow:
            "0 27px 55px #27397047, 0 5px 0 #808ab9,0 0 0 2px #4d6b8980",
        }}
      >
        <div
          style={{
            height: 48,
            display: "flex",
            alignItems: "center",
            gap: 16,
            paddingLeft: 60,
            font: "500 22px " + sans,
            color: "#203c40",
            background: "#edf4fd",
          }}
        >
          <Picture file="logo.png" w={34} h={34} x={14} y={8} />
          Moss · Companion studio
          <svg width="160" height="44" style={{ marginLeft: "auto" }}>
            <path
              stroke="#23455a"
              d="M14 23h18M71 15H87V31H71ZM125 15L141 31M141 15L125 31"
              strokeWidth="2"
              fill="none"
            />
          </svg>
        </div>
        <div
          style={{
            position: "absolute",
            left: 0,
            top: 48,
            width: 1098,
            height: 750,
            overflow: "hidden",
          }}
        >
          <div
            style={{ position: "absolute", inset: 0, opacity: click ? 0 : 1 }}
          >
            <Picture file="Companions.png" w={1118} h={797} x={-10} y={-38} />
          </div>
          <div
            style={{ position: "absolute", inset: 0, opacity: click ? 1 : 0 }}
          >
            <Picture file="Play.png" w={1118} h={797} x={-10} y={-38} />
          </div>
        </div>
      </div>
      <Pointer
        x={x + (cx - 559) * scale}
        y={y + (cy - 389) * scale}
        size={86}
        click={t - (t < 1.38 ? 0.88 : 1.93)}
      />
    </>
  );
}

function Vinyl() {
  const { t, tall, h, w } = useStage();
  const bx = w * (tall ? 0.5 : 0.695),
    by = h * (tall ? 0.734 : 0.757);
  const s = tall ? 0.99 : 1;
  const local = t - 2.12;
  const play = ease(t, 2.6, 2.79);
  const kick = Math.pow((Math.cos((t - 0.5) * TAU * 2) + 1) / 2, 3);
  const slide = pop(t, 2.04, 0.495);
  const floor = by - 124;
  const petX =
    bx -
    (tall ? 336 : 530) * (1 - ease(t, 2.18, 2.93)) +
    15 * Math.cos(t * TAU);
  const active = t > 2.88;
  const size = tall ? 569 : 481;
  return (
    <>
      <div
        style={{
          ...center(bx, by),
          width: 912,
          height: 244,
          background: ink,
          borderRadius: 46,
          boxShadow: "0 20px 0 #10605730",
          scale: s * slide,
        }}
      >
        <div
          style={{
            ...center(131, 122),
            width: 174,
            height: 174,
            borderRadius: "50%",
            background:
              "repeating-radial-gradient(#28454a 0 2px,#172633 3px 7px)",
            rotate: t * 130 + "deg",
            border: "3px solid #66807e",
          }}
        >
          <Bloom x={86} y={86} size={106} color={melon} core={lemon} />
          <div
            style={{
              ...center(87, 87),
              width: 13,
              height: 13,
              borderRadius: 10,
              background: ink,
            }}
          />
        </div>
        <div
          style={{
            position: "absolute",
            left: 253,
            top: 45,
            fontFamily: round,
            fontWeight: 575,
            color: milk,
            fontSize: 58,
            letterSpacing: "-1.7px",
          }}
        >
          Meadow Groove
        </div>
        <div
          style={{
            position: "absolute",
            left: 254,
            top: 140,
            display: "flex",
            alignItems: "center",
            gap: 6,
            height: 47,
          }}
        >
          {Array.from({ length: 32 }, (_, i) => (
            <div
              key={i}
              style={{
                width: 8,
                height:
                  10 +
                  play * (15 + 18 * Math.cos(t * 9 + i * 0.65) + 15 * kick),
                borderRadius: 8,
                background: i < 8 + 7 * local ? lemon : "#63847b",
              }}
            />
          ))}
        </div>
        <svg width={112} height={112} style={center(804, 122)}>
          <circle cx={56} cy={56} r={55} fill={milk} />
          <path
            fill={ink}
            d={
              play > 0.6
                ? "M36 33H51V80H36ZM62 33H77V80H62Z"
                : "M42 29L82 56L42 83Z"
            }
          />
        </svg>
      </div>
      <Pet
        id="midnight"
        age={active ? t - 2.88 : Math.max(0, t - 2.3)}
        act={active ? "idle" : "jump"}
        size={size}
        x={petX}
        zoom={pop(t, 2.15, 0.55)}
        floor={floor + 340 * (1 - ease(t, 2.14, 2.83)) - 10 * kick}
        angle={FRONT - 0.57 * (1 - play) - 0.045 * Math.cos(t * 8)}
        listening={pop(t, 2.63, 0.36)}
        level={kick}
        pose={{
          tilt: 0.16 * Math.sin(TAU * t),
          time: t,
          squash: 0.045 * kick,
          gazeY: 0.36,
          blink: Math.max(beat(t, 3.68, 0.17), beat(t, 4.67, 0.14)),
        }}
      />
      <Burst
        age={t - 2.68}
        x={bx}
        y={floor - size * 0.6}
        r={size * 0.71}
        count={12}
        palette={[milk, lemon, melon]}
      />
      {[-1, 1].map((sign, i) => {
        const u = (t * 0.69 + i * 0.5) % 1;
        return (
          <svg
            key={i}
            viewBox="0 0 100 100"
            width={101}
            height={101}
            style={{
              ...center(
                bx + sign * (223 + 130 * u),
                floor - size * (0.39 + 0.52 * u),
              ),
              scale: pop(t, 2.76, 0.39),
              opacity: Math.sin(u * Math.PI),
              rotate: sign * 22 + "deg",
            }}
          >
            <path
              d="M22 70V22L77 10V64M22 36L77 24"
              stroke={ink}
              strokeLinecap="round"
              strokeLinejoin="round"
              strokeWidth="7"
              fill={lemon}
            />
            <ellipse
              cx={11}
              cy={73}
              rx={14}
              ry={11}
              fill={melon}
              stroke={ink}
              strokeWidth={7}
            />
            <ellipse
              cx={66}
              cy={65}
              rx={14}
              ry={11}
              fill={melon}
              stroke={ink}
              strokeWidth={7}
            />
          </svg>
        );
      })}
      {t < 3.26 ? (
        <Pointer
          x={bx + 348 + w * 0.45 * (1 - ease(t, 2, 2.55) + ease(t, 2.76, 3.22))}
          y={by + h * 0.23 * (1 - ease(t, 2, 2.55))}
          size={88}
          click={t - 2.66}
        />
      ) : null}
    </>
  );
}

export function Desktop() {
  const { w, h, t, tall } = useStage();
  const x = w * (tall ? 0.5 : 0.211),
    y = h * (tall ? 0.201 : 0.5);
  const next = ease(t, 1.86, 2.22);
  return (
    <Plate color="linear-gradient(150deg,#c7ebfd 0%,#adcffa 53%,#bfbafa 100%)">
      <AbsoluteFill
        style={{
          background:
            "radial-gradient(ellipse at 65% 50%,#dfd6ff," + iris + ")",
          opacity: next,
        }}
      />
      <Dots time={t} colors={[milk, milk, lemon]} />
      <Bloom x={0} y={h * 0.92} size={355} color="#ffffff53" angle={t * 14} />
      <Spark
        x={w * 0.914}
        y={h * 0.094}
        size={111}
        color={milk}
        angle={t * 22}
      />
      <div style={{ ...center(x, y), scale: pop(t, 0.06, 0.4) * (1 - next) }}>
        <WindowsMark x={0} y={tall ? -128 : -134} s={144} />
        <Type
          name="Windows"
          x={0}
          y={47}
          size={tall ? 166 : 141}
          tracking={-0.048}
        >
          Windows
        </Type>
      </div>
      {t >= 1.92 ? (
        <Type
          name="Windows music"
          x={x}
          y={y}
          size={tall ? 164 : 157}
          stroke={milk}
          lift="#20203b2d"
          rot={-5}
          enter={pop(t, tall ? 2.02 : 2.44, 0.49)}
        >
          {"Listen\ntogether."}
        </Type>
      ) : null}
      {t >= 2 ? <Vinyl /> : null}
      {t < 2.4 ? <Studio /> : null}
      <div
        style={{
          ...center(w / 2, h / 2),
          width: lerp(0, Math.max(w, h) * 1.25, line(t, 4.77, 5)),
          aspectRatio: 1,
          borderRadius: "50%",
          background: "#daefad",
        }}
      />
    </Plate>
  );
}
