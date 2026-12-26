import { Tricks } from "./Tricks";
import { Dance, End } from "./Finale";
import { Install } from "./Install";
import { Online } from "./Online";
import { Phone } from "./Phone";
import { Desktop } from "./Desktop";
import { Cast } from "./Cast";
import { Looks } from "./Looks";
import { Tide, Splash } from "./Tide";
import { Chase } from "./Chase";
import { Audio } from "@remotion/media";
import { AbsoluteFill, Track, Sequence, staticFile } from "remotion";
import { Paper, ink, milk } from "./Art";
import { Hello, Iris } from "./Hello";

export const Launch = () => (
  <AbsoluteFill style={{ background: ink, overflow: "hidden" }}>
    <Track name="Moss in a minute">
      <Sequence name="Golden eyes" durationInFrames={390}>
        <Hello />
      </Sequence>
      <Sequence name="Meadow games" from={390} durationInFrames={570}>
        <Chase />
      </Sequence>
      <Sequence name="Inky in the lagoon" from={960} durationInFrames={270}>
        <Tide />
      </Sequence>
      <Sequence name="All forty companions" from={1230} durationInFrames={210}>
        <Cast />
      </Sequence>
      <Sequence name="A custom coat" from={1440} durationInFrames={270}>
        <Looks />
      </Sequence>
      <Sequence
        name="Windows and headphones"
        from={1710}
        durationInFrames={300}
      >
        <Desktop />
      </Sequence>
      <Sequence
        name="Android roaming and rotation"
        from={2010}
        durationInFrames={390}
      >
        <Phone />
      </Sequence>
      <Sequence name="Install getmoss" from={2400} durationInFrames={240}>
        <Install />
      </Sequence>
      <Sequence name="The web playground" from={2640} durationInFrames={240}>
        <Online />
      </Sequence>
      <Sequence name="Hop, roll, nap" from={2880} durationInFrames={270}>
        <Tricks />
      </Sequence>
      <Sequence name="Dance party" from={3150} durationInFrames={120}>
        <Dance />
      </Sequence>
      <Sequence name="Get Moss" from={3270} durationInFrames={330}>
        <End />
      </Sequence>
    </Track>
    <Iris at={6.27} duration={0.46} color={milk} />
    <Splash />
    <Paper />
    <Track name="Music">
      <Audio name="Meadow Groove" src={staticFile("mix/Music.wav")} />
    </Track>
    <Track name="Foley and pet voices">
      <Audio
        name="Reactions and interaction"
        src={staticFile("mix/Effects.wav")}
      />
    </Track>
  </AbsoluteFill>
);
