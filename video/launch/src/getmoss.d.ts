declare module "getmoss/art/motion.js" {
  export type Look = {
    coatColor?: string;
    eyeColor?: string;
    earColor?: string;
    eyeSize?: number;
    earSize?: number;
  };
  export type Pose = {
    action: string | null;
    look?: Look;
    time: number;
    facing: number;
    stride: number;
    strideDistance: number;
    travel: number;
    sprint: number;
    jump: number;
    blink: number;
    spin: number;
    squash: number;
    gazeX: number;
    gazeY: number;
    paw: number;
    sit: number;
    tilt: number;
    side: number;
    attack: number;
    aimX: number;
    aimY: number;
    purr: number;
    sleep: number;
    lift: number;
    turn: number;
  };
  export function createMotion(): {
    pose: Pose;
    reset: () => void;
    swat: (side: number) => void;
    step: (
      dt: number,
      state: {
        action: string | null;
        age: number;
        dx: number;
        dy: number;
        side: number;
        vx: number;
        vy: number;
        speed: number;
        size: number;
        pressed?: boolean;
        dragging?: boolean;
        distance?: number;
      },
    ) => void;
  };
}

declare module "getmoss/art/paint.js" {
  export function createPainter(
    canvas: HTMLCanvasElement,
    head?: { x: number; y: number; radius: number },
  ): (
    pet: string,
    pose: import("getmoss/art/motion.js").Pose,
    variant: "original" | "anime",
    rise?: number,
  ) => void;
}

declare module "getmoss/art/companions.js" {
  export const petNames: readonly string[];
  export function drawCompanion(
    context: CanvasRenderingContext2D,
    pose: import("getmoss/art/motion.js").Pose,
    pet: string,
    variant: "original" | "anime",
  ): void;
}
