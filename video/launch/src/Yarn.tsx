import { useId } from "react";
import { center } from "./Art";

// Extend the app's winding pattern into vector paths for the macro shot.
export function Yarn({
  x,
  y,
  r,
  spin = 0,
  tailAngle = 0,
}: {
  x: number;
  y: number;
  r: number;
  spin?: number;
  tailAngle?: number;
}) {
  const id = useId().replaceAll(":", "");
  const weft = [
    ...Array.from(
      { length: 13 },
      (_, i) => "M-8 " + (i * 10 + 5) + "c26 -30 77 -27 116 3",
    ),
    ...Array.from(
      { length: 6 },
      (_, i) => "M" + (44 + i * 10) + " -8 c-15 31 -2 51 -56 93",
    ),
    ...Array.from(
      { length: 4 },
      (_, i) => "M-8 " + (23 + i * 12) + " c44 3 43 57 113 51",
    ),
  ];
  const tail = "M42 77 C-6 136 -23 60 -54 87 S-101 104 -129 91";
  return (
    <svg
      viewBox="0 0 100 100"
      width={r * 2}
      height={r * 2}
      style={{ ...center(x, y), overflow: "visible" }}
    >
      <defs>
        <clipPath id={"ball" + id}>
          <circle cx="50" cy="50" r="49" />
        </clipPath>
        <radialGradient id={"shine" + id} cx=".32" cy=".26" r=".78">
          <stop offset="0" stopColor="#fff0c9" stopOpacity={0.57} />
          <stop offset=".5" stopColor="#ff9c8a" stopOpacity={0} />
          <stop offset=".91" stopColor="#8b163e" stopOpacity={0.45} />
          <stop offset="1" stopColor="#ff908a" stopOpacity={0.77} />
        </radialGradient>
      </defs>
      <g
        strokeLinecap="round"
        fill="none"
        transform={"rotate(" + tailAngle + " 50 50)"}
      >
        <path d={tail} stroke="#ac3252" strokeWidth={8} />
        <path d={tail} stroke="#ff8999" strokeWidth={4.5} />
      </g>
      <g clipPath={"url(#ball" + id + ")"}>
        <circle r={50} cx={50} cy={50} fill="#b93a5b" />
        <g transform={"rotate(" + spin + " 50 50)"} fill="none">
          {weft.map((d, i) => (
            <g key={i}>
              <path d={d} stroke="#9b3157" strokeWidth="12" />
              <path d={d} stroke="#ff7586" strokeWidth="9" />
              <path
                d={d}
                transform="translate(-1.6 -1.6)"
                stroke="#ffb19d"
                strokeWidth="2.8"
              />
              <path
                d={d}
                transform="translate(-1.6 -1.6)"
                strokeDasharray="2 5"
                stroke="#fff0bd"
                strokeWidth="1.3"
              />
            </g>
          ))}
        </g>
      </g>
      <circle
        r="49"
        cx="50"
        cy="50"
        fill={"url(#shine" + id + ")"}
        stroke="#ab3751"
        strokeWidth={2.5}
      />
    </svg>
  );
}
