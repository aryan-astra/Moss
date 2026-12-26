import {
  Brand,
  Heart,
  Paper,
  Plate,
  Pointer,
  Spark,
  Type,
  lemon,
  melon,
  milk,
  sans,
} from "./Art";
import { Meadow } from "./Finale";
import { Pet } from "./Pet";
import { FRONT, useStage } from "./movement";

export function Cover() {
  const { w, h, tall } = useStage();
  const hx = w * 0.49,
    hy = h * (tall ? 0.554 : 0.694);
  return (
    <Plate color={lemon}>
      <Meadow cover />
      <Brand
        x={w * 0.5}
        y={h * (tall ? 0.313 : 0.283)}
        size={tall ? 339 : 355}
        age={2.16}
      />
      <Type
        name="Cover line"
        face={sans}
        size={tall ? 70 : 68}
        x={w * 0.5}
        y={h * (tall ? 0.445 : 0.509)}
        weight={803}
        tracking={-0.047}
      >
        A pet for your cursor.
      </Type>
      <svg width={w} height={h} style={{ position: "absolute", inset: 0 }}>
        <path
          d={
            tall
              ? "M253 963q75-50 134-3c75 61-30 80-22 23 6-41 99-25 155 66"
              : "M600 828q92-115 166-42c66 67-72 87-41 0q25-74 186-45"
          }
          stroke={milk}
          strokeWidth={tall ? 9 : 10}
          strokeLinecap="round"
          strokeDasharray="4 23"
          fill="none"
        />
      </svg>
      <Pet
        id="midnight"
        x={w * (tall ? 0.266 : 0.194)}
        floor={h * (tall ? 0.837 : 0.896)}
        size={tall ? 445 : 587}
        age={0.56}
        act="wave"
        angle={FRONT - 0.224}
        lean={3.4}
        pose={{ gazeX: 0.64, gazeY: -0.27 }}
      />
      <Pet
        id="inky"
        x={w * (tall ? 0.76 : 0.82)}
        floor={h * (tall ? 0.845 : 0.899)}
        size={tall ? 432 : 566}
        age={0.52}
        act="dance"
        angle={FRONT + 0.35}
        lean={-5.2}
        pose={{ gazeX: -0.79, gazeY: -0.16 }}
      />
      <Heart x={hx} y={hy} size={tall ? 170 : 193} rot={-11} fill={melon} />
      <Pointer x={hx + 23} y={hy + 32} size={tall ? 98 : 120} rotate={-3} />
      <Spark x={hx + 118} y={hy - 62} color={milk} angle={12} size={61} />
      <Spark x={hx - 105} y={hy + 80} color={milk} angle={-7} size={45} />
      <Paper />
    </Plate>
  );
}
