// VectorHeadphones.cs in the Windows renderer, adapted for the canvas
// painter's transformed head anchor. Angles here are relative to front.
export function headphones(
  c: CanvasRenderingContext2D,
  head: { x: number; y: number; radius: number },
  heading: number,
  beat: number,
  scale: number,
) {
  const dark = "#202038",
    gold = "#ffc466";
  const turn = Math.abs(Math.cos(heading));
  const near = 26 - 17 * turn * turn,
    far = Math.max(0, 1 - 1.85 * turn),
    crown = -4 * turn;
  const radius = near + crown;
  const rad = Math.PI / 180;
  c.save();
  c.translate(head.x, head.y);
  const s = (head.radius / 24) * scale;
  c.scale(heading > Math.PI / 2 ? -s : s, s);
  c.lineCap = "round";
  function stroke(color: string, width: number) {
    c.lineWidth = width;
    c.strokeStyle = color;
    c.stroke();
  }
  function arc(color: string, width: number, top: number) {
    c.beginPath();
    c.ellipse(crown, top + 22, radius, 22, 0, 202 * rad, 270 * rad);
    c.ellipse(crown, top + 22, 26 - crown, 22, 0, 270 * rad, 338 * rad);
    stroke(color, width);
  }
  arc(dark, 5.8, -22);
  arc("#218e88", 3.2, -22.25);
  arc("#8cebd6", 1.15, -23);
  function cup(x: number, width: number, side: number) {
    c.beginPath();
    c.moveTo(x - side * 1.5, -8.5);
    c.lineTo(x, -4);
    stroke(dark, 4.3);
    stroke(gold, 2.2);
    c.save();
    c.translate(x, 1.8);
    c.rotate(7 * side * rad);
    c.scale(side * width, 1);
    function oval(
      color: string,
      dx: number,
      dy: number,
      rx: number,
      ry: number,
    ) {
      c.fillStyle = color;
      c.beginPath();
      c.ellipse(dx, dy, rx, ry, 0, 0, Math.PI * 2);
      c.fill();
    }
    oval(dark, -1, 0, 10.7, 10.8);
    oval("#494463", -2, -0.3, 8.3, 9);
    oval(dark, 1, 0, 9.5, 10.4);
    oval("#197571", 1, 0, 8.1, 9);
    oval("#46c8b4", 1, -1, 8, 7.9);
    oval(gold, 1.8, 0, 6.35, 7.05);
    oval("#163642", 1.8, 0, 5.15, 5.85);
    oval("#caffef", -2.1, -6.4, 1.65, 0.8);
    for (let k = -1; k < 2; k++) {
      const h = k === 0 ? 2.35 + 1.6 * beat : 0.7 + (k < 0 ? 1.65 : 1.1) * beat;
      const u = 1.8 + 2.85 * k;
      c.beginPath();
      c.moveTo(u, -h);
      c.lineTo(u, h);
      stroke(beat > 0.45 ? "#ffef9f" : "#90f6d4", 1.65);
    }
    c.restore();
  }
  if (far > 0.03) cup(26, 0.62 * far, 1);
  cup(-near, 0.62 + 0.38 * turn, -1);
  c.restore();
}
