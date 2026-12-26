import {
  Bloom,
  Burst,
  Picture,
  Plate,
  Pointer,
  Type,
  center,
  ink,
  milk,
  sans,
} from "./Art";
import { Pet } from "./Pet";
import { ease, keys, pop, useStage } from "./movement";

function Playground({ mobile }: { mobile: boolean }) {
  const { t } = useStage();
  const w = mobile ? 390 : 1200,
    h = mobile ? 844 : 630,
    head = mobile ? 52 : 58;
  const wave = t >= 0.91 && t < 2.37;
  const jumping = t > 2.52 && t < 3.1;
  const width = mobile ? 844 * 1.1 : w;
  const size = mobile ? 130 : 171;
  const crop = mobile
    ? "inset(340px 160px 233px 57px)"
    : "inset(240px 510px 109px 454px)";
  const cx = keys(
    t,
    [0.1, 0.82, 1.08, 1.7, 2.39, 2.75, 3.54],
    mobile
      ? [372, 108, 108, 195, 168, 168, 356]
      : [1002, 437, 437, 681, 548, 548, 974],
  );
  const cy = keys(
    t,
    [0.1, 0.82, 1.08, 1.7, 2.39, 2.75, 3.54],
    mobile
      ? [660, 300, 300, 391, 300, 300, 667]
      : [490, 210, 210, 301, 210, 210, 460],
  );
  return (
    <div
      style={{
        position: "relative",
        width: w,
        height: h + head,
        borderRadius: mobile ? 25 : 30,
        overflow: "hidden",
        background: milk,
        boxShadow: "0 13px 0 #6f35482f, 0 32px 49px #7e233522",
      }}
    >
      <div
        style={{
          height: head,
          display: "flex",
          gap: 11,
          alignItems: "center",
          justifyContent: "center",
          fontFamily: sans,
          fontSize: mobile ? 20 : 26,
          fontWeight: 780,
          color: ink,
        }}
      >
        <svg
          width="20"
          height="24"
          viewBox="0 0 20 24"
          fill="none"
          stroke={ink}
          strokeWidth={2.8}
        >
          <path d="M5 10V7a5 5 0 0 1 10 0v3" />
          <rect x="2" y="10" width="16" height="12" rx="3" />
        </svg>
        getmoss.pages.dev
        {mobile ? null : (
          <div
            style={{
              position: "absolute",
              left: 26,
              top: 20,
              display: "flex",
              gap: 10,
            }}
          >
            {["#ff8375", "#ffcd48", "#83c18a"].map((color) => (
              <div
                key={color}
                style={{
                  background: color,
                  borderRadius: "50%",
                  width: 17,
                  height: 17,
                }}
              />
            ))}
          </div>
        )}
      </div>
      <div
        style={{
          position: "absolute",
          top: head,
          left: 0,
          width: w,
          height: h,
          overflow: "hidden",
        }}
      >
        <Picture
          file={mobile ? "website-mobile.png" : "website-midnight.png"}
          w={w}
          h={h}
        />
        <div style={{ position: "absolute", inset: 0, clipPath: crop }}>
          <Picture file="summer.webp" w={width} h={h} x={(w - width) * 0.67} />
        </div>
        <Pet
          id="midnight"
          x={w / 2}
          floor={mobile ? 590 : 489}
          size={size}
          quality={2.2}
          act={wave ? "wave" : jumping ? "jump" : "idle"}
          age={wave ? t - 0.91 : jumping ? t - 2.52 : t}
          pose={{ time: t, gazeX: ((cx - w / 2) / w) * 2, gazeY: -0.4 }}
        />
        <Burst
          x={w / 2}
          y={mobile ? 522 : 409}
          r={size * 0.98}
          age={t - 2.63}
          count={9}
        />
        <Pointer
          x={cx}
          y={cy}
          size={mobile ? 42 : 53}
          click={t - (t < 1.98 ? 0.91 : 2.52)}
        />
      </div>
    </div>
  );
}

export function Online() {
  const { w, h, tall, t } = useStage();
  const s = tall ? 1.52 : 1.157;
  const z = ease(t, 3.39, 4);
  return (
    <Plate color="#ffa6ad">
      <Bloom x={w * 0.075} y={h * 0.61} size={344} angle={-t * 14} />
      <Bloom x={w * 0.91} y={h * 0.248} size={275} angle={t * 14} />
      <Type
        name="Web playground"
        x={w * 0.5}
        y={h * (tall ? 0.121 : 0.106)}
        size={tall ? 121 : 127}
        rot={-2}
        fill={ink}
        stroke={milk}
        enter={pop(t, 0.02, 0.35)}
      >
        Play online.
      </Type>
      <div
        style={{
          ...center(w / 2, h * (tall ? 0.568 : 0.583) - z * h * 0.07),
          scale: s * (1 + z * 0.41) * (0.7 + 0.3 * pop(t, 0, 0.58)),
          rotate: (1 - ease(t, 0, 0.53)) * 5 + "deg",
        }}
      >
        <Playground mobile={tall} />
      </div>
    </Plate>
  );
}
