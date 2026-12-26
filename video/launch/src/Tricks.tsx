import {
  Bloom,
  Burst,
  Plate,
  Spark,
  Type,
  ink,
  lemon,
  milk,
  rose,
  sea,
} from "./Art";
import { Pet } from "./Pet";
import { beat, ease, FRONT, lerp, pop, useStage } from "./movement";

function Panel({
  index,
  start,
  span,
}: {
  index: number;
  start: number;
  span: number;
}) {
  const { w, h, t, tall } = useStage();
  const width = tall ? w : span,
    height = tall ? span : h;
  const local = t - index * 1.5;
  const split = tall ? ease(t, 1.24, 1.73) : 1 - ease(t, 1.24, 1.73);
  const stack = index === 0 ? 1 - split : tall ? 0 : 1;
  const x = width * lerp(0.693, 0.5, stack);
  const floor = height * lerp(0.836, 0.849, stack);
  const size = Math.min(
    width * (tall ? 0.411 + 0.178 * stack : 0.572),
    height * lerp(0.508, 0.391, stack),
  );
  const tx = width * lerp(0.237, 0.5, stack),
    ty = height * lerp(0.46, 0.213, stack);
  const age = local - Math.floor(local / 1.5) * 1.5;
  const jump = index === 0 && age > 0.23 && age < 0.81;
  const rolling = index === 1 && local > 0.24 && local < 0.89;
  const dir = index === 0 ? FRONT + 0.214 : FRONT - 0.22;
  const lift = age - 0.23;
  const label = ["Hop!", "Roll!", "Nap."][index];
  const left = tall ? 0 : start,
    top = tall ? start : 0;
  const night = index === 2;
  const twinkle = 13 * Math.sin(t * 3);
  if (span < 1) return null;
  return (
    <div
      style={{
        position: "absolute",
        left,
        top,
        width,
        height,
        overflow: "hidden",
        background: [sea, "#ffba77", "#524777"][index],
      }}
    >
      <svg
        width={width}
        height={height}
        style={{ position: "absolute", inset: 0 }}
      >
        <path
          d={
            "M0 " +
            height * 0.782 +
            " Q" +
            width * 0.38 +
            " " +
            height * 0.914 +
            " " +
            width +
            " " +
            height * 0.736 +
            " V" +
            height +
            "H0Z"
          }
          fill={["#68caa9", "#f58d5d", "#38315f"][index]}
        />
        <path
          d={
            "M0 " +
            height * 0.9 +
            " Q" +
            width * 0.63 +
            " " +
            height * 0.778 +
            " " +
            width +
            " " +
            height * 0.937 +
            " V" +
            height +
            "H0Z"
          }
          fill={["#b2f0bd", "#ffdc89", "#7365a1"][index]}
        />
      </svg>
      {index === 0 ? (
        <>
          <Bloom
            size={101}
            x={width * 0.087}
            y={height * 0.875}
            angle={t * 39}
          />
          <Bloom
            size={88}
            x={width * 0.956}
            y={height * 0.816}
            angle={-t * 21}
            color={rose}
          />
        </>
      ) : null}
      {night ? (
        <svg
          width={96}
          height={104}
          viewBox="0 0 123 131"
          style={{
            position: "absolute",
            left: width * (tall ? 0.678 : 0.777),
            top: height * (tall ? 0.12 : 0.061),
          }}
        >
          <path d="M69 7A53 53 0 1 0 113 73Q36 86 69 7Z" fill={lemon} />
        </svg>
      ) : null}
      <Spark
        x={width * 0.137}
        y={height * 0.339}
        size={49 + twinkle}
        angle={t * 14}
      />
      <Spark
        x={width * 0.882}
        y={height * 0.493}
        size={53 - twinkle}
        angle={t * -21}
        color={night ? lemon : milk}
      />
      <Type
        name="Trick"
        x={tx}
        y={ty}
        size={Math.min(
          width * lerp(0.265, 0.39, stack),
          height * lerp(0.257, 0.182, stack),
        )}
        rot={index === 1 ? 6 : -6}
        stroke={night ? undefined : milk}
        fill={night ? milk : ink}
        enter={pop(local, 0.01, 0.35) * (1 + 0.074 * beat(local, 0.4, 0.31))}
      >
        {label}
      </Type>
      <Pet
        id={["clover", "ducky", "ember"][index]}
        x={
          x + (index === 1 ? size * 0.16 * (ease(local, 0.24, 0.88) - 0.6) : 0)
        }
        floor={floor}
        size={size}
        angle={dir}
        zoom={pop(local, -0.06, 0.4)}
        act={
          jump
            ? "jump"
            : rolling
              ? "roll"
              : night
                ? "sleep"
                : index === 1 && local > 1.7
                  ? "wave"
                  : "idle"
        }
        age={jump ? lift : rolling ? local - 0.24 : local}
        pose={{ time: t }}
      />
      {!night ? (
        <Burst
          age={local - (index === 0 ? 0.68 : 0.87)}
          x={x}
          y={floor}
          r={size * 0.69}
          count={9}
        />
      ) : null}
    </div>
  );
}

export function Tricks() {
  const { w, h, t, tall } = useStage();
  const total = tall ? h : w,
    third = ease(t, 2.77, 3.21),
    second = ease(t, 1.275, 1.73);
  const first = total * (1 - second * 0.5 - third / 6);
  const next = total * (second * 0.5 - third / 6);
  return (
    <Plate color={milk}>
      <Panel index={0} start={0} span={first + 1} />
      <Panel index={1} start={first} span={next + 1} />
      <Panel index={2} start={first + next} span={(total * third) / 3 + 1} />
      <div
        style={{
          position: "absolute",
          width: tall ? w : 9,
          height: tall ? 9 : h,
          left: tall ? 0 : first - 4,
          top: tall ? first - 4 : 0,
          background: milk,
        }}
      />
      <div
        style={{
          position: "absolute",
          width: tall ? w : 9,
          height: tall ? 9 : h,
          left: tall ? 0 : first + next - 4,
          top: tall ? first + next - 4 : 0,
          background: milk,
        }}
      />
    </Plate>
  );
}
