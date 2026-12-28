import { useEffect, useMemo } from "react";
import { bounds, pieces, type Plan, type stairFrame } from "../geometry";
import { stairsInside } from "../layout";
import { Boxes, type Solid } from "./Boxes";
import type { Materials } from "./materials";
import { evenLight, Opening, RoomShell } from "./Shell";
/** Двухмаршевая лестница: деревянные ступени, стеклянное ограждение и поручень. */
export function Stairs({
  frame,
  height,
  level,
  kit,
}: {
  frame: ReturnType<typeof stairFrame>;
  height: number;
  level: number;
  kit: Materials;
}) {
  const { angle, cx, cz, W, L, landing } = frame;
  const parts = useMemo(() => {
    const h = height,
      w = W / 1000 - 0.02,
      len = L / 1000 - 0.02,
      l = landing / 1000,
      step = (len - 2 * l) / 8,
      rise = h / 16;
    const treads: Solid[] = [
        [0, h / 2 - 0.03, (len - l) / 2, w, 0.06, l],
        [w / 4, h - 0.03, (l - len) / 2, w / 2, 0.06, l],
      ],
      body: Solid[] = [
        [0, h / 2 - 0.13, (len - l) / 2, w, 0.14, l],
        [w / 4, h - 0.13, (l - len) / 2, w / 2, 0.14, l],
      ],
      posts: Solid[] = [];
    for (const side of [-1, 1])
      for (let j = 0; j < 8; j++) {
        // Левый марш поднимается до площадки, правый — с площадки на второй этаж.
        const y = side < 0 ? rise * (j + 1) : h / 2 + rise * (8 - j),
          z = -len / 2 + l + step * (j + 0.5);
        treads.push([(side * w) / 4, y - 0.02, z, w / 2 - 0.05, 0.04, step + 0.02]);
        body.push([(side * w) / 4, y - 0.04 - rise / 2, z + (side < 0 ? -1 : 1) * (step / 2 - 0.012), w / 2 - 0.06, rise, 0.02]);
        if (j % 2 === 0) posts.push([side * 0.045, y + 0.45, z, 0.018, 0.9, 0.018]);
      }
    const slope = Math.atan2(rise, step),
      run = Math.hypot(step * 8, rise * 8);
    return { treads, body, posts, slope, run, h, len, l, w };
  }, [W, L, landing, height]);
  const { h, slope, run } = parts;
  return (
    <group position={[cx / 1000, -level * h, cz / 1000]} rotation-y={angle}>
      <Boxes m={kit.get("walnut")} along="x" list={parts.treads} />
      <Boxes m={kit.get("white", { color: "#e9e0d2", roughness: 0.7 })} list={parts.body} />
      <Boxes m={kit.get("dark")} list={parts.posts} />
      {[-1, 1].map((side) => (
        <group key={side} position={[side * 0.045, h / 2 + side * (h / 4) + 0.92 + (side < 0 ? 0.05 : 0.05), 0]} rotation-x={side < 0 ? -slope : slope}>
          <Boxes m={kit.get("walnut")} along="z" list={[[0, 0, 0, 0.05, 0.05, run]]} />
          <mesh position-y={-0.45}>
            <boxGeometry args={[0.01, 0.7, run - 0.1]} />
            <primitive object={kit.get("glass")} attach="material" />
          </mesh>
        </group>
      ))}
    </group>
  );
}
/** Лестничная комната соседнего этажа: её видно с лестницы. */
export function StairWell({
  plan,
  level,
  kit,
  light,
}: {
  plan: Plan;
  level: number;
  kit: Materials;
  /** Средняя освещённость комнаты с лестницей на своём этаже. */
  light: number;
}) {
  const even = useMemo(
    () => evenLight([light * 1.06, light, light * 0.86]),
    [light],
  );
  useEffect(() => () => even.dispose(), [even]);
  const base = plan.floors[level].elevationMm;
  return plan.floors.map((f, i) => {
    if (Math.abs(i - level) !== 1) return null;
    const lower = plan.floors[Math.min(i, level)],
      from = (lower.elevationMm + lower.heightMm - base) / 1000,
      to = (plan.floors[Math.max(i, level)].elevationMm - base) / 1000;
    return f.rooms
      .filter((r) => stairsInside(f, r))
      .map((r) => {
        const b = bounds(r.contour),
          [x, z, w, d] = [b.x + b.w / 2, b.y + b.h / 2, b.w, b.h].map(
            (v) => v / 1000,
          ),
          y = (from + to) / 2,
          h = to - from,
          t = 0.05;
        const doors = pieces(f).filter(
          (p) =>
            p.kind === "door" &&
            Math.abs(p.x / 1000 - x) < w / 2 + 0.2 &&
            Math.abs(p.y / 1000 - z) < d / 2 + 0.2,
        );
        return (
          <group key={f.number + r.id}>
            {/* Торец перекрытия вокруг проёма. */}
            <Boxes
              m={kit.get("plaster")}
              list={[
                [x, y, z - d / 2 - t / 2, w, h, t],
                [x, y, z + d / 2 + t / 2, w, h, t],
                [x - w / 2 - t / 2, y, z, t, h, d],
                [x + w / 2 + t / 2, y, z, t, h, d],
              ]}
            />
            <group position-y={(f.elevationMm - base) / 1000}>
              <RoomShell r={r} f={f} kit={kit} ceiling even={even} />
              {doors.map((p) => (
                <Opening
                  key={p.id}
                  p={p}
                  f={f}
                  kit={kit}
                  mid={r.anchor}
                  closed
                  spots={[]}
                  curtains={false}
                  glow={0}
                />
              ))}
            </group>
          </group>
        );
      });
  });
}
