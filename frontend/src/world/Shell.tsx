import { useFrame } from "@react-three/fiber";
import { useEffect, useMemo, useRef } from "react";
import * as T from "three";
import {
  bounds,
  inside,
  pieces,
  type Floor,
  type Point,
  type Room,
} from "../geometry";
import { outOf, swingOf, type Obstacle } from "../layout";
import { Boxes, type Solid } from "./Boxes";
import { finishOf, holesOf, type Baked } from "./light";
import type { Materials } from "./materials";
type Piece = ReturnType<typeof pieces>[number];
/** Прямоугольники, которые остаются от стены после вычитания проёмов: [слева, справа, низ, верх]. */
export function cutHoles(
  length: number,
  height: number,
  holes: { from: number; to: number; low: number; high: number }[],
) {
  const out: [number, number, number, number][] = [];
  let last = 0;
  for (const h of holes) {
    if (h.from > last) out.push([last, h.from, 0, height]);
    if (h.low > 0) out.push([h.from, h.to, 0, h.low]);
    if (h.high < height) out.push([h.from, h.to, h.high, height]);
    last = h.to;
  }
  if (last < length) out.push([last, length, 0, height]);
  return out;
}
/** Пока расчёта света нет, поверхность освещена ровно. Карта из одного пикселя нужна, чтобы шейдер не менялся. */
export function evenLight([r, g, b]: number[]) {
  const t = new T.DataTexture(
    new Uint16Array([r, g, b, 1].map((v) => T.DataUtils.toHalfFloat(v))),
    1,
    1,
    T.RGBAFormat,
    T.HalfFloatType,
  );
  t.channel = 1;
  t.needsUpdate = true;
  return t;
}
const plain = evenLight([0.9, 0.82, 0.7]);
class Surface {
  position: number[] = [];
  normal: number[] = [];
  uv: number[] = [];
  light: number[] = [];
  index: number[] = [];
  quad(
    corners: [number, number, number][],
    n: number[],
    uv: [number, number][],
    light: [number, number][],
  ) {
    const i = this.position.length / 3;
    corners.forEach((c, k) => {
      this.position.push(...c);
      this.normal.push(...n);
      this.uv.push(...uv[k]);
      this.light.push(...light[k]);
    });
    // Порядок вершин выбирается так, чтобы лицевая сторона совпала с нормалью.
    const [a, b, c] = corners.map((p) => new T.Vector3(...p));
    const front =
      b.sub(a).cross(c.sub(a)).dot(new T.Vector3(...(n as [number, number, number]))) > 0;
    this.index.push(
      ...(front ? [0, 1, 2, 0, 2, 3] : [0, 2, 1, 0, 3, 2]).map((k) => k + i),
    );
  }
  build() {
    const g = new T.BufferGeometry();
    g.setAttribute("position", new T.Float32BufferAttribute(this.position, 3));
    g.setAttribute("normal", new T.Float32BufferAttribute(this.normal, 3));
    g.setAttribute("uv", new T.Float32BufferAttribute(this.uv, 2));
    g.setAttribute("uv1", new T.Float32BufferAttribute(this.light, 2));
    g.setIndex(this.index);
    return g;
  }
}
/** Стены, пол и потолок комнаты одной поверхностью по контуру: без щелей и наложений. */
export function RoomShell({
  r,
  f,
  kit,
  map,
  ceiling,
  even = plain,
}: {
  /** Ровный свет для комнаты, которую видно только с лестницы. */
  even?: T.Texture;
  r: Room;
  f: Floor;
  kit: Materials;
  map?: Baked["maps"][number];
  ceiling: boolean;
}) {
  const finish = finishOf(r.type),
    H = f.heightMm / 1000,
    patches = map?.patches,
    width = map?.texture.image.width || 1,
    height = map?.texture.image.height || 1;
  const parts = useMemo(() => {
    const b = bounds(r.contour),
      x0 = b.x / 1000,
      z0 = b.y / 1000,
      w = b.w / 1000,
      d = b.h / 1000;
    const place = (n: number, u: number, v: number): [number, number] => {
      const p = patches?.[n];
      return p
        ? [(p.x + u * p.w) / width, (p.y + v * p.h) / height]
        : [0, 0];
    };
    const walls = new Surface(),
      skirting: Solid[] = [],
      holes = holesOf(f, r);
    r.contour.forEach((a, i) => {
      const c = r.contour[(i + 1) % r.contour.length],
        dx = (c.x - a.x) / 1000,
        dz = (c.y - a.y) / 1000,
        l = Math.hypot(dx, dz);
      if (!l) return;
      const ux = dx / l,
        uz = dz / l;
      const middle = { x: (a.x + c.x) / 2 - uz * 20, y: (a.y + c.y) / 2 + ux * 20 };
      const side = inside(middle, r.contour) ? 1 : -1;
      const n = [-uz * side, 0, ux * side];
      const at = (s: number, y: number): [number, number, number] => [
        a.x / 1000 + ux * s,
        y,
        a.y / 1000 + uz * s,
      ];
      for (const [s, e, low, high] of cutHoles(l, H, holes[i])) {
        const corner: [number, number][] = [
          [s, low],
          [e, low],
          [e, high],
          [s, high],
        ];
        walls.quad(
          // Полтора миллиметра запаса у краёв: иначе в стыках просвечивает улица.
          corner.map(([q, y]) =>
            at(
              q === 0 ? -0.0015 : q === l ? l + 0.0015 : q,
              y === 0 ? -0.0015 : y === H ? H + 0.0015 : y,
            ),
          ),
          n,
          corner.map(([q, y]) => [q + i * 0.7, y]),
          corner.map(([q, y]) => place(2 + i, q / l, y / H)),
        );
        if (low === 0 && finish.walls !== "stone") {
          const m = at((s + e) / 2, 0.04);
          skirting.push([
            m[0] + n[0] * 0.007,
            0.04,
            m[2] + n[2] * 0.007,
            Math.abs(ux) * (e - s) + 0.014,
            0.08,
            Math.abs(uz) * (e - s) + 0.014,
          ]);
        }
      }
    });
    const shape = new T.Shape(
      r.contour.map((p) => new T.Vector2(p.x / 1000, p.y / 1000)),
    );
    // В полу второго этажа — проём лестницы, потолок над ней сплошной.
    const top = shape.clone();
    if (f.number > 1)
      for (const t of f.stairs)
        if (inside({ x: t.x + t.widthMm / 2, y: t.y + t.lengthMm / 2 }, r.contour)) {
          const [x, y, tw, th] = [t.x, t.y, t.widthMm, t.lengthMm].map((v) => v / 1000);
          shape.holes.push(
            new T.Path([
              new T.Vector2(x, y),
              new T.Vector2(x, y + th),
              new T.Vector2(x + tw, y + th),
              new T.Vector2(x + tw, y),
            ]),
          );
        }
    function plane(y: number, up: number, patch: number, form: T.Shape) {
      const g = new T.ShapeGeometry(form),
        p = g.attributes.position,
        light: number[] = [],
        uv: number[] = [];
      for (let i = 0; i < p.count; i++) {
        const x = p.getX(i),
          z = p.getY(i);
        // Доски идут вдоль длинной стороны комнаты.
        uv.push(...(w > d ? [z, x] : [x, z]));
        light.push(...place(patch, (x - x0) / w, (z - z0) / d));
        p.setXYZ(i, x, y, z);
      }
      g.setAttribute("uv", new T.Float32BufferAttribute(uv, 2));
      g.setAttribute("uv1", new T.Float32BufferAttribute(light, 2));
      const ix = g.index!.array;
      if (up > 0)
        for (let i = 0; i < ix.length; i += 3)
          [ix[i], ix[i + 1]] = [ix[i + 1], ix[i]];
      g.setAttribute(
        "normal",
        new T.Float32BufferAttribute(
          Array.from({ length: p.count }, () => [0, up, 0]).flat(),
          3,
        ),
      );
      return g;
    }
    return {
      walls: walls.build(),
      floor: plane(0, 1, 0, shape),
      ceiling: plane(H, -1, 1, top),
      skirting,
    };
  }, [r, f, H, patches, width, height, finish.walls]);
  useEffect(
    () => () => {
      parts.walls.dispose();
      parts.floor.dispose();
      parts.ceiling.dispose();
    },
    [parts],
  );
  const materials = useMemo(
    () => ({
      floor: kit.get(finish.floor).clone(),
      walls: kit.get(finish.walls, finish.wallColor ? { color: finish.wallColor } : {}).clone(),
      ceiling: kit.get("ceiling").clone(),
    }),
    [kit, finish.floor, finish.walls, finish.wallColor],
  );
  // Копии нужны, потому что у каждой комнаты своя карта освещения.
  useEffect(() => {
    for (const m of Object.values(materials)) {
      kit.share(m);
      m.lightMap = map?.texture || even;
    }
  }, [materials, kit, map, even]);
  useEffect(
    () => () => Object.values(materials).forEach((m) => m.dispose()),
    [materials],
  );
  const hidden = f.number === 1 && f.stairs.some((t) =>
    inside({ x: t.x + t.widthMm / 2, y: t.y + t.lengthMm / 2 }, r.contour),
  );
  return (
    <>
      <mesh geometry={parts.walls} material={materials.walls} receiveShadow />
      <mesh geometry={parts.floor} material={materials.floor} receiveShadow />
      {ceiling && !hidden && (
        <mesh geometry={parts.ceiling} material={materials.ceiling} receiveShadow />
      )}
      <Boxes
        list={parts.skirting}
        m={kit.get("white", { color: "#ece4d8" })}
        cast={false}
      />
    </>
  );
}
/** Тело стен: торцы, верхний срез и наружная сторона. Изнутри его закрывают поверхности комнат. */
export function Walls({
  f,
  kit,
  cut,
  cap,
  mid,
}: {
  f: Floor;
  kit: Materials;
  cut: boolean;
  cap: boolean;
  mid: Point;
}) {
  const groups = useMemo(() => {
    const b = bounds(f.nodes),
      sides = new Map<string, { solids: Solid[]; tops: Solid[]; piece?: Piece }>();
    const add = (key: string, s: Solid, piece?: Piece) => {
      const g = sides.get(key) || { solids: [], tops: [], piece };
      g.solids.push(s);
      if (s[1] + s[4] / 2 > f.heightMm / 1000 - 0.01)
        g.tops.push([s[0], f.heightMm / 1000 + 0.004, s[2], s[3], 0.008, s[5]]);
      sides.set(key, g);
    };
    for (const p of pieces(f).filter((p) => p.kind === "wall")) {
      // Толщина на 2 мм меньше с каждой стороны, чтобы грани не спорили с отделкой.
      const slim = 0.004;
      add(
        p.external ? (p.horizontal ? "y" + p.y : "x" + p.x) : "inner",
        [
          p.x / 1000,
          (p.low + p.high) / 2000,
          p.y / 1000,
          p.w / 1000 - (p.horizontal ? 0 : slim),
          (p.high - p.low) / 1000,
          p.d / 1000 - (p.horizontal ? slim : 0),
        ],
        p,
      );
    }
    const nodes = new Map(f.nodes.map((n) => [n.id, n]));
    for (const n of f.nodes) {
      const joined = f.walls.filter((w) => w.from === n.id || w.to === n.id);
      if (!joined.length) continue;
      const outer = joined.filter((w) => w.isExternal);
      const size = Math.max(...joined.map((w) => w.thicknessMm)) / 1000 - 0.004;
      const flat = outer.find((w) => nodes.get(w.from)!.y === nodes.get(w.to)!.y);
      add(
        !outer.length ? "inner" : flat ? "y" + n.y : "x" + n.x,
        [n.x / 1000, f.heightMm / 2000, n.y / 1000, size, f.heightMm / 1000, size],
      );
    }
    return { list: [...sides], b };
  }, [f]);
  return groups.list.map(([key, g]) => (
    <NearSide key={key} side={key} cut={cut} mid={mid}>
      <Boxes
        list={g.solids}
        m={key === "inner" ? kit.get("plaster") : kit.get("facade")}
      />
      {cap && <Boxes list={g.tops} m={kit.get("dark", { color: "#4a3f36" })} cast={false} />}
    </NearSide>
  ));
}
/** Прячет наружную стену, которая стоит между камерой и комнатами. */
export function NearSide({
  side,
  cut,
  mid,
  children,
}: {
  side: string;
  cut: boolean;
  mid: Point;
  children: React.ReactNode;
}) {
  const ref = useRef<T.Group>(null);
  useFrame(({ camera }) => {
    if (!ref.current) return;
    const at = +side.slice(1) / 1000,
      flat = side[0] === "y";
    const c = (flat ? camera.position.z : camera.position.x) - at,
      m = at - (flat ? mid.y : mid.x) / 1000;
    ref.current.visible = !cut || side === "inner" || c * m <= 0;
  });
  return <group ref={ref}>{children}</group>;
}
/** Окно или дверь в стене. Начало координат — середина проёма, ось Z — поперёк стены наружу. */
export function Opening({
  p,
  f,
  kit,
  closed,
  spots,
  mid,
  curtains,
  glow,
}: {
  p: Piece;
  f: Floor;
  kit: Materials;
  closed: boolean;
  spots: Obstacle[];
  mid: Point;
  curtains: boolean;
  glow: number;
}) {
  const w = (p.horizontal ? p.w : p.d) / 1000,
    t = (p.horizontal ? p.d : p.w) / 1000,
    h = (p.high - p.low) / 1000;
  const out = outOf(p, mid);
  const angle = p.horizontal ? (out > 0 ? 0 : Math.PI) : (out * Math.PI) / 2;
  const frame = kit.get("dark", { color: "#2b2622", roughness: 0.5 });
  const body =
    p.kind === "window" ? (
      <>
        <Boxes
          m={frame}
          list={[
            [0, h / 2 - 0.03, 0.03, w, 0.06, 0.07],
            [0, -h / 2 + 0.03, 0.03, w, 0.06, 0.07],
            [-w / 2 + 0.03, 0, 0.03, 0.06, h, 0.07],
            [w / 2 - 0.03, 0, 0.03, 0.06, h, 0.07],
            ...(w > 1.2 ? [[0, 0, 0.03, 0.05, h, 0.06] as Solid] : []),
          ]}
        />
        <mesh position-z={0.03}>
          <planeGeometry args={[w - 0.1, h - 0.1]} />
          <primitive object={kit.get("glass")} attach="material" />
        </mesh>
        {/* Откосы закрывают толщину стены между комнатой и рамой. */}
        <Boxes
          cast={false}
          m={kit.get("plaster")}
          list={[
            [0, h / 2 + 0.004, 0, w, 0.01, t],
            [-w / 2 - 0.004, 0, 0, 0.01, h, t],
            [w / 2 + 0.004, 0, 0, 0.01, h, t],
          ]}
        />
        <Boxes
          m={kit.get("oak")}
          along="x"
          list={[[0, -h / 2 + 0.012, -t / 4 - 0.01, w + 0.06, 0.026, t / 2 + 0.02]]}
        />
        <Boxes
          m={frame}
          list={[[0, -h / 2 + 0.006, t / 4 + 0.05, w + 0.04, 0.012, t / 2 + 0.06]]}
        />
        {curtains && (
          <Curtains p={p} f={f} w={w} kit={kit} spots={spots} out={out} t={t} glow={glow} />
        )}
      </>
    ) : (
      <Door p={p} f={f} w={w} h={h} t={t} kit={kit} closed={closed} spots={spots} out={out} />
    );
  return (
    <group
      position={[p.x / 1000, (p.low + p.high) / 2000, p.y / 1000]}
      rotation-y={angle}
    >
      {body}
    </group>
  );
}
function Door({
  p,
  f,
  w,
  h,
  t,
  kit,
  closed,
  spots,
  out,
}: {
  p: Piece;
  f: Floor;
  w: number;
  h: number;
  t: number;
  kit: Materials;
  closed: boolean;
  spots: Obstacle[];
  out: number;
}) {
  const leaf = w - 0.08;
  const { side, swing } = useMemo(() => swingOf(p, f, spots, out), [p, f, spots, out]);
  const angle = closed ? 0 : side * swing * 1.52,
    first = useRef(angle);
  const hinge = useRef<T.Group>(null),
    street = p.external;
  useFrame((_, dt) => {
    if (hinge.current)
      hinge.current.rotation.y = T.MathUtils.damp(
        hinge.current.rotation.y,
        angle,
        7,
        Math.min(dt, 0.05),
      );
  });
  const casing = kit.get("walnut"),
    z = swing * (t / 2 - 0.03);
  return (
    <>
      <Boxes
        m={casing}
        list={[
          [-w / 2 + 0.018, 0, 0, 0.036, h, t + 0.02],
          [w / 2 - 0.018, 0, 0, 0.036, h, t + 0.02],
          ...[-1, 1].flatMap(
            (k): Solid[] => [
              [-w / 2 - 0.03, 0.03, k * (t / 2 + 0.008), 0.08, h + 0.06, 0.016],
              [w / 2 + 0.03, 0.03, k * (t / 2 + 0.008), 0.08, h + 0.06, 0.016],
            ],
          ),
        ]}
      />
      <Boxes
        m={casing}
        along="x"
        list={[
          [0, h / 2 - 0.018, 0, w, 0.036, t + 0.02],
          [0, h / 2 + 0.03, t / 2 + 0.008, w + 0.14, 0.08, 0.016],
          [0, h / 2 + 0.03, -t / 2 - 0.008, w + 0.14, 0.08, 0.016],
        ]}
      />
      {/* Порог закрывает стык полов соседних комнат. */}
      <Boxes
        m={kit.get(street ? "darkStone" : "walnut")}
        along="x"
        cast={false}
        list={[[0, -h / 2 + 0.002, 0, w, 0.008, t + 0.006]]}
      />
      <group ref={hinge} position={[side * (w / 2 - 0.04), 0, z]} rotation-y={first.current}>
        <Boxes
          m={street ? kit.get("walnut") : kit.get("white", { color: "#e8dfd2", roughness: 0.5 })}
          list={[[(-side * leaf) / 2, -0.015, 0, leaf, h - 0.05, 0.042]]}
        />
        <Boxes
          m={street ? kit.get("walnut") : kit.get("white", { color: "#ded4c5", roughness: 0.5 })}
          cast={false}
          list={[-1, 1].flatMap((k) =>
            [-0.28, 0.02, 0.32].map(
              (y): Solid => [(-side * leaf) / 2, y * h, k * 0.0215, leaf * 0.72, 0.012, 0.004],
            ),
          )}
        />
        <Boxes
          m={kit.get("brass")}
          list={[-1, 1].flatMap((k): Solid[] => [
            [-side * (leaf - 0.06), -0.05, k * 0.035, 0.018, 0.018, 0.04],
            [-side * (leaf - 0.11), -0.05, k * 0.058, 0.13, 0.016, 0.014],
            [-side * (leaf - 0.06), -0.05, k * 0.023, 0.05, 0.05, 0.006],
          ])}
        />
      </group>
    </>
  );
}
/** Ткань с настоящими складками: волны по ширине, чуть расходящиеся книзу. */
function Curtains({
  p,
  f,
  w,
  t,
  kit,
  spots,
  out,
  glow,
}: {
  p: Piece;
  f: Floor;
  w: number;
  t: number;
  kit: Materials;
  spots: Obstacle[];
  out: number;
  glow: number;
}) {
  const sides = useMemo(() => {
    const at = p.horizontal ? p.x : p.y,
      wall = p.horizontal ? p.y : p.x;
    const room = f.rooms.find((r) =>
      inside(
        p.horizontal
          ? { x: p.x, y: p.y - out * (t * 500 + 100) }
          : { x: p.x - out * (t * 500 + 100), y: p.y },
        r.contour,
      ),
    );
    if (!room) return [];
    const b = bounds(room.contour),
      low = p.horizontal ? b.x : b.y,
      high = low + (p.horizontal ? b.w : b.h);
    return [-1, 1].map((k) => {
      // Штора занимает место до угла или до высокой мебели у той же стены.
      let space = (k > 0 ? high - at : at - low) - w * 500 - 20;
      for (const s of spots) {
        const along = p.horizontal ? s.x : s.y,
          size = p.horizontal ? s.w : s.d,
          off = Math.abs((p.horizontal ? s.y : s.x) - wall) - (p.horizontal ? s.d : s.w) / 2;
        if (s.h < 1.5 || off > 350 || (along - at) * k < 0) continue;
        space = Math.min(space, Math.abs(along - at) - size / 2 - w * 500 - 20);
      }
      return { k: k * (p.horizontal ? out : -out), space: Math.min(0.42, space / 1000) };
    });
  }, [p, f, w, t, spots, out]);
  const top = f.heightMm / 1000 - 0.06,
    middle = (p.low + p.high) / 2000,
    height = top - 0.02;
  const geometries = useMemo(
    () =>
      sides.map(({ k, space }) => {
        const outer = w / 2 + Math.max(0.02, space),
          inner = w / 2 - 0.12,
          width = outer - inner;
        const g = new T.PlaneGeometry(width, height, 72, 18),
          q = g.attributes.position,
          folds = Math.max(4, Math.round(width / 0.085));
        for (let i = 0; i < q.count; i++) {
          const u = q.getX(i) / width + 0.5,
            v = 0.5 - q.getY(i) / height;
          const wave =
            Math.sin(u * folds * Math.PI * 2 + Math.sin(v * 2.3 + u * 5) * 0.55 * v) *
              (0.026 + 0.014 * v) +
            Math.sin(u * folds * Math.PI + 1.3) * 0.012 * v;
          q.setX(i, q.getX(i) * (1 + 0.05 * v * v));
          q.setZ(i, wave);
        }
        g.computeVertexNormals();
        g.translate(k * (inner + width / 2), 0, 0);
        const uv = g.attributes.uv;
        for (let i = 0; i < uv.count; i++)
          uv.setXY(i, uv.getX(i) * width * 1.8, uv.getY(i) * height);
        return g;
      }),
    [sides, w, height],
  );
  useEffect(() => () => geometries.forEach((g) => g.dispose()), [geometries]);
  if (!sides.length) return null;
  const y = height / 2 + 0.015 - middle,
    z = -t / 2 - 0.085;
  const cloth = kit.get("linen", {
    color: "#e6d8c3",
    side: T.DoubleSide,
    emissive: new T.Color("#ffdcb0"),
    emissiveIntensity: glow,
  });
  return (
    <group position={[0, y, z]}>
      {geometries.map((g, i) => (
        <mesh key={i} geometry={g} material={cloth} castShadow receiveShadow />
      ))}
      <mesh position={[0, height / 2 + 0.012, 0]} rotation-z={Math.PI / 2}>
        <boxGeometry args={[0.02, w + 0.9, 0.05]} />
        <primitive object={kit.get("white")} attach="material" />
      </mesh>
    </group>
  );
}
