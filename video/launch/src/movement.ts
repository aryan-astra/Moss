import { createMotion, type Pose } from "getmoss/art/motion.js";
import { Easing, interpolate, useCurrentFrame, useVideoConfig } from "remotion";

export const TAU = Math.PI * 2;
export const FRONT = Math.PI / 2;
export const clamp = (x: number) => Math.min(1, Math.max(0, x));
export const lerp = (a: number, b: number, t: number) => a + (b - a) * t;
export const line = (t: number, a: number, b: number) =>
  clamp((t - a) / (b - a));
export const ease = (t: number, a: number, b: number) =>
  Easing.inOut(Easing.cubic)(line(t, a, b));
export const out = (t: number, a: number, b: number) =>
  Easing.out(Easing.cubic)(line(t, a, b));
export const pop = (t: number, a: number, duration = 0.38) =>
  Easing.out(Easing.back(1.6))(line(t, a, a + duration));
export const hop = (v: number) => 4 * clamp(v) * (1 - clamp(v));
export const beat = (t: number, at: number, d = 0.25) =>
  Math.sin(Math.PI * line(t, at, at + d));
export const keys = (t: number, stops: number[], values: number[]) =>
  interpolate(t, stops, values, {
    easing: Easing.inOut(Easing.cubic),
    extrapolateLeft: "clamp",
    extrapolateRight: "clamp",
  });
export const fraction = (n: number) => n - Math.floor(n);
export const noise = (i: number) =>
  fraction(Math.sin(i * 141.772 + 21) * 4455.714);
export const useStage = () => {
  const { width: w, height: h, fps } = useVideoConfig();
  const frame = useCurrentFrame();
  return { w, h, t: frame / fps, tall: h > w, frame, fps };
};

export type Act =
  | "idle"
  | "run"
  | "walk"
  | "jump"
  | "pat"
  | "wave"
  | "sleep"
  | "dance"
  | "roll"
  | "speak"
  | "dizzy"
  | "swat"
  | "drag"
  | "stretch"
  | "busy";
export type Performance = {
  age: number;
  act?: Act;
  angle?: number;
  phase?: number;
  reach?: [number, number];
  pose?: Partial<Pose>;
};

// Resample the published motion model from a known pose at every time. No
// dependence on wall clocks, frame order or which render worker drew last.
export function perform({
  age,
  act = "idle",
  angle = FRONT,
  phase,
  reach,
  pose,
}: Performance): Pose {
  const model = createMotion();
  const p = model.pose;
  const a = Math.max(0, age);
  if (act === "walk" || act === "run") {
    const run = act === "run";
    const stride = phase ?? (a * TAU) / (run ? 0.44 : 0.72);
    return {
      ...p,
      action: null,
      time: a,
      stride,
      strideDistance: run ? 48 : 24,
      facing: angle,
      sit: 0,
      travel: 1,
      sprint: +run,
      gazeX: Math.cos(angle),
      gazeY: 0.35 * Math.sin(angle),
      ...pose,
    };
  }
  const swat = act === "swat",
    drag = act === "drag";
  const side = drag ? 0 : (reach?.[0] ?? 1) >= 0 ? 1 : -1;
  const action = swat || drag || act === "stretch" ? null : act;
  if (swat || drag || act === "roll" || act === "jump") p.sit = 0;
  if (swat) model.swat(side);
  if (act === "dance")
    Object.assign(p, { facing: FRONT, travel: 1, sprint: 0.65 });
  const count = Math.max(1, Math.ceil(a * 120));
  const state = {
    action,
    age: 0,
    side,
    vx: 0,
    vy: 0,
    size: 80,
    speed: 1,
    dx: swat || drag ? ((reach?.[0] ?? 15) * 80 * 1.65) / 69 : 0,
    dy: swat || drag ? (((reach?.[1] ?? -10) + 20.7) * 80 * 1.65) / 69 : 0,
    pressed: drag,
    dragging: drag,
  };
  for (let i = 1; i <= count; i++) {
    state.age = (a * i) / count + (act === "stretch" ? 12 : 0);
    model.step(a / count, state);
  }
  p.facing = angle + (act === "dance" ? p.facing - FRONT : 0);
  if (!swat && !drag && act !== "busy") {
    p.gazeX = 0.7 * Math.cos(angle);
    p.gazeY = 0.25 * Math.sin(angle);
  }
  return Object.assign(p, pose);
}
