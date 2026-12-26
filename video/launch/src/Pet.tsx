import { useLayoutEffect, useRef } from "react";
import { createPainter } from "getmoss/art/paint.js";
import { drawCompanion } from "getmoss/art/companions.js";
import { perform, type Performance, useStage } from "./movement";
import { headphones } from "./listen";

type Art = Performance & { id: string; anime?: boolean };
type PetProps = Art & {
  x: number;
  floor: number;
  size: number;
  zoom?: number;
  lean?: number;
  quality?: number;
  opacity?: number;
  listening?: number;
  level?: number;
};

// Size is the projected height of a forty-unit resident. The published
// painter pads its canvas for tails, fingertips, purr hearts and shadows.
export function Pet({
  id,
  x,
  floor,
  size,
  anime = false,
  lean = 0,
  quality = 1,
  opacity = 1,
  zoom = 1,
  listening = 0,
  level = 0,
  ...choreography
}: PetProps) {
  const el = useRef<HTMLCanvasElement>(null);
  const paint = useRef<ReturnType<typeof createPainter> | null>(null);
  const head = useRef({ x: 0, y: 0, radius: 0 });
  const p = perform(choreography);
  const rise = (p.jump * 0.4 * 69) / 1.65;
  const side = (size * 69) / 40;
  const backing = Math.min(2048, Math.max(64, Math.round(side * quality)));
  const height = rise > 0 ? Math.ceil(backing * 1.2) : backing;
  useLayoutEffect(() => {
    const renderer =
      paint.current ??
      (paint.current = createPainter(el.current!, head.current));
    renderer(id, p, anime ? "anime" : "original", rise);
    if (listening > 0 && head.current.radius)
      headphones(
        el.current!.getContext("2d")!,
        head.current,
        p.facing,
        level,
        listening,
      );
  });
  return (
    <canvas
      ref={el}
      width={backing}
      height={height}
      style={{
        position: "absolute",
        left: x - side / 2,
        top: floor - side * (0.8 + rise / 69),
        width: side,
        height: (side * height) / backing,
        transformOrigin: "50% 80%",
        scale: zoom,
        rotate: lean + "deg",
        opacity,
        pointerEvents: "none",
      }}
    />
  );
}

// The opening travels from an extreme close-up of the eyes to a full
// silhouette. Draw only the visible crop, at native composition resolution.
export function Portrait({
  id,
  x,
  floor,
  size,
  anime = false,
  ...choreography
}: Omit<PetProps, "lean" | "quality" | "opacity" | "zoom">) {
  const { w, h } = useStage();
  const el = useRef<HTMLCanvasElement>(null);
  useLayoutEffect(() => {
    const ctx = el.current!.getContext("2d")!;
    ctx.resetTransform();
    ctx.clearRect(0, 0, w, h);
    ctx.save();
    ctx.translate(x, floor);
    ctx.scale(size / 40, size / 40);
    drawCompanion(ctx, perform(choreography), id, anime ? "anime" : "original");
    ctx.restore();
  });
  return (
    <canvas
      ref={el}
      width={w}
      height={h}
      style={{ position: "absolute", inset: 0 }}
    />
  );
}
