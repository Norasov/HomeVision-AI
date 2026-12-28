import { useEffect, useMemo } from "react";
import { bounds, pieces, type Plan, type stairFrame } from "../geometry";
import { stairsInside } from "../layout";
import { Boxes, type Solid } from "./Boxes";
import type { Materials } from "./materials";
import { evenLight, Opening, RoomShell } from "./Shell";
/** Двухмаршевая лестница: деревянные ступени, стеклянное ограждение и поручень. */
type Spot = [x: number, y: number, z: number];
/** Перила между двумя точками пола: поручень, стекло и стойки. */
function Rail({ from, to, kit }: { from: Spot; to: Spot; kit: Materials }) {
  const flat = Math.hypot(to[0] - from[0], to[2] - from[2]),
    up = to[1] - from[1],
    l = Math.hypot(flat, up),
    n = Math.max(1, Math.round(flat / 0.6));
  return (
    <group
      position={[(from[0] + to[0]) / 2, (from[1] + to[1]) / 2, (from[2] + to[2]) / 2]}
      rotation-y={Math.atan2(to[0] - from[0], to[2] - from[2])}
    >
      <Boxes
        m={kit.get("dark")}
        list={Array.from({ length: n + 1 }, (_, i): Solid => [0, (i / n - 0.5) * up + 0.45, (i / n - 0.5) * flat, 0.018, 0.9, 0.018])}
      />
      <group position-y={0.92} rotation-x={-Math.atan2(up, flat)}>
        <Boxes m={kit.get("walnut")} along="z" list={[[0, 0, 0, 0.05, 0.05, l]]} />
        <mesh position-y={-0.45}>
          <boxGeometry args={[0.01, 0.7, l - 0.05]} />
          <primitive object={kit.get("glass")} attach="material" />
        </mesh>
      </group>
    </group>
  );
}
/** Лестница вокруг площадки у двери: первый марш у стены с дверью, второй напротив, третий возвращается к двери. */
function StairsAround({
  frame,
  height: h,
  level,
  kit,
}: {
  frame: ReturnType<typeof stairFrame>;
  height: number;
  level: number;
  kit: Materials;
}) {
  const { angle, cx, cz } = frame,
    a = frame.around!,
    w = frame.W / 1000 - 0.02,
    half = frame.L / 2000,
    end = half - frame.landing / 1000,
    door = a.door / 1000 - half,
    pad = a.pad / 1000,
    rise = h / a.steps,
    [low, high] = a.turn.map((n) => n * rise);
  const parts = useMemo(() => {
    const treads: Solid[] = [],
      body: Solid[] = [];
    /** Марш из n ступеней от z0 к z1, первая ступень стоит на высоте y0 + rise. */
    function flight(x: number, n: number, y0: number, z0: number, z1: number, solid = false) {
      const step = (z1 - z0) / n,
        d = Math.abs(step);
      for (let i = 0; i < n; i++) {
        const y = y0 + rise * (i + 1),
          z = z0 + step * (i + 0.5);
        treads.push([x, y - 0.02, z, w / 2 - 0.05, 0.04, d + 0.02]);
        body.push(
          solid
            ? [x, (y - 0.04) / 2, z, w / 2 - 0.06, y - 0.04, d]
            : [x, y - 0.04 - rise / 2, z - Math.sign(step) * (d / 2 - 0.012), w / 2 - 0.06, rise, 0.02],
        );
      }
    }
    const depth = half - end;
    flight(-w / 4, a.first, 0, door + pad, end, true);
    flight(w / 4, a.second, low, end, -end);
    flight(-w / 4, a.third, high, -end, door - pad);
    treads.push(
      [0, low - 0.03, half - depth / 2, w, 0.06, depth],
      [0, high - 0.03, -half + depth / 2, w, 0.06, depth],
      [-w / 4, h - 0.03, door, w / 2, 0.06, pad * 2],
    );
    body.push(
      [0, (low - 0.06) / 2, half - depth / 2, w, low - 0.06, depth],
      [0, high - 0.13, -half + depth / 2, w, 0.14, depth],
      [-w / 4, h - 0.13, door, w / 2, 0.14, pad * 2],
      // Стенка закрывает место под верхним маршем.
      [-w / 4, (h - rise - 0.06) / 2, door - pad - 0.03, w / 2, h - rise - 0.06, 0.06],
    );
    return { treads, body };
  }, [a, w, h, rise, low, high, half, end, door, pad]);
  const x = 0.03;
  return (
    <group position={[cx / 1000, -level * h, cz / 1000]} rotation-y={angle}>
      <Boxes m={kit.get("walnut")} along="x" list={parts.treads} />
      <Boxes m={kit.get("white", { color: "#e9e0d2", roughness: 0.7 })} list={parts.body} />
      <Rail kit={kit} from={[-x, 0, door + pad]} to={[-x, low, end]} />
      <Rail kit={kit} from={[x, low, end]} to={[x, high, -end]} />
      <Rail kit={kit} from={[-x, high, -end]} to={[-x, h, door - pad]} />
      <Rail kit={kit} from={[-x, h, door - pad]} to={[-x, h, door + pad]} />
      <Rail kit={kit} from={[-x, h, door + pad - 0.03]} to={[-w / 2, h, door + pad - 0.03]} />
    </group>
  );
}
export function Stairs(props: Parameters<typeof StairsAround>[0]) {
  return props.frame.around ? <StairsAround {...props} /> : <StairsStraight {...props} />;
}
function StairsStraight({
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
        [0, h - 0.03, (l - len) / 2, w, 0.06, l],
      ],
      body: Solid[] = [
        [0, h / 2 - 0.13, (len - l) / 2, w, 0.14, l],
        [0, h - 0.13, (l - len) / 2, w, 0.14, l],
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
  const { h, slope, run, len, l, w } = parts,
    edge = l - len / 2 - 0.03;
  return (
    <group position={[cx / 1000, -level * h, cz / 1000]} rotation-y={angle}>
      <Boxes m={kit.get("walnut")} along="x" list={parts.treads} />
      <Boxes m={kit.get("white", { color: "#e9e0d2", roughness: 0.7 })} list={parts.body} />
      <Boxes m={kit.get("dark")} list={parts.posts} />
      {/* Край площадки второго этажа над нижним маршем. */}
      <Rail kit={kit} from={[-0.03, h, edge]} to={[-w / 2, h, edge]} />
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
