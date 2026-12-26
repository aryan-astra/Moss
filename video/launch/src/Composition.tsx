import { AbsoluteFill, Track, Sequence } from "remotion";
import { Paper, ink, milk } from "./Art";
import { Hello, Iris } from "./Hello";

export const Launch = () => (
  <AbsoluteFill style={{ background: ink, overflow: "hidden" }}>
    <Track name="Moss in a minute">
      <Sequence name="Golden eyes" durationInFrames={390}>
        <Hello />
      </Sequence>
    </Track>
    <Iris at={6.27} duration={0.46} color={milk} />
    <Paper />
  </AbsoluteFill>
);
