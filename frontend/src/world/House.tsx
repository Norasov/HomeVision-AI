import { useGLTF } from "@react-three/drei";
import { useFrame } from "@react-three/fiber";
import { useEffect, useMemo } from "react";
import * as T from "three";
import { bounds, pieces, type Floor, type Plan } from "../geometry";
import { Boxes, type Solid } from "./Boxes";
import type { Look } from "../appearance";
import type { RoofType } from "../roof";
import { GarageFacade, Glow } from "./Facade";
import { Gable } from "./Gable";
import { Model } from "./Interior";
import { lights } from "./light";
import { finish, type Materials } from "./materials";
import { Opening, Walls } from "./Shell";
import { entrance, parking, pathway, planting, terraceSet } from "./site";
type Piece = ReturnType<typeof pieces>[number];
/** Наружный вид одного этажа, когда внутрь не заглядывают. */
export function FacadeFloor({
  f,
  kit,
  lamp,
  slab,
  hollow = false,
  look,
}: {
  look?: Look;
  f: Floor;
  kit: Materials;
  lamp: number;
  /** Толщина перекрытия над этажом, м. У верхнего этажа её нет. */
  slab: number;
  /** Внутрь можно заглянуть с лестницы, поэтому заполнения за окнами нет. */
  hollow?: boolean;
}) {
  const b = bounds(f.nodes),
    mid = { x: b.x + b.w / 2, y: b.y + b.h / 2 },
    H = f.heightMm / 1000;
  const openings = useMemo(
    () => pieces(f).filter((p) => p.kind !== "wall" && p.external),
    [f],
  );
  // Внутренность дома за стеклом: тёплый свет вечером, полумрак днём.
  const inner = kit.get("matte", {
    color: "#4a4038",
    emissive: new T.Color("#ffac5e"),
    emissiveIntensity: lamp * 0.9 + 0.02,
  });
  return (
    <>
      <Walls f={f} kit={kit} cut={false} cap={false} mid={mid} bare={!!look} />
      {!hollow && (
      <Boxes
        m={inner}
        cast={false}
        list={[[mid.x / 1000, H / 2, mid.y / 1000, b.w / 1000 - 1.5, H - 0.1, b.h / 1000 - 1.5]]}
      />
      )}
      {openings.map((p) => (
        <Opening
          key={p.id}
          p={p}
          f={f}
          kit={kit}
          mid={mid}
          closed
          spots={[]}
          curtains
          glow={lamp * 0.55 + 0.03}
          look={look}
        />
      ))}
      {slab > 0 && <Slab f={f} kit={kit} slab={slab} bare={!!look} />}
    </>
  );
}
/** Торец перекрытия: светлая полоса стены и тёмный пояс поверх неё. */
export function Slab({ f, kit, slab, bare = false }: {
  f: Floor; kit: Materials; slab: number;
  /** Без пояса: наружную отделку рисует Facade. */
  bare?: boolean;
}) {
  const b = bounds(f.nodes),
    x = (b.x + b.w / 2) / 1000,
    z = (b.y + b.h / 2) / 1000,
    w = b.w / 1000,
    d = b.h / 1000,
    y = f.heightMm / 1000 + slab / 2,
    t = (f.walls.find(w => w.isExternal)?.thicknessMm ?? 300) / 1000;
  // Наружный край плиты по периметру стен и тонкий пояс, который выступает из фасада.
  const ring = (out: number, wide: number, h: number): Solid[] => [
    [x, y, z - d / 2 - out + wide / 2, w + out * 2, h, wide],
    [x, y, z + d / 2 + out - wide / 2, w + out * 2, h, wide],
    [x - w / 2 - out + wide / 2, y, z, wide, h, d + out * 2 - wide * 2],
    [x + w / 2 + out - wide / 2, y, z, wide, h, d + out * 2 - wide * 2],
  ];
  return (
    <>
      <Boxes m={kit.get(bare ? "plaster" : "facade")} list={ring(t / 2 - 0.002, t - 0.004, slab)} />
      {!bare && (
        <Boxes m={kit.get("dark", { color: "#3a332d", roughness: 0.55 })} list={ring(t / 2 + 0.08, 0.12, 0.16)} />
      )}
    </>
  );
}
/** Рейки, цоколь, козырёк и свет на фасаде прежнего вида. */
export function Cladding({
  plan,
  level,
  kit,
  lamp,
}: {
  plan: Plan;
  /** Показать только до этого этажа включительно. */
  level: number;
  kit: Materials;
  lamp: number;
}) {
  const parts = useMemo(() => {
    const slats: Solid[] = [],
      boards: Solid[] = [],
      frames: Solid[] = [];
    plan.floors.slice(0, level + 1).forEach((f) => {
      const b = bounds(f.nodes),
        y0 = f.elevationMm / 1000,
        H = f.heightMm / 1000;
      // Окна обрамлены глубокими коробами: на гладком фасаде появляются тени.
      for (const p of pieces(f).filter((p) => p.external && p.kind === "window")) {
        const l = (p.horizontal ? p.w : p.d) / 1000 + 0.12,
          y = y0 + (p.low + p.high) / 2000,
          h = (p.high - p.low) / 1000 + 0.12,
          out = 0.26,
          sign = p.horizontal ? Math.sign(p.y - b.y - b.h / 2) : Math.sign(p.x - b.x - b.w / 2),
          face = ((p.horizontal ? p.d : p.w) / 2000 + out / 2) * sign;
        for (const [s, v, wide, high] of [
          [-l / 2, 0, 0.07, h],
          [l / 2, 0, 0.07, h],
          [0, h / 2, l + 0.07, 0.07],
          [0, -h / 2, l + 0.07, 0.07],
        ])
          frames.push(
            p.horizontal
              ? [p.x / 1000 + s, y + v, p.y / 1000 + face, wide, high, out]
              : [p.x / 1000 + face, y + v, p.y / 1000 + s, out, high, wide],
          );
      }
      const walls = pieces(f).filter((p) => p.external && p.kind === "wall" && p.high - p.low > f.heightMm * 0.9);
      // На каждом этаже рейками закрыт один простенок с каждой длинной стороны.
      for (const side of [
        (p: Piece) => p.horizontal && p.y > b.y + b.h / 2,
        (p: Piece) => p.horizontal && p.y < b.y + b.h / 2,
        (p: Piece) => !p.horizontal && p.x > b.x + b.w / 2,
      ]) {
        const p = walls.filter(side).sort((x, y) => Math.max(y.w, y.d) - Math.max(x.w, x.d))[f.number % 2 ? 0 : 1];
        if (!p) continue;
        const l = (p.horizontal ? p.w : p.d) / 1000,
          t = (p.horizontal ? p.d : p.w) / 2000;
        if (l < 0.9) continue;
        const sign = p.horizontal ? Math.sign(p.y - b.y - b.h / 2) : Math.sign(p.x - b.x - b.w / 2);
        const n = Math.floor(l / 0.095);
        for (let i = 0; i < n; i++) {
          const s = -l / 2 + ((i + 0.5) * l) / n;
          slats.push(
            p.horizontal
              ? [p.x / 1000 + s, y0 + H / 2 + 0.03, p.y / 1000 + sign * (t + 0.03), 0.06, H - 0.16, 0.045]
              : [p.x / 1000 + sign * (t + 0.03), y0 + H / 2 + 0.03, p.y / 1000 + s, 0.045, H - 0.16, 0.06],
          );
        }
        boards.push(
          p.horizontal
            ? [p.x / 1000, y0 + H / 2 + 0.03, p.y / 1000 + sign * (t + 0.003), l, H - 0.14, 0.01]
            : [p.x / 1000 + sign * (t + 0.003), y0 + H / 2 + 0.03, p.y / 1000, 0.01, H - 0.14, l],
        );
      }
    });
    return { slats, boards, frames };
  }, [plan, level]);
  const b = bounds(plan.floors[0].nodes),
    e = entrance(plan),
    o = plan.site!.houseOffset;
  return (
    <>
      <Boxes m={kit.get("walnut")} list={parts.slats} />
      <Boxes m={kit.get("dark", { color: "#3a332d", roughness: 0.55 })} list={parts.frames} />
      <Boxes m={kit.get("dark", { color: "#2a231e" })} list={parts.boards} cast={false} />
      {/* Цоколь поднимает дом над газоном. */}
      <Boxes
        m={kit.get("asphalt", { color: "#6f6a63" })}
        list={[[(b.x + b.w / 2) / 1000, -0.14, (b.y + b.h / 2) / 1000, b.w / 1000 + 0.34, 0.24, b.h / 1000 + 0.34]]}
      />
      {e && (
        <group position={[(e.x - o.x) / 1000, 0, (e.y - o.y) / 1000]} rotation-y={Math.atan2(e.dx, e.dy)}>
          <Boxes
            m={kit.get("darkStone")}
            along="x"
            list={[
              [0, -0.06, 0.85, e.width / 1000 + 1.5, 0.13, 1.4],
              [0, -0.115, 1.0, e.width / 1000 + 1.8, 0.09, 1.75],
            ]}
          />
          <Boxes
            m={kit.get("dark", { color: "#3a332d", roughness: 0.55 })}
            list={[
              [0, 2.44, 0.78, e.width / 1000 + 1.3, 0.11, 1.35],
              [-(e.width / 2000 + 0.6), 1.2, 1.38, 0.07, 2.42, 0.07],
              [e.width / 2000 + 0.6, 1.2, 1.38, 0.07, 2.42, 0.07],
            ]}
          />
          <Boxes
            m={kit.get("walnut")}
            along="x"
            list={[[0, 2.378, 0.78, e.width / 1000 + 1.2, 0.02, 1.26]]}
            cast={false}
          />
          <Glow kit={kit} on={lamp} list={[[0, 2.364, 0.8, 0.9, 0.012, 0.05], ...[-1, 1].map((k): Solid => [k * (e.width / 2000 + 0.32), 1.55, 0.21, 0.07, 0.34, 0.07])]} />
          {[-1, 1].map((k) => (
            <group key={k} position={[k * (e.width / 2000 + 0.5), 0, 0.6]}>
              <Boxes m={kit.get("dark", { color: "#4c453e", roughness: 0.8 })} list={[[0, 0.24, 0, 0.4, 0.48, 0.4]]} />
              <Model name="outdoor/bush" kit={kit} position-y={0.4} scale={0.52} rotation-y={k} />
            </group>
          ))}
          {/* Число источников не меняется: иначе при смене времени суток пересобрались бы все шейдеры. */}
          <pointLight position={[0, 2.2, 0.9]} color="#ffb870" intensity={lamp * 5} distance={7} />
        </group>
      )}
    </>
  );
}
export function Roof({ f, kit }: { f: Floor; kit: Materials }) {
  const b = bounds(f.nodes),
    w = b.w / 1000 + 0.95,
    d = b.h / 1000 + 0.95;
  const metal = kit.get("dark", { color: "#3a332d", roughness: 0.55 });
  return (
    <group position={[(b.x + b.w / 2) / 1000, f.heightMm / 1000, (b.y + b.h / 2) / 1000]}>
      <Boxes m={kit.get("walnut")} along="x" list={[[0, 0.03, 0, w - 0.06, 0.05, d - 0.06]]} />
      <Boxes
        m={metal}
        list={[
          [0, 0.13, 0, w, 0.16, d],
          [-w / 2 + 0.07, 0.27, 0, 0.14, 0.14, d],
          [w / 2 - 0.07, 0.27, 0, 0.14, 0.14, d],
          [0, 0.27, -d / 2 + 0.07, w, 0.14, 0.14],
          [0, 0.27, d / 2 - 0.07, w, 0.14, 0.14],
        ]}
      />
      <Boxes m={kit.get("asphalt", { color: "#a39c92" })} list={[[0, 0.215, 0, w - 0.3, 0.02, d - 0.3]]} />
      {/* Зенитный фонарь и вентиляция. */}
      <group position={[-w * 0.2, 0.24, -d * 0.16]}>
        <Boxes m={metal} list={[[0, 0.08, 0, 1.9, 0.2, 1.2]]} />
        <Boxes m={kit.get("black", { color: "#2b3a45", roughness: 0.06 })} list={[[-0.46, 0.185, 0, 0.84, 0.02, 1.06], [0.46, 0.185, 0, 0.84, 0.02, 1.06]]} />
      </group>
      <Boxes m={kit.get("facade")} list={[[w * 0.28, 0.52, d * 0.2, 0.5, 0.62, 0.5]]} />
      <Boxes m={metal} list={[[w * 0.28, 0.86, d * 0.2, 0.6, 0.06, 0.6]]} />
    </group>
  );
}
type Place = { x: number; y: number; k: number; turn: number };
/** Одна модель в нескольких местах: на все копии уходит одна команда рисования. */
function Grove({ name, kit, at }: { name: string; kit: Materials; at: Place[] }) {
  const { scene } = useGLTF("/models/" + name + ".glb", false);
  const meshes = useMemo(() => {
    scene.updateMatrixWorld(true);
    const o = new T.Object3D(),
      out: T.InstancedMesh[] = [];
    scene.traverse((node) => {
      const mesh = node as T.Mesh;
      if (!mesh.isMesh) return;
      const leaves = /leaves/i.test((mesh.material as T.Material).name);
      const m = kit.adopt(mesh.material as T.Material, leaves ? (/aspen/.test(name) ? "#a9bd6c" : "#d8dca4") : "", {
        roughness: 1,
        ...(leaves ? { alphaTest: 0.4, side: T.DoubleSide } : {}),
      });
      const copy = new T.InstancedMesh(mesh.geometry, m, at.length);
      at.forEach((p, i) => {
        o.position.set(p.x / 1000, 0, p.y / 1000);
        o.rotation.y = p.turn;
        o.scale.setScalar(p.k);
        o.updateMatrix();
        copy.setMatrixAt(i, o.matrix.clone().multiply(mesh.matrixWorld));
      });
      copy.castShadow = copy.receiveShadow = true;
      copy.computeBoundingSphere();
      out.push(copy);
    });
    return out;
  }, [scene, kit, at]);
  useEffect(() => () => meshes.forEach((m) => m.dispose()), [meshes]);
  return meshes.map((m, i) => <primitive key={i} object={m} />);
}
/** Дальний лес: плоские снимки тех же деревьев. Вблизи их не видно. */
function Horizon({ w, d, mode, front, kit }: { w: number; d: number; mode: number; front: number | null; kit: Materials }) {
  const { mesh, map } = useMemo(() => {
    const map = new T.TextureLoader().load("/textures/grass/trees_far.webp");
    map.colorSpace = T.SRGBColorSpace;
    map.anisotropy = 4;
    const positions: number[] = [],
      uvs: number[] = [],
      normals: number[] = [],
      index: number[] = [];
    let seed = 4211;
    const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    for (let i = 0; i < 420; i++) {
      const a = rnd() * 6.283,
        r = Math.max(w, d) * 0.5 + 26 + rnd() ** 1.6 * 90;
      // На общем виде камера стоит за улицей: там деревьев нет.
      if (front !== null && Math.cos(a - front) > 0.1 && r < 120) continue;
      const x = Math.cos(a) * r,
        z = Math.sin(a) * r,
        s = (0.85 + rnd() * 0.75) * 8,
        kind = Math.floor(rnd() * 4);
      const first = positions.length / 3,
        px = -Math.sin(a) * s * 0.5,
        pz = Math.cos(a) * s * 0.5;
      positions.push(x - px, -1.5, z - pz, x + px, -1.5, z + pz, x + px, s - 1.5, z + pz, x - px, s - 1.5, z - pz);
      uvs.push(kind / 4, 0, (kind + 1) / 4, 0, (kind + 1) / 4, 1, kind / 4, 1);
      for (let k = 0; k < 4; k++) normals.push(-Math.cos(a) * 0.5, 0.85, -Math.sin(a) * 0.5);
      index.push(first, first + 1, first + 2, first, first + 2, first + 3);
    }
    const g = new T.BufferGeometry();
    g.setAttribute("position", new T.Float32BufferAttribute(positions, 3));
    g.setAttribute("normal", new T.Float32BufferAttribute(normals, 3));
    g.setAttribute("uv", new T.Float32BufferAttribute(uvs, 2));
    g.setIndex(index);
    return { mesh: g, map };
  }, [w, d, front]);
  useEffect(
    () => () => {
      mesh.dispose();
      map.dispose();
    },
    [mesh, map],
  );
  return (
    <mesh
      geometry={mesh}
      material={kit.get("matte", {
        map,
        alphaTest: 0.4,
        side: T.DoubleSide,
        roughness: 1,
        color: ["#eff2c4", "#c3c795", "#c3c795", "#8b9aa8"][mode],
        // Лист просвечивает: против солнца лес не превращается в чёрный силуэт.
        emissive: new T.Color("#7d8a4e"),
        emissiveIntensity: [0.24, 0.05, 0.04, 0.02][mode],
      })}
    />
  );
}
/** Вода: две бегущие волны на нормалях, отражение неба и голубая чаша под ней. */
function Pool({ w, d, kit, lamp }: { w: number; d: number; kit: Materials; lamp: number }) {
  const still = useMemo(
    () => window.matchMedia("(prefers-reduced-motion: reduce)").matches,
    [],
  );
  const { water, time } = useMemo(() => {
    const time = { value: 0 };
    const water = new T.MeshPhysicalMaterial({
      color: "#2f8f9c",
      roughness: 0.04,
      metalness: 0,
      transparent: true,
      opacity: 0.72,
      ior: 1.33,
      envMapIntensity: 1.3,
    });
    water.onBeforeCompile = (s) => {
      s.uniforms.time = time;
      s.vertexShader = s.vertexShader
        .replace("#include <common>", "#include <common>\nvarying vec2 vFlow;")
        .replace("#include <begin_vertex>", "#include <begin_vertex>\nvFlow = position.xy;");
      s.fragmentShader = s.fragmentShader
        .replace(
          "#include <common>",
          `#include <common>
          varying vec2 vFlow; uniform float time;
          vec2 wave( vec2 p, vec2 dir, float len, float speed ) {
            return dir * cos( dot( p, dir ) * 6.283 / len + time * speed );
          }`,
        )
        .replace(
          "#include <normal_fragment_maps>",
          `#include <normal_fragment_maps>
          vec2 q = vFlow + 0.12 * vec2( sin( vFlow.y * 3.1 + time * 0.6 ), cos( vFlow.x * 2.7 - time * 0.5 ) );
          vec2 slope = wave( q, vec2( 0.8, 0.6 ), 0.9, 1.5 ) * 0.030 + wave( q, vec2( -0.5, 0.86 ), 0.55, 2.1 ) * 0.026
            + wave( q, vec2( 0.2, -0.98 ), 0.31, 2.9 ) * 0.018 + wave( q, vec2( -0.93, -0.36 ), 0.19, 3.7 ) * 0.012;
          normal = normalize( normal + ( viewMatrix * vec4( slope.x, 0.0, - slope.y, 0.0 ) ).xyz );`,
        );
    };
    return { water, time };
  }, []);
  useEffect(() => () => water.dispose(), [water]);
  useFrame((_, dt) => {
    if (!still) time.value += Math.min(dt, 0.05);
  });
  const rim = 0.32,
    depth = 1.35;
  const tile = kit.get("tile", { color: "#8fd0d6" });
  return (
    <group>
      <Boxes
        m={kit.get("stone")}
        list={[
          [0, 0.02, -d / 2 + rim / 2, w, 0.08, rim],
          [0, 0.02, d / 2 - rim / 2, w, 0.08, rim],
          [-w / 2 + rim / 2, 0.02, 0, rim, 0.08, d - rim * 2],
          [w / 2 - rim / 2, 0.02, 0, rim, 0.08, d - rim * 2],
        ]}
      />
      <Boxes
        m={tile}
        cast={false}
        list={[
          [0, -depth, 0, w - rim * 2, 0.02, d - rim * 2],
          [-w / 2 + rim - 0.02, -depth / 2, 0, 0.04, depth, d - rim * 2],
          [w / 2 - rim + 0.02, -depth / 2, 0, 0.04, depth, d - rim * 2],
          [0, -depth / 2, -d / 2 + rim - 0.02, w - rim * 2, depth, 0.04],
          [0, -depth / 2, d / 2 - rim + 0.02, w - rim * 2, depth, 0.04],
          // Ступени в мелкой части.
          [0, -depth + 0.35, d / 2 - rim - 0.3, w - rim * 2, 0.7, 0.6],
          [0, -depth + 0.55, d / 2 - rim - 0.15, w - rim * 2, 1.1, 0.3],
        ]}
      />
      <mesh rotation-x={-Math.PI / 2} position-y={-0.09} material={water}>
        <planeGeometry args={[w - rim * 2, d - rim * 2]} />
      </mesh>
      <Glow kit={kit} on={lamp} list={[-0.25, 0.25].map((k): Solid => [-w / 2 + rim + 0.004, -0.55, k * d, 0.01, 0.16, 0.16])} />
      <pointLight position={[0, -0.6, 0]} color="#a9f0ff" intensity={lamp * 7} distance={6} />
      <group position={[w / 2 - rim, 0.06, -d / 2 + 1]}>
        {[-0.22, 0.22].map((z) => (
          <mesh key={z} position={[0, 0.28, z]} rotation-x={0} castShadow>
            <torusGeometry args={[0.3, 0.018, 10, 32, Math.PI]} />
            <primitive object={kit.get("steel")} attach="material" />
          </mesh>
        ))}
      </group>
    </group>
  );
}
function Garage({ w, d, kit, lamp }: { w: number; d: number; kit: Materials; lamp: number }) {
  const door = w - 0.7,
    H = 2.75;
  const metal = kit.get("dark", { color: "#3a332d", roughness: 0.55 });
  return (
    <group>
      <Boxes
        m={kit.get("facade")}
        list={[
          [-w / 2 + 0.1, H / 2, 0, 0.2, H, d],
          [w / 2 - 0.1, H / 2, 0, 0.2, H, d],
          [0, H / 2, -d / 2 + 0.1, w, H, 0.2],
          [0, H - 0.2, d / 2 - 0.1, w, 0.4, 0.2],
          [-w / 2 + 0.18, H / 2, d / 2 - 0.1, 0.36, H, 0.2],
          [w / 2 - 0.18, H / 2, d / 2 - 0.1, 0.36, H, 0.2],
        ]}
      />
      <Boxes
        m={kit.get("walnut")}
        along="x"
        list={Array.from({ length: 12 }, (_, i): Solid => [0, 0.1 + i * 0.193, d / 2 - 0.12, door, 0.183, 0.05])}
      />
      <Boxes m={kit.get("dark")} list={[[0, H / 2, d / 2 - 0.16, door, H, 0.02]]} cast={false} />
      <Boxes
        m={kit.get("walnut")}
        list={Array.from({ length: Math.floor((w * 0.6) / 0.095) }, (_, i): Solid => [(i + 0.5) * 0.095 - w * 0.3, H / 2 + 0.1, -d / 2 - 0.03, 0.06, H - 0.3, 0.045])}
      />
      {/* Крыша, рейки и окна те же, что у дома: гараж выглядит его частью. */}
      <group position-y={H} rotation-y={-Math.PI / 2}>
        <Gable l={d} d={w} kit={kit} lamp={lamp} over={0.4} />
      </group>
      <Boxes m={kit.get("asphalt", { color: "#6f6a63" })} list={[-1, 1].map((k): Solid => [k * (w / 2 + 0.01), 0.15, 0, 0.06, 0.34, d + 0.04])} />
      <Boxes m={metal} list={[-1, 1].flatMap((k) => [-1, 1].map((z): Solid => [k * (w / 2 + 0.06), 1.75, z * d * 0.22, 0.14, 0.92, 1.42]))} />
      <Boxes
        cast={false}
        m={kit.get("matte", { color: "#4a4038", roughness: 0.15, emissive: new T.Color("#ffac5e"), emissiveIntensity: lamp * 0.9 + 0.02 })}
        list={[-1, 1].flatMap((k) => [-1, 1].map((z): Solid => [k * (w / 2 + 0.125), 1.75, z * d * 0.22, 0.02, 0.8, 1.3]))}
      />
      <Glow kit={kit} on={lamp} list={[-1, 1].map((k): Solid => [k * (w / 2 - 0.18), 2.05, d / 2 + 0.03, 0.08, 0.3, 0.07])} />
      <pointLight position={[0, 2.1, d / 2 + 0.8]} color="#ffb870" intensity={lamp * 4} distance={7} />
    </group>
  );
}
function Canopy({ w, d, kit, lamp, look }: { w: number; d: number; kit: Materials; lamp: number; look?: Look }) {
  const metal = kit.get("dark", { color: look?.frame ?? "#3a332d", roughness: 0.55 }),
    n = Math.floor(d / 0.32);
  return (
    <group>
      <Boxes m={kit.get("pavers")} list={[[0, 0.015, 0, w, 0.05, d]]} cast={false} />
      <Boxes
        m={metal}
        list={[
          ...[-1, 1].flatMap((x) =>
            [-1, 0, 1].map((z): Solid => [x * (w / 2 - 0.1), 1.25, z * (d / 2 - 0.12), 0.12, 2.5, 0.12]),
          ),
          [0, 2.7, 0, w + 0.3, 0.09, d + 0.3],
          [-w / 2 + 0.1, 2.56, 0, 0.12, 0.18, d],
          [w / 2 - 0.1, 2.56, 0, 0.12, 0.18, d],
        ]}
      />
      <Boxes
        m={look ? finish(kit, look.accent) : kit.get("walnut")}
        along="x"
        list={Array.from({ length: n }, (_, i): Solid => [0, 2.6, -d / 2 + ((i + 0.5) * d) / n, w - 0.3, 0.09, 0.06])}
      />
      <Glow kit={kit} on={lamp} list={[[0, 2.545, 0, w * 0.5, 0.012, 0.05]]} />
    </group>
  );
}
function Terrace({ w, d, kit }: { w: number; d: number; kit: Materials }) {
  return (
    <group>
      <Boxes m={kit.get("deck")} along={w > d ? "x" : "z"} list={[[0, 0, 0, w, 0.14, d]]} />
      <Model name="furniture/plant_tall" kit={kit} position={[-w / 2 + 0.4, 0.07, -d / 2 + 0.4]} scale={0.9} />
    </group>
  );
}
/** Участок в метрах, начало координат — его левый верхний угол. */
export function Site({ plan, kit, mode, walk, look, roof, bright = true }: {
  plan: Plan; kit: Materials; mode: number; walk: boolean;
  /** Отделка дома: гараж и навес её повторяют. */
  look?: Look;
  roof?: { type: RoofType; rise: number };
  bright?: boolean;
}) {
  const s = plan.site!,
    W = s.widthMm / 1000,
    D = s.lengthMm / 1000,
    lamp = lights[mode].lamps;
  const garden = useMemo(() => planting(plan), [plan]),
    slabs = useMemo(() => pathway(plan), [plan]),
    furniture = useMemo(() => terraceSet(plan), [plan]),
    e = entrance(plan),
    car = useMemo(() => parking(plan), [plan]);
  const kinds = useMemo(
    () => [0, 1, 2, 3].map((k) => garden.trees.filter((t) => t.kind === k)),
    [garden],
  );
  const ground = useMemo(() => {
    // Газон с вырезом под бассейн, чтобы вода была ниже травы.
    const shape = new T.Shape([
      new T.Vector2(0, 0),
      new T.Vector2(W, 0),
      new T.Vector2(W, D),
      new T.Vector2(0, D),
    ]);
    for (const o of s.objects.filter((o) => /pool/i.test(o.type))) {
      const [x, y, w, d] = [o.x, o.y, o.widthMm, o.lengthMm].map((v) => v / 1000);
      shape.holes.push(
        new T.Path([
          new T.Vector2(x + 0.1, y + 0.1),
          new T.Vector2(x + 0.1, y + d - 0.1),
          new T.Vector2(x + w - 0.1, y + d - 0.1),
          new T.Vector2(x + w - 0.1, y + 0.1),
        ]),
      );
    }
    return shape;
  }, [s, W, D]);
  const far = useMemo(() => {
    const k = 400,
      shape = new T.Shape([
        new T.Vector2(-k, -k),
        new T.Vector2(k, -k),
        new T.Vector2(k, k),
        new T.Vector2(-k, k),
      ]);
    shape.holes.push(
      new T.Path([
        // Заходит под газон, чтобы на границе не было щели.
        new T.Vector2(0.1, 0.1),
        new T.Vector2(0.1, D - 0.1),
        new T.Vector2(W - 0.1, D - 0.1),
        new T.Vector2(W - 0.1, 0.1),
      ]),
    );
    return shape;
  }, [W, D]);
  return (
    <group position-y={-0.16}>
      <mesh rotation-x={Math.PI / 2} receiveShadow>
        <shapeGeometry args={[ground]} />
        <primitive object={kit.get("lawn", { side: T.BackSide })} attach="material" />
      </mesh>
      <mesh rotation-x={Math.PI / 2} position-y={-0.03} receiveShadow>
        <shapeGeometry args={[far]} />
        <primitive object={kit.get("meadow", { side: T.BackSide })} attach="material" />
      </mesh>
      {/* Улица перед участком. */}
      <Boxes m={kit.get("asphalt")} cast={false} list={[[W / 2, -0.03, D + 4.6, 260, 0.05, 6]]} />
      <Boxes m={kit.get("pavers")} cast={false} list={[[W / 2, -0.02, D + 0.85, 260, 0.06, 1.5]]} />
      <Horizon kit={kit} w={W} d={D} mode={mode} front={e && !walk ? Math.atan2(e.dy, e.dx) : null} />
      {["ash1", "ash2", "oak", "aspen"].map(
        (n, i) => kinds[i].length > 0 && <Grove key={n} name={"outdoor/" + n} kit={kit} at={kinds[i]} />,
      )}
      <Grove name="outdoor/bush" kit={kit} at={garden.shrubs} />
      <Boxes
        m={kit.get("stone", { color: "#efe6d8" })}
        list={slabs.map((p): Solid => [
          p.x / 1000,
          0.012,
          p.y / 1000,
          e?.dy ? 1.5 : 0.52,
          0.05,
          e?.dy ? 0.52 : 1.5,
        ])}
      />
      <PathLights list={slabs} across={!!e?.dy} kit={kit} lamp={lamp} />
      {s.objects.map((o, i) => {
        const w = o.widthMm / 1000,
          d = o.lengthMm / 1000;
        return (
          <group key={i} position={[(o.x + o.widthMm / 2) / 1000, 0, (o.y + o.lengthMm / 2) / 1000]}>
            {/pool/i.test(o.type) ? (
              <>
                <Pool w={w} d={d} kit={kit} lamp={lamp} />
                {[-0.6, 0.6].map((z) => (
                  <Model key={z} name="outdoor/lounge" kit={kit} position={[w / 2 + 0.78, 0, z * 2.2]} />
                ))}
              </>
            ) : /garage/i.test(o.type) ? (
              look && roof ? (
                <GarageFacade garage={o} site={s} look={look} roof={roof} kit={kit} lamp={lamp} bright={bright}
                  high={s.houseOffset.x > o.x ? "east" : "west"} />
              ) : (
                <Garage w={w} d={d} kit={kit} lamp={lamp} />
              )
            ) : /canopy/i.test(o.type) ? (
              <Canopy w={w} d={d} kit={kit} lamp={lamp} look={look} />
            ) : /terrace/i.test(o.type) ? (
              <group position-y={0.09}>
                <Terrace w={w} d={d} kit={kit} />
              </group>
            ) : /driveway/i.test(o.type) ? (
              <Boxes m={kit.get("pavers")} cast={false} list={[[0, 0, 0, w, 0.05, d]]} />
            ) : null}
          </group>
        );
      })}
      {furniture.map((v, i) => (
        <Model
          key={i}
          name="outdoor/lounge_set"
          kit={kit}
          tint="#e6d9c4"
          only={/Fabric/}
          change={{ map: null }}
          from={v.from}
          to={v.to}
          position={[v.x / 1000 + v.dx, 0.16, v.y / 1000 + v.dy]}
          rotation-y={v.turn}
          scale={v.k}
        />
      ))}
      {car && (
        <Model
          name="vehicles/suv"
          kit={kit}
          tint="#f1f0ec"
          only={/Car_Body/}
          change={{ map: null, metalness: 0.25, roughness: 0.32 }}
          position={[car.x / 1000, 0.03, car.y / 1000]}
          rotation-y={car.across ? Math.PI / 2 : 0}
        />
      )}
    </group>
  );
}
function PathLights({ list, across, kit, lamp }: { list: { x: number; y: number }[]; across: boolean; kit: Materials; lamp: number }) {
  const posts = list
    .filter((_, i) => i % 4 === 1)
    .flatMap((p) => [-1, 1].map((k) => [p.x / 1000 + (across ? k * 0.95 : 0), p.y / 1000 + (across ? 0 : k * 0.95)]));
  return (
    <>
      <Boxes m={kit.get("dark")} list={posts.map(([x, z]): Solid => [x, 0.22, z, 0.07, 0.44, 0.07])} />
      <Glow kit={kit} on={lamp} list={posts.map(([x, z]): Solid => [x, 0.4, z, 0.074, 0.06, 0.074])} />
    </>
  );
}
