import { Composition } from "remotion";
import { Launch } from "./Composition";

export const RemotionRoot = () => (
  <>
    <Composition
      id="Moss"
      component={Launch}
      width={1920}
      height={1080}
      durationInFrames={3600}
      fps={60}
    />
    <Composition
      id="Moss-Social"
      component={Launch}
      width={1080}
      height={1920}
      durationInFrames={3600}
      fps={60}
    />
  </>
);
