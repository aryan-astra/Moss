import {
  Burst,
  Dots,
  Plate,
  Spark,
  Type,
  center,
  ink,
  lemon,
  milk,
  rose,
  sea,
} from "./Art";
import { Pet } from "./Pet";
import { beat, ease, line, noise, pop, useStage } from "./movement";

const command = "npm install getmoss";
export function Install() {
  const { w, h, t, tall } = useStage();
  const width = tall ? 958 : 1496,
    height = tall ? 221 : 236;
  const x = w / 2,
    y = h * (tall ? 0.676 : 0.722);
  const take = Math.floor(command.length * line(t, 0.54, 2.36));
  const title = tall ? "Add a pet\nto your site." : "Add a pet to your site.";
  const inkyX = x + Math.sin(t * 3.1) * 17;
  const cursor = t < 2.5 || Math.cos(4 * Math.PI * (t - 2.5)) > 0;
  return (
    <Plate color={ink}>
      <Dots time={t} colors={[sea, lemon, milk]} count={18} />
      {Array.from({ length: 11 }, (_, i) => (
        <Spark
          key={i}
          x={w * (0.045 + 0.91 * noise(i + 13))}
          y={h * (0.33 + 0.205 * noise(i + 1))}
          size={pop(t, 0.2 + i * 0.043) * (28 + 15 * Math.cos(t * 3 + i))}
          color={i % 2 ? lemon : sea}
          angle={28 * t + i * 9}
        />
      ))}
      <Burst
        age={t - 2.44}
        x={inkyX}
        y={y - height * (tall ? 1.6 : 1.22)}
        count={11}
        r={tall ? 405 : 314}
        palette={[milk, lemon, rose]}
      />
      <Type
        name="For developers"
        x={x}
        y={h * (tall ? 0.182 : 0.151)}
        size={tall ? 143 : 141}
        fill={milk}
        enter={pop(t, 0.01, 0.44)}
      >
        {title}
      </Type>
      <Pet
        id="inky"
        x={inkyX}
        floor={y - height * 0.46}
        size={tall ? 502 : 344}
        act={t < 2.42 ? "busy" : "wave"}
        age={t < 2.42 ? t : t - 2.42}
        zoom={pop(t, 0.18, 0.48)}
        pose={{ time: t, gazeX: line(t, 0.5, 2.4) * 1.44 - 0.72, gazeY: 0.75 }}
      />
      <div
        style={{
          ...center(x, y),
          width,
          height,
          background: "#0a211f",
          border: "6px solid " + sea,
          borderRadius: 43,
          display: "flex",
          justifyContent: "center",
          alignItems: "center",
          boxShadow: "0 17px 0 #071a19",
          scale: pop(t, 0, 0.43) * (1 + 0.023 * beat(t, 2.44, 0.21)),
        }}
      >
        <div
          style={{
            fontFamily: "Consolas, monospace",
            whiteSpace: "pre",
            fontSize: tall ? 70 : 109,
            fontWeight: 700,
            letterSpacing: "-.033em",
            lineHeight: 1.1,
          }}
        >
          <span style={{ color: rose }}>$ </span>
          <span style={{ color: milk }}>
            {command.slice(0, Math.min(12, take))}
          </span>
          <span style={{ color: lemon }}>{command.slice(12, take)}</span>
          <span
            style={{
              display: "inline-block",
              height: "1.02em",
              width: 8,
              verticalAlign: "-.15em",
              background: sea,
              opacity: cursor ? 1 : 0,
            }}
          />
          <span style={{ opacity: 0 }}>{command.slice(take)}</span>
        </div>
      </div>
      <Type
        name="HTML option"
        x={x}
        y={y + height * 0.89}
        size={tall ? 58 : 61}
        fill={sea}
        weight={480}
        tracking={-0.01}
        enter={pop(t, 2.45, 0.46)}
      >
        Or copy the HTML embed.
      </Type>
      <div
        style={{
          ...center(w / 2, h * 1.11),
          width: 5000,
          height: 5000,
          borderRadius: "50%",
          scale: ease(t, 3.65, 4),
          background: "#ffa6ad",
        }}
      />
    </Plate>
  );
}
