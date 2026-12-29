import { useGLTF } from "@react-three/drei";
import { useFrame } from "@react-three/fiber";
import { useEffect, useMemo, useRef, type ReactNode } from "react";
import * as T from "three";
import { bounds, pieces as openings, type Floor, type Room } from "../geometry";
import type { Layout, Obstacle } from "../layout";
import { Boxes, type Solid } from "./Boxes";
import { lampsOf } from "./light";
import type { Materials } from "./materials";
type Group = React.ComponentProps<"group">;
const file = (name: string) => "/models/" + name + ".glb";
/** Готовая модель. Геометрия общая, материалы берут свет своей комнаты. */
/** Часть сетки между двумя x: вершины общие, отбираются только треугольники. */
function slice(mesh: T.Mesh, from: number, to: number) {
  if (from === -Infinity && to === Infinity) return mesh.geometry;
  const g = mesh.geometry.clone(),
    p = g.attributes.position,
    index = g.index!.array,
    v = new T.Vector3(),
    kept: number[] = [];
  for (let i = 0; i < index.length; i += 3) {
    const x = v.fromBufferAttribute(p, index[i]).applyMatrix4(mesh.matrixWorld).x;
    if (x > from && x < to) kept.push(index[i], index[i + 1], index[i + 2]);
  }
  g.setIndex(kept);
  return g;
}
export function Model({
  name,
  kit,
  tint,
  change,
  only,
  from = -Infinity,
  to = Infinity,
  ...group
}: Group & {
  /** Взять из набора только предметы, которые стоят между этими x. */
  from?: number;
  to?: number;
  name: string;
  kit: Materials;
  tint?: string;
  change?: T.MeshStandardMaterialParameters;
  /** Менять цвет только у материалов с таким именем. */
  only?: RegExp;
}) {
  const { scene } = useGLTF(file(name), false);
  const parts = useMemo(() => {
    scene.updateMatrixWorld(true);
    const out: { g: T.BufferGeometry; m: T.Material; at: T.Matrix4 }[] = [];
    scene.traverse((o) => {
      const mesh = o as T.Mesh;
      if (mesh.isMesh)
        out.push({
          g: slice(mesh, from, to),
          m: mesh.material as T.Material,
          at: mesh.matrixWorld,
        });
    });
    return out;
  }, [scene, from, to]);
  return (
    <group {...group}>
      {parts.map(({ g, m, at }, i) => {
        const own = !only || only.test(m.name);
        return (
          <mesh
            key={i}
            geometry={g}
            material={kit.adopt(m, own ? tint : "", own ? change : {})}
            matrix={at}
            matrixAutoUpdate={false}
            castShadow
            receiveShadow
          />
        );
      })}
    </group>
  );
}
/** Висит на стене. В разрезе исчезает, когда камера смотрит на стену сзади. */
function OnWall({ open, children, ...group }: Group & { open: boolean }) {
  const ref = useRef<T.Group>(null);
  useFrame(({ camera }) => {
    const e = ref.current?.matrixWorld.elements;
    if (!e || !ref.current) return;
    ref.current.children[0].visible =
      !open ||
      (camera.position.x - e[12]) * e[8] + (camera.position.z - e[14]) * e[10] > 0;
  });
  return (
    <group ref={ref} {...group}>
      <group>{children}</group>
    </group>
  );
}
/** Мягкая ткань, лежащая на прямоугольнике и свисающая по краям. */
function Cloth({
  w,
  d,
  drop,
  m,
  thick = 0.03,
  sides = 3,
}: {
  w: number;
  d: number;
  drop: number;
  m: T.Material;
  thick?: number;
  /** 3 — свисает слева, справа и спереди, 2 — слева и справа, 1 — только спереди. */
  sides?: number;
}) {
  const g = useMemo(() => {
    const nx = 76,
      nz = 76,
      left = sides > 1 ? drop : 0,
      front = sides === 2 ? 0 : drop;
    const g = new T.PlaneGeometry(1, 1, nx, nz),
      p = g.attributes.position,
      uv = g.attributes.uv;
    for (let i = 0; i < p.count; i++) {
      const u = (p.getX(i) + 0.5) * (w + left * 2) - w / 2 - left,
        v = (0.5 - p.getY(i)) * (d + front) - d / 2;
      const over = Math.max(0, Math.abs(u) - w / 2),
        ahead = Math.max(0, v - d / 2),
        hang = Math.max(over, ahead);
      // Перегиб идёт по дуге, а свисающий край собирается в складки.
      const r = 0.05,
        bend = Math.min(1, hang / (r * 1.57)),
        down = hang > r * 1.57 ? hang - r * 0.57 : r * (1 - Math.cos(bend * 1.57));
      const along = over > ahead ? v : u;
      const fold =
        (Math.sin(along * 19 + 0.7) + 0.6 * Math.sin(along * 33 + 2)) *
        0.011 *
        Math.min(1, hang / 0.15);
      const wrinkle =
        hang > 0
          ? 0
          : Math.sin(u * 7.3 + Math.sin(v * 4.1) * 1.7) * 0.0035 +
            Math.sin(v * 9.7 + u * 3.3) * 0.003 +
            Math.sin((u + v) * 17) * 0.0014;
      const push = Math.sin(bend * 1.57) * r + fold;
      const x = Math.sign(u) * Math.min(Math.abs(u), w / 2) + (over > ahead ? Math.sign(u) * push : 0),
        z = Math.min(v, d / 2) + (ahead >= over && ahead > 0 ? push : 0);
      p.setXYZ(i, x, thick + wrinkle - down, z);
      uv.setXY(i, u, v);
    }
    g.computeVertexNormals();
    return g;
  }, [w, d, drop, thick, sides]);
  useEffect(() => () => g.dispose(), [g]);
  return <mesh geometry={g} material={m} castShadow receiveShadow />;
}
/** Тело вращения по точкам [радиус, высота]. */
export function Turned({
  points,
  m,
  ...props
}: React.ComponentProps<"mesh"> & {
  points: [number, number][];
  m: T.Material;
}) {
  const key = JSON.stringify(points);
  const g = useMemo(() => {
    const list = JSON.parse(key) as [number, number][];
    const g = new T.LatheGeometry(
      list.map(([r, y]) => new T.Vector2(r, y)),
      48,
    );
    const uv = g.attributes.uv,
      p = g.attributes.position;
    for (let i = 0; i < uv.count; i++) {
      const r = Math.hypot(p.getX(i), p.getZ(i));
      // Сверху узор ложится как на плоскость, сбоку — вокруг.
      if (g.attributes.normal.getY(i) > 0.8) uv.setXY(i, p.getX(i), p.getZ(i));
      else uv.setXY(i, uv.getX(i) * Math.max(0.3, r * 6.28), p.getY(i));
    }
    return g;
  }, [key]);
  useEffect(() => () => g.dispose(), [g]);
  return (
    <mesh geometry={g} material={m} castShadow receiveShadow {...props} />
  );
}
function Books({ kit, ...group }: Group & { kit: Materials }) {
  const list: [string, Solid][] = [
    ["#e9e0d2", [0, 0.018, 0, 0.27, 0.036, 0.2]],
    ["#b58a63", [0.012, 0.05, 0.004, 0.24, 0.028, 0.18]],
  ];
  return (
    <group {...group}>
      {list.map(([color, s]) => (
        <group key={color}>
          <Boxes m={kit.get("matte", { color })} list={[s]} />
          <Boxes
            m={kit.get("matte", { color: "#f7f2e8" })}
            list={[[s[0] + 0.004, s[1], s[2] + 0.002, s[3] - 0.002, s[4] - 0.008, s[5] + 0.001]]}
          />
        </group>
      ))}
    </group>
  );
}
function Branches({ kit, ...group }: Group & { kit: Materials }) {
  const [twigs, leaves] = useMemo(() => {
    let seed = 71;
    const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    const sticks: T.Matrix4[] = [],
      blades: T.Matrix4[] = [],
      o = new T.Object3D(),
      up = new T.Vector3(0, 1, 0);
    for (let i = 0; i < 9; i++) {
      const p = new T.Vector3(0, 0, 0),
        a = i * 2.4,
        dir = new T.Vector3(Math.cos(a) * 0.45, 1, Math.sin(a) * 0.45).normalize();
      for (let j = 0; j < 7; j++) {
        dir.x += (rnd() - 0.5) * 0.35;
        dir.z += (rnd() - 0.5) * 0.35;
        dir.normalize();
        o.position.copy(p).addScaledVector(dir, 0.035);
        o.quaternion.setFromUnitVectors(up, dir);
        o.scale.set(1 - j * 0.1, 1, 1 - j * 0.1);
        o.updateMatrix();
        sticks.push(o.matrix.clone());
        p.addScaledVector(dir, 0.07);
        if (j > 1)
          for (let k = 0; k < 3; k++) {
            o.position.copy(p);
            o.rotation.set(rnd() * 2 - 1, rnd() * 6.3, rnd() * 1.4 - 0.2);
            o.scale.setScalar(0.75 + rnd() * 0.5);
            o.updateMatrix();
            blades.push(o.matrix.clone());
          }
      }
    }
    return [sticks, blades];
  }, []);
  const leaf = useMemo(() => {
    const g = new T.PlaneGeometry(0.075, 0.028, 4, 2),
      p = g.attributes.position;
    for (let i = 0; i < p.count; i++) {
      const u = p.getX(i) / 0.075 + 0.5;
      p.setXYZ(
        i,
        p.getX(i) + 0.04,
        p.getY(i) * Math.sin(Math.PI * (0.06 + u * 0.92)),
        Math.abs(p.getY(i)) * 0.4 - u * u * 0.012,
      );
    }
    g.computeVertexNormals();
    return g;
  }, []);
  const fill = (list: T.Matrix4[]) => (mesh: T.InstancedMesh | null) => {
    list.forEach((v, i) => mesh?.setMatrixAt(i, v));
    if (mesh) mesh.instanceMatrix.needsUpdate = true;
  };
  return (
    <group {...group}>
      <instancedMesh ref={fill(twigs)} args={[undefined, undefined, twigs.length]} castShadow>
        <cylinderGeometry args={[0.0035, 0.0045, 0.075, 5]} />
        <primitive object={kit.get("matte", { color: "#5c4431" })} attach="material" />
      </instancedMesh>
      <instancedMesh ref={fill(leaves)} args={[leaf, undefined, leaves.length]} castShadow>
        <primitive
          object={kit.get("matte", { color: "#6d7a4b", roughness: 0.6, side: T.DoubleSide })}
          attach="material"
        />
      </instancedMesh>
    </group>
  );
}
const vaseShape: [number, number][] = [
  [0, 0],
  [0.075, 0],
  [0.095, 0.03],
  [0.1, 0.12],
  [0.085, 0.2],
  [0.045, 0.245],
  [0.05, 0.27],
  [0.04, 0.27],
  [0.035, 0.24],
];
function Vase({ kit, ...group }: Group & { kit: Materials }) {
  return (
    <group {...group}>
      <Turned points={vaseShape} m={kit.get("darkStone", { roughness: 1 })} />
      <Branches kit={kit} position-y={0.2} />
    </group>
  );
}

type Piece = { s: Obstacle; kit: Materials; H: number; lamp: number };
function Kitchen({ s, kit, H, lamp }: Piece) {
  const W = s.width,
    back = -s.depth / 2,
    fridge = W > 2.3;
  const start = -W / 2 + (fridge ? 0.68 : 0),
    run = W / 2 - start;
  const n = Math.max(2, Math.round(run / 0.6)),
    m = run / n;
  const oven = Math.max(0, n - 2),
    sink = n > 3 ? 1 : 0,
    top = 0.9;
  const walnut = kit.get("walnut"),
    dark = kit.get("dark"),
    stone = kit.get("stone"),
    brass = kit.get("brass");
  const at = (i: number) => start + m * (i + 0.5);
  const modules = Array.from({ length: n }, (_, i) => i);
  const high = 1.46,
    upper = Math.min(H - 0.02, 2.62) - high;
  return (
    <group>
      <Boxes
        m={dark}
        list={[
          [start + run / 2, 0.05, back + 0.29, run, 0.1, 0.52],
          [start + run / 2, top - 0.045, back + 0.3, run, 0.018, 0.58],
        ]}
      />
      <Boxes
        m={walnut}
        list={[
          [start + (m * oven) / 2, 0.47, back + 0.28, m * oven, 0.76, 0.54],
          [W / 2 - (m * (n - 1 - oven)) / 2, 0.47, back + 0.28, m * (n - 1 - oven), 0.76, 0.54],
          ...modules
            .filter((i) => i !== oven)
            .flatMap((i): Solid[] =>
              i % 2
                ? [
                    [at(i), 0.66, back + 0.575, m - 0.004, 0.345, 0.022],
                    [at(i), 0.295, back + 0.575, m - 0.004, 0.375, 0.022],
                  ]
                : [[at(i), 0.472, back + 0.575, m - 0.004, 0.722, 0.022]],
            ),
          ...modules.map(
            (i): Solid => [at(i), high + upper / 2, back + 0.352, m - 0.004, upper, 0.02],
          ),
          [start + run / 2, high + upper / 2, back + 0.172, run, upper, 0.34],
          ...(fridge
            ? [
                [-W / 2 + 0.012, 1.31, back + 0.31, 0.024, 2.62, 0.62] as Solid,
                [start - 0.012, 1.31, back + 0.31, 0.024, 2.62, 0.62] as Solid,
                [(start - W / 2) / 2, 2.31, back + 0.31, 0.63, 0.62, 0.6] as Solid,
              ]
            : []),
        ]}
      />
      {H > 2.64 && (
        <Boxes
          m={kit.get("ceiling")}
          list={[[0, (H + 2.62) / 2, back + 0.17, W, H - 2.62, 0.34]]}
        />
      )}
      {fridge && (
        <Model
          name="kitchen/fridge"
          kit={kit}
          tint="#c9c5bf"
          position={[(start - W / 2) / 2, 0.02, back + 0.32]}
        />
      )}
      <Boxes
        m={stone}
        along="x"
        list={[
          [start + run / 2, top - 0.018, back + 0.31, run, 0.036, 0.62],
          [start + run / 2, (top + high) / 2, back + 0.008, run, high - top, 0.016],
        ]}
      />
      {/* Подсветка рабочей поверхности. */}
      <mesh position={[start + run / 2, high - 0.006, back + 0.3]}>
        <boxGeometry args={[run - 0.06, 0.012, 0.018]} />
        <primitive
          object={kit.get("matte", {
            color: "#fff3df",
            emissive: new T.Color("#ffc27a"),
            emissiveIntensity: 0.4 + lamp * 5,
          })}
          attach="material"
        />
      </mesh>
      <Boxes
        m={brass}
        cast={false}
        list={modules
          .filter((i) => i !== oven)
          .map((i): Solid => [at(i), 0.848, back + 0.592, m * 0.5, 0.012, 0.016])}
      />
      <Model
        name="kitchen/oven"
        kit={kit}
        position={[at(oven), 0.135, back + 0.305]}
        scale={[m / 0.6, 1.18, 0.98]}
      />
      <Boxes m={kit.get("black", { roughness: 0.4 })} list={[[at(oven), 0.47, back + 0.28, m - 0.01, 0.76, 0.5]]} />
      <Boxes m={kit.get("black")} list={[[at(oven), top + 0.004, back + 0.31, 0.56, 0.008, 0.48]]} />
      {[
        [-0.14, -0.1, 0.085],
        [0.14, -0.1, 0.07],
        [-0.14, 0.12, 0.07],
        [0.14, 0.12, 0.095],
      ].map(([x, z, r]) => (
        <mesh key={x + "," + z} position={[at(oven) + x, top + 0.0092, back + 0.31 + z]} rotation-x={-Math.PI / 2}>
          <ringGeometry args={[r - 0.003, r, 40]} />
          <meshBasicMaterial color="#5a5550" />
        </mesh>
      ))}
      {/* Мойка: углубление показывают тёмное дно и стальные борта. */}
      <Boxes
        m={kit.get("steel", { roughness: 0.35 })}
        cast={false}
        list={[
          [at(sink), top + 0.002, back + 0.32, 0.5, 0.006, 0.012],
          [at(sink), top + 0.002, back + 0.12, 0.5, 0.006, 0.012],
          [at(sink), top + 0.002, back + 0.53, 0.5, 0.006, 0.012],
          [at(sink) - 0.25, top + 0.002, back + 0.325, 0.012, 0.006, 0.42],
          [at(sink) + 0.25, top + 0.002, back + 0.325, 0.012, 0.006, 0.42],
        ]}
      />
      <Boxes
        m={kit.get("dark", { color: "#4b4743", roughness: 0.3, metalness: 0.8 })}
        cast={false}
        list={[[at(sink), top + 0.001, back + 0.325, 0.49, 0.002, 0.4]]}
      />
      <Model
        name="kitchen/faucet"
        kit={kit}
        tint="#d9ad68"
        position={[at(sink), top, back + 0.14]}
      />
      <Vase kit={kit} position={[at(Math.min(n - 1, sink + 1)) - 0.12, top, back + 0.2]} scale={0.95} />
      <group position={[at(n - 1) + 0.02, top, back + 0.18]}>
        {[0.075, 0.062, 0.05].map((r, i) => (
          <group key={r} position-x={(i - 1) * 0.145}>
            <Turned
              points={[
                [0, 0],
                [r, 0],
                [r, 0.17 - i * 0.03],
                [0, 0.17 - i * 0.03],
              ]}
              m={kit.get("white", { color: "#e6dccb" })}
            />
            <Turned
              points={[
                [0, 0],
                [r + 0.004, 0],
                [r + 0.004, 0.018],
                [0, 0.018],
              ]}
              m={kit.get("oak")}
              position-y={0.17 - i * 0.03}
            />
          </group>
        ))}
      </group>
      <group position={[at(sink + 1 === oven ? oven : sink) + 0.36, top + 0.16, back + 0.045]} rotation-x={-0.16}>
        <Boxes m={kit.get("oak")} list={[[0, 0, 0, 0.24, 0.32, 0.02]]} />
      </group>
    </group>
  );
}
function Table({ s, kit }: Piece) {
  if (s.width > 1.4) return <Model name="furniture/table_fir" kit={kit} />;
  return (
    <group>
      <Turned
        points={[
          [0, 0.7],
          [0.5, 0.7],
          [0.545, 0.715],
          [0.55, 0.735],
          [0.545, 0.752],
          [0.53, 0.76],
          [0, 0.76],
        ]}
        m={kit.get("stone")}
      />
      <Turned
        points={[
          [0, 0],
          [0.24, 0],
          [0.245, 0.02],
          [0.21, 0.35],
          [0.235, 0.7],
        ]}
        m={kit.get("darkStone")}
      />
      <Turned
        points={[
          [0, 0],
          [0.08, 0],
          [0.17, 0.055],
          [0.185, 0.085],
          [0.17, 0.08],
          [0.08, 0.02],
          [0, 0.015],
        ]}
        m={kit.get("walnut")}
        position-y={0.76}
      />
      {[0, 1, 2, 3, 4].map((i) => (
        <mesh
          key={i}
          castShadow
          position={[
            i < 4 ? Math.cos(i * 1.57) * 0.062 : 0.01,
            0.82 + (i === 4 ? 0.05 : 0),
            i < 4 ? Math.sin(i * 1.57) * 0.062 : 0,
          ]}
        >
          <sphereGeometry args={[0.042, 20, 16]} />
          <primitive object={kit.get("matte", { color: "#d9812f", roughness: 0.5 })} attach="material" />
        </mesh>
      ))}
    </group>
  );
}
function Sofa({ s, kit }: Piece) {
  const k = s.width / 2.18;
  return (
    <group>
      <Model name="furniture/sofa_leather" kit={kit} tint="#f3e6d3" change={{ roughness: 0.9 }} scale={[k, 1, 1]} />
      <Model name="furniture/pillow_linen" kit={kit} position={[-0.66 * k, 0.48, -0.1]} rotation={[-0.35, 0.25, 0]} />
      <Model name="furniture/pillow_woven" kit={kit} tint="#c27a4e" position={[-0.36 * k, 0.48, -0.04]} rotation={[-0.42, -0.12, 0.06]} scale={0.92} />
      <Model name="furniture/pillow_woven" kit={kit} position={[0.68 * k, 0.48, -0.1]} rotation={[-0.35, -0.3, 0]} />
      <group position={[0.3 * k, 0.497, 0.2]}>
        <Cloth w={0.52} d={0.74} drop={0.3} sides={1} thick={0.012} m={kit.get("boucle", { color: "#dcc7a8", side: T.DoubleSide })} />
      </group>
    </group>
  );
}
function Coffee({ kit }: Piece) {
  return (
    <group>
      <Model name="furniture/coffee_round" kit={kit} scale={[0.76, 0.8, 0.76]} />
      <Books kit={kit} position={[-0.17, 0.42, 0.1]} rotation-y={0.4} />
      <Vase kit={kit} position={[0.16, 0.42, -0.08]} scale={0.85} />
      <Turned
        points={[
          [0, 0],
          [0.05, 0],
          [0.1, 0.035],
          [0.095, 0.035],
          [0.05, 0.01],
          [0, 0.01],
        ]}
        m={kit.get("darkStone")}
        position={[0.12, 0.42, 0.22]}
      />
    </group>
  );
}
function Television({ kit, s, H }: Piece) {
  const back = -s.depth / 2;
  return (
    <group>
      {/* Панель из реек за телевизором. */}
      <Boxes m={kit.get("dark", { color: "#2f2620" })} list={[[0, H / 2, back + 0.004, 1.98, H - 0.02, 0.008]]} cast={false} />
      <Boxes
        m={kit.get("walnut")}
        list={Array.from({ length: 36 }, (_, i): Solid => [
          -0.96 + i * 0.0549,
          H / 2,
          back + 0.02,
          0.034,
          H - 0.03,
          0.028,
        ])}
      />
      {/* Подвесная тумба: корпус, фасады с зазорами и каменная крышка. */}
      <Boxes
        m={kit.get("walnut")}
        along="x"
        list={[
          [0, 0.38, back + 0.21, 1.8, 0.32, 0.38],
          ...[-0.6, 0, 0.6].map((x): Solid => [x, 0.38, back + 0.411, 0.594, 0.31, 0.02]),
        ]}
      />
      <Boxes m={kit.get("darkStone")} along="x" list={[[0, 0.553, back + 0.215, 1.84, 0.026, 0.43]]} />
      <Boxes m={kit.get("black", { roughness: 0.32 })} list={[[0, 1.24, back + 0.06, 1.4, 0.8, 0.035]]} />
      <Boxes m={kit.get("black", { color: "#08090b", roughness: 0.07 })} list={[[0, 1.243, back + 0.0785, 1.385, 0.782, 0.003]]} cast={false} />
      <Books kit={kit} position={[-0.52, 0.566, back + 0.24]} rotation-y={0.1} />
      <Model name="furniture/vase" kit={kit} tint="#d8c6ad" position={[0.62, 0.566, back + 0.22]} />
    </group>
  );
}
function Bed({ s, kit }: Piece) {
  if (s.width > 1.2) {
    const w = s.width;
    return (
      <group>
        {/* Мягкая панель за изголовьем во всю ширину с тумбами. */}
        <Model name="bedroom/bed_oak" kit={kit} scale={[w / 1.5, 1, 1]} />
        <group position={[0, 0.555, 0.35]}>
          <Cloth w={w - 0.1} d={1.36} drop={0.3} m={kit.get("linen", { color: "#e8dcc8", side: T.DoubleSide })} thick={0.035} />
        </group>
        <group position={[0, 0.6, 0.66]}>
          <Cloth w={w - 0.04} d={0.5} drop={0.3} sides={2} m={kit.get("boucle", { color: "#b98a63", side: T.DoubleSide })} thick={0.014} />
        </group>
        {[-1, 1].map((i) => (
          <Model key={i} name="furniture/pillow_woven" kit={kit} tint="#efe4d3" position={[i * w * 0.23, 0.62, -0.5]} rotation={[-0.62, i * -0.08, 0]} scale={[1.25, 1.05, 1.2]} />
        ))}
        <Model name="furniture/pillow_linen" kit={kit} position={[0.03, 0.62, -0.33]} rotation={[-0.68, 0.1, 0]} scale={0.88} />
      </group>
    );
  }
  const { width: w, depth: d } = s;
  return (
    <group>
      <Boxes
        m={kit.get("oak")}
        list={[
          [0, 0.45, -d / 2 + 0.02, w, 0.9, 0.04],
          [0, 0.24, 0.02, w, 0.2, d - 0.04],
          [0, 0.3, d / 2 - 0.02, w, 0.36, 0.036],
        ]}
      />
      <Boxes m={kit.get("dark")} list={[-1, 1].flatMap((x) => [-1, 1].map((z): Solid => [x * (w / 2 - 0.05), 0.07, z * (d / 2 - 0.06), 0.05, 0.14, 0.05]))} />
      <group position={[0, 0.44, 0.01]}>
        <Cloth w={w - 0.1} d={d - 0.14} drop={0.09} m={kit.get("linen", { color: "#f4efe6", side: T.DoubleSide })} />
      </group>
      <group position={[0, 0.475, 0.28]}>
        <Cloth w={w - 0.02} d={d - 0.8} drop={0.2} m={kit.get("linen", { color: "#a9b196", side: T.DoubleSide })} thick={0.04} />
      </group>
      <Model name="furniture/pillow_woven" kit={kit} tint="#f6efe2" position={[0, 0.5, -d / 2 + 0.3]} rotation={[-0.95, 0, 0]} scale={[1.4, 1, 1.1]} />
      <Model name="furniture/pillow_woven" kit={kit} tint="#d98f62" position={[0.16, 0.52, -d / 2 + 0.48]} rotation={[-0.75, -0.2, 0]} scale={0.7} />
      <Model name="bedroom/teddy" kit={kit} position={[-0.2, 0.52, -d / 2 + 0.52]} rotation-y={0.3} scale={0.8} />
    </group>
  );
}
function Wardrobe({ s, kit, H }: Piece) {
  const h = Math.min(2.45, H - 0.02),
    n = Math.max(2, Math.round(s.width / 0.5)),
    m = s.width / n;
  const walnut = kit.get("walnut");
  return (
    <group>
      <Boxes m={kit.get("dark")} list={[[0, 0.035, -0.02, s.width - 0.02, 0.07, s.depth - 0.06]]} />
      <Boxes m={walnut} list={[[0, h / 2 + 0.035, -0.012, s.width, h - 0.07, s.depth - 0.024]]} />
      <Boxes
        m={walnut}
        list={Array.from({ length: n }, (_, i): Solid => [
          -s.width / 2 + m * (i + 0.5),
          h / 2 + 0.035,
          s.depth / 2 - 0.011,
          m - 0.005,
          h - 0.08,
          0.022,
        ]).filter((_, i) => !(n > 2 && i === Math.floor(n / 2)))}
      />
      {n > 2 && (
        <Boxes
          m={kit.get("mirror")}
          cast={false}
          list={[[-s.width / 2 + m * (Math.floor(n / 2) + 0.5), h / 2 + 0.035, s.depth / 2 - 0.011, m - 0.005, h - 0.08, 0.022]]}
        />
      )}
      <Boxes
        m={kit.get("brass")}
        cast={false}
        list={Array.from({ length: n }, (_, i): Solid => [
          -s.width / 2 + m * (i + (i % 2 ? 0.08 : 0.92)),
          1.08,
          s.depth / 2 + 0.008,
          0.012,
          0.42,
          0.016,
        ])}
      />
    </group>
  );
}
function Desk({ s, kit }: Piece) {
  return (
    <group>
      <Model name="bedroom/desk" kit={kit} scale={[s.width / 1.57, 0.98, s.depth / 0.72]} />
      <Model name="furniture/lamp_small" kit={kit} position={[-s.width / 2 + 0.17, 0.745, -0.1]} scale={0.95} />
      <Books kit={kit} position={[0.02, 0.745, -0.08]} rotation-y={0.2} />
      <Model name="bedroom/train" kit={kit} position={[s.width / 2 - 0.2, 0.745, -0.02]} rotation-y={1.1} scale={0.8} />
      <Model name="furniture/dining_chair" kit={kit} position={[0, 0, s.depth / 2 + 0.05]} rotation-y={Math.PI} scale={0.88} />
    </group>
  );
}
function Vanity({ s, kit, lamp }: Piece) {
  const w = s.width,
    // У узкой тумбы в туалете раковина и зеркало меньше, иначе они уходят в стену.
    k = Math.min(1, w / 0.6),
    back = -s.depth / 2;
  return (
    <group>
      <Boxes m={kit.get("walnut")} along="x" list={[
        [0, 0.6, 0, w, 0.36, s.depth],
        [0, 0.69, s.depth / 2 + 0.002, w - 0.012, 0.17, 0.016],
        [0, 0.51, s.depth / 2 + 0.002, w - 0.012, 0.17, 0.016],
      ]} />
      <Boxes m={kit.get("stone")} list={[[0, 0.795, 0, w + 0.01, 0.03, s.depth + 0.01]]} />
      <Turned
        points={[
          [0, 0.012],
          [0.1, 0.015],
          [0.165, 0.05],
          [0.19, 0.115],
          [0.2, 0.12],
          [0.2, 0.105],
          [0.17, 0.03],
          [0.12, 0],
          [0, 0],
        ]}
        m={kit.get("white", { color: "#f4f1ea", roughness: 0.18, side: T.DoubleSide })}
        position={[0, 0.81, 0.02]}
        scale={k}
      />
      <Model name="kitchen/faucet" kit={kit} tint="#d9ad68" position={[0, 0.81, back + 0.07]} scale={[0.75, 0.72, 0.75]} />
      {/* Зеркало с подсветкой по контуру. */}
      <mesh position={[0, 1.55, back + 0.012]} rotation-x={Math.PI / 2}>
        <cylinderGeometry args={[0.385 * k, 0.385 * k, 0.016, 64]} />
        <primitive
          object={kit.get("matte", {
            color: "#fff2dd",
            emissive: new T.Color("#ffd9a3"),
            emissiveIntensity: 0.5 + lamp * 4,
          })}
          attach="material"
        />
      </mesh>
      <mesh position={[0, 1.55, back + 0.026]} rotation-x={Math.PI / 2}>
        <cylinderGeometry args={[0.36 * k, 0.36 * k, 0.02, 64]} />
        <primitive object={kit.get("mirror")} attach="material" />
      </mesh>
      <Model name="bathroom/towels" kit={kit} position={[w / 2 - 0.17, 0.12, 0.02]} scale={0.38} />
      <Boxes m={kit.get("brass")} list={[[0, 0.115, 0, w - 0.06, 0.012, s.depth - 0.08], [-w / 2 + 0.03, 0.26, back + 0.03, 0.014, 0.32, 0.014], [w / 2 - 0.03, 0.26, back + 0.03, 0.014, 0.32, 0.014]]} />
      <Turned points={[[0, 0], [0.032, 0], [0.032, 0.12], [0.012, 0.135], [0.012, 0.165], [0, 0.165]]} m={kit.get("darkStone")} position={[w / 2 - 0.1, 0.81, back + 0.1]} />
      <Model name="furniture/vase" kit={kit} tint="#cdb898" position={[-w / 2 + 0.09, 0.81, back + 0.1]} scale={0.7} />
    </group>
  );
}
function Bath({ s, kit }: Piece) {
  return (
    <group>
      <Model name="bathroom/bath" kit={kit} scale={[s.width / 1.7, 1, 1]} />
      <Model name="bathroom/faucet" kit={kit} tint="#d9ad68" position={[s.width * 0.22, 0.78, -s.depth / 2 - 0.02]} />
      <group position={[-s.width * 0.24, 0.575, 0.02]}>
        <Cloth w={0.4} d={0.66} drop={0.2} sides={1} thick={0.01} m={kit.get("boucle", { color: "#efe4d2", side: T.DoubleSide })} />
      </group>
    </group>
  );
}
function Shower({ s, kit }: Piece) {
  const { width: w, depth: d } = s;
  return (
    <group>
      <Boxes m={kit.get("white")} list={[[0, 0.025, 0, w, 0.05, d]]} />
      <Boxes m={kit.get("steel")} cast={false} list={[[0, 0.052, -d / 2 + 0.12, w * 0.6, 0.004, 0.06]]} />
      <mesh position={[0, 1.05, d / 2 - 0.02]}>
        <boxGeometry args={[w - 0.02, 2, 0.01]} />
        <primitive object={kit.get("glass")} attach="material" />
      </mesh>
      <Boxes
        m={kit.get("brass")}
        list={[
          [0, 2.055, d / 2 - 0.02, w, 0.02, 0.024],
          [-w / 2 + 0.01, 1.05, d / 2 - 0.02, 0.02, 2, 0.024],
          [w / 2 - 0.01, 1.05, d / 2 - 0.02, 0.02, 2, 0.024],
          [0, 1.55, -d / 2 + 0.04, 0.02, 1.2, 0.02],
          [0, 2.14, -d / 2 + 0.2, 0.02, 0.02, 0.34],
        ]}
      />
      <Turned points={[[0, 0], [0.13, 0], [0.13, 0.012], [0, 0.03]]} m={kit.get("brass")} position={[0, 2.1, -d / 2 + 0.36]} />
      <Model name="bathroom/faucet" kit={kit} tint="#d9ad68" position={[0, 1.05, -d / 2 + 0.01]} />
    </group>
  );
}
/** Напольный котёл с дымоходом до потолка. */
function Boiler({ s, kit, H }: Piece) {
  const { width: w, depth: d, h } = s,
    flue = -d * 0.2;
  return (
    <group>
      <Boxes m={kit.get("dark")} list={[[0, 0.03, 0, w - 0.06, 0.06, d - 0.06]]} />
      <Boxes m={kit.get("white")} list={[[0, h / 2 + 0.03, 0, w, h - 0.06, d]]} />
      <Boxes m={kit.get("dark")} cast={false} list={[[0, h - 0.17, d / 2, w * 0.7, 0.14, 0.012]]} />
      <Boxes m={kit.get("steel")} cast={false} list={[[0, h * 0.42, d / 2, w * 0.5, 0.012, 0.03]]} />
      <Turned points={[[0, 0], [0.08, 0], [0.08, H - h], [0, H - h]]} m={kit.get("steel")} position={[0, h, flue]} />
    </group>
  );
}
/** Бак с горячей водой. */
function Tank({ s, kit }: Piece) {
  const r = s.width / 2 - 0.02,
    { h } = s;
  return (
    <group>
      <Turned points={[[0, 0.06], [r, 0.06], [r, h - 0.1], [r * 0.8, h - 0.02], [0, h]]} m={kit.get("white")} />
      <Turned points={[[0, 0], [r * 0.8, 0], [r * 0.8, 0.06], [0, 0.06]]} m={kit.get("dark")} />
      <Turned points={[[r, 0], [r + 0.006, 0], [r + 0.006, 0.03], [r, 0.03]]} m={kit.get("steel")} position-y={h * 0.72} />
      <Turned points={[[0, 0], [0.025, 0], [0.025, 0.16], [0, 0.16]]} m={kit.get("steel")} position={[0, h - 0.01, 0]} />
    </group>
  );
}
const pieces: Record<string, (p: Piece) => ReactNode> = {
  kitchen: (p) => <Kitchen {...p} />,
  table: (p) => <Table {...p} />,
  chair: ({ kit }) => <Model name="furniture/dining_chair" kit={kit} tint="#ffe6c8" />,
  sofa: (p) => <Sofa {...p} />,
  coffee: (p) => <Coffee {...p} />,
  tv: (p) => <Television {...p} />,
  bed: (p) => <Bed {...p} />,
  wardrobe: (p) => <Wardrobe {...p} />,
  desk: (p) => <Desk {...p} />,
  vanity: (p) => <Vanity {...p} />,
  bath: (p) => <Bath {...p} />,
  shower: (p) => <Shower {...p} />,
  boiler: (p) => <Boiler {...p} />,
  tank: (p) => <Tank {...p} />,
  toilet: ({ kit, s }) => <Model name="bathroom/toilet" kit={kit} position={[0, 0.05, -s.depth / 2 + 0.265]} />,
  nightstand: ({ kit }) => <Model name="bedroom/nightstand" kit={kit} scale={[1, 0.98, 0.9]} />,
  armchair: ({ kit }) => <Model name="furniture/lounge_chair" kit={kit} />,
  plant: ({ kit, s }) => (
    <Model name={s.width < 0.48 ? "furniture/plant_pothos" : "furniture/plant_monstera"} kit={kit} scale={s.width < 0.48 ? 0.72 : 0.95} rotation-y={1.2} />
  ),
  shoes: ({ kit, s }) => (
    <group>
      <Model name="furniture/shoe_cabinet" kit={kit} tint="#d9b48c" position-z={-0.005} scale={[1, 0.72, 1]} />
      <Model name="furniture/tray" kit={kit} position={[0.12, 0.925, 0]} scale={0.6} />
      <Mirror kit={kit} z={-s.depth / 2 + 0.012} />
    </group>
  ),
  shelf: ({ kit }) => (
    <group>
      <Model name="bedroom/toy_shelf" kit={kit} tint="#f3ead9" />
      <Model name="bedroom/teddy" kit={kit} position={[-0.2, 0.62, 0]} scale={0.7} rotation-y={0.2} />
      <Books kit={kit} position={[0.2, 0.62, -0.02]} />
      <Model name="bedroom/train" kit={kit} position={[0.15, 0.68, 0.02]} rotation-y={1.4} scale={0.85} />
    </group>
  ),
};
function Mirror({ kit, z }: { kit: Materials; z: number }) {
  return (
    <group position={[0, 1.62, z]} rotation-x={Math.PI / 2}>
      <mesh>
        <cylinderGeometry args={[0.36, 0.36, 0.018, 64]} />
        <primitive object={kit.get("brass")} attach="material" />
      </mesh>
      <mesh position-y={0.008}>
        <cylinderGeometry args={[0.345, 0.345, 0.018, 64]} />
        <primitive object={kit.get("mirror")} attach="material" />
      </mesh>
    </group>
  );
}
/** Абстрактная картина: крупные мягкие пятна в цветах интерьера. */
const paintings = new Map<number, T.Texture>();
function painting(seed: number) {
  let t = paintings.get(seed);
  if (t) return t;
  const c = document.createElement("canvas");
  c.width = 384;
  c.height = 512;
  const x = c.getContext("2d")!;
  let n = seed * 7919 + 13;
  const rnd = () => (n = (n * 16807) % 2147483647) / 2147483647;
  x.fillStyle = "#dcd2c0";
  x.fillRect(0, 0, 384, 512);
  const tones = ["#b4643f", "#2f2a26", "#c9a577", "#7d7f63", "#d9c3a2", "#8a4a30"];
  for (let i = 0; i < 5; i++) {
    x.fillStyle = tones[(seed + i) % tones.length];
    x.globalAlpha = 0.9;
    x.beginPath();
    const cx = 80 + rnd() * 224,
      cy = 90 + i * 80 + rnd() * 40,
      r = 50 + rnd() * 70;
    for (let a = 0; a <= 6.3; a += 0.1)
      x.lineTo(
        cx + Math.cos(a) * r * (1 + 0.16 * Math.sin(a * 2 + seed + i)),
        cy + Math.sin(a) * r * (0.72 + 0.14 * Math.cos(a * 3 + i)),
      );
    x.fill();
  }
  x.globalAlpha = 0.07;
  for (let i = 0; i < 5000; i++) {
    x.fillStyle = rnd() > 0.5 ? "#fff" : "#000";
    x.fillRect(rnd() * 384, rnd() * 512, 2, 1);
  }
  t = new T.CanvasTexture(c);
  t.colorSpace = T.SRGBColorSpace;
  t.anisotropy = 8;
  paintings.set(seed, t);
  return t;
}
function Picture({ kit, seed, w, h, ...group }: Group & { kit: Materials; seed: number; w: number; h: number }) {
  return (
    <group {...group}>
      <Boxes m={kit.get("oak")} list={[[0, 0, 0.012, w, h, 0.024]]} />
      <Boxes m={kit.get("matte", { color: "#f8f3ea" })} list={[[0, 0, 0.0235, w - 0.03, h - 0.03, 0.004]]} cast={false} />
      <mesh position-z={0.0262}>
        <planeGeometry args={[w * 0.74, h * 0.76]} />
        <primitive object={kit.get("matte", { map: painting(seed) , color: "#ffffff" })} attach="material" />
      </mesh>
    </group>
  );
}
function Fixtures({ a, r, kit, H, lamp, open }: { a: Layout; r: Room; kit: Materials; H: number; lamp: number; open: boolean }) {
  const lamps = lampsOf(a, r, H);
  return lamps.map((l, i) =>
    l.kind === "pendant" ? (
      <group key={i} position={[l.x, 0, l.z]}>
        <mesh position-y={(H + 1.9) / 2}>
          <cylinderGeometry args={[0.006, 0.006, H - 1.9, 8]} />
          <primitive object={kit.get("dark")} attach="material" />
        </mesh>
        <Turned points={[[0, 0], [0.06, 0], [0.06, 0.02], [0, 0.03]]} m={kit.get("dark")} position-y={H - 0.03} />
        <Lantern y={1.76} lamp={lamp} kit={kit} />
      </group>
    ) : l.kind === "ceiling" ? open ? null : (
      <group key={i} position={[l.x, H, l.z]}>
        <mesh position-y={-0.03}>
          <cylinderGeometry args={[0.19, 0.19, 0.06, 48]} />
          <primitive object={kit.get("brass")} attach="material" />
        </mesh>
        <mesh position-y={-0.045}>
          <cylinderGeometry args={[0.178, 0.178, 0.05, 48]} />
          <primitive
          object={kit.get("matte", {
            color: "#fff4e2",
            emissive: new T.Color("#ffd9a6"),
            emissiveIntensity: 0.15 + lamp * 2.6,
          })}
          attach="material"
        />
        </mesh>
      </group>
    ) : l.kind === "table" ? (
      <group key={i} position={[l.x, 0.5, l.z]}>
        <Turned
          points={[
            [0, 0],
            [0.07, 0],
            [0.095, 0.05],
            [0.09, 0.12],
            [0.035, 0.2],
            [0.018, 0.25],
            [0, 0.25],
          ]}
          m={kit.get("darkStone")}
        />
        <Turned
          points={[
            [0.155, 0.23],
            [0.12, 0.43],
          ]}
          m={kit.get("linen", {
            color: "#fff1dc",
            side: T.DoubleSide,
            emissive: new T.Color("#ffc78a"),
            emissiveIntensity: lamp * 1.3,
          })}
        />
      </group>
    ) : null,
  );
}
/** Бумажный подвес с рёбрами, как на главной странице. */
function Lantern({ y, lamp, kit }: { y: number; lamp: number; kit: Materials }) {
  const points = useMemo(
    () =>
      Array.from({ length: 65 }, (_, i): [number, number] => {
        const t = i / 64,
          v = Math.cos(t * Math.PI);
        return [
          Math.max(0.05, 0.36 * Math.sqrt(1 - v * v) + 0.004 * Math.abs(Math.sin(t * Math.PI * 12))),
          -v * 0.15,
        ];
      }),
    [],
  );
  return (
    <>
      <Turned
        points={points}
        m={kit.get("matte", {
          color: "#f6e8cf",
          side: T.DoubleSide,
          emissive: new T.Color("#ffb865"),
          emissiveIntensity: 0.12 + lamp * 1.25,
        })}
        position-y={y}
      />
      <mesh position-y={y - 0.152}>
        <cylinderGeometry args={[0.052, 0.052, 0.012, 24]} />
        <primitive object={kit.get("dark")} attach="material" />
      </mesh>
    </>
  );
}
/** Ковры и картины: их место зависит от расставленной мебели. */
function Decor({ a, r, f, kit, seed, open }: { a: Layout; r: Room; f: Floor; kit: Materials; seed: number; open: boolean }) {
  const find = (tag: string) => a.spots.find((s) => s.tag === tag);
  const out: ReactNode[] = [];
  const sofa = find("sofa"),
    coffee = find("coffee"),
    bed = find("bed"),
    b = bounds(r.contour);
  if (sofa && coffee) {
    // Ковёр не должен выйти за стены и под кухню.
    const across = Math.abs(Math.sin(sofa.turn)) > 0.5;
    const w = Math.min(2.7, (across ? b.h : b.w) / 1000 - 0.5),
      d = Math.min(2.3, (across ? b.w : b.h) / 1000 - 0.9);
    out.push(
      <group key="rug" position={[(coffee.x + (sofa.x - coffee.x) * 0.22) / 1000, 0.001, (coffee.y + (sofa.y - coffee.y) * 0.22) / 1000]} rotation-y={sofa.turn}>
        <Rug kit={kit} w={w} d={d} />
      </group>,
    );
  }
  if (bed) {
    const wide = bed.width > 1.2,
      dx = Math.sin(bed.turn),
      dz = Math.cos(bed.turn);
    const w = wide ? Math.min(2.5, a.w - 0.4) : 1.3,
      d = wide ? 1.7 : 1.7;
    const x = wide ? bed.x + dx * 500 : b.x + b.w / 2 + dx * 100,
      y = wide ? bed.y + dz * 500 : b.y + b.h / 2 + dz * 100;
    out.push(
      <group key="rug" position={[x / 1000, 0.001, y / 1000]} rotation-y={bed.turn}>
        {wide ? <Rug kit={kit} w={w} d={d} /> : <Round kit={kit} />}
      </group>,
    );
    const back = (bed.depth / 2) * 1000 + 26,
      wall = { x: bed.x - dx * back, y: bed.y - dz * back };
    // Над изголовьем может быть окно: тогда картин нет.
    const window = openings(f).some(
      (p) =>
        p.kind !== "wall" &&
        Math.abs(p.x - wall.x) < p.w / 2 + (dz ? 700 : 300) &&
        Math.abs(p.y - wall.y) < p.d / 2 + (dz ? 300 : 700),
    );
    if (!window) out.push(
      <OnWall open={open} key="art" position={[(bed.x - dx * back) / 1000, 1.62, (bed.y - dz * back) / 1000]} rotation-y={bed.turn}>
        <Picture kit={kit} seed={seed + 2} w={wide ? 0.62 : 0.42} h={wide ? 0.82 : 0.55} position-x={wide ? -0.38 : 0} />
        {wide && <Picture kit={kit} seed={seed + 3} w={0.62} h={0.82} position-x={0.38} />}
      </OnWall>,
    );
  }
  const spare = walls(a, r, f);
  if (spare && /living|hall|kitchen/i.test(r.type))
    out.push(
      <OnWall open={open} key="gallery" position={[spare.x, 1.55, spare.z]} rotation-y={spare.turn}>
        <Picture kit={kit} seed={seed} w={0.72} h={0.96} />
      </OnWall>,
    );
  return out;
}
/** Середина самого длинного свободного участка стены: без проёмов и высокой мебели. */
function walls(a: Layout, r: Room, f: Floor) {
  let best: { x: number; z: number; turn: number; l: number } | null = null;
  const holes = f.openings.map((o) => {
    const w = f.walls.find((w) => w.id === o.wallId)!,
      n = f.nodes.find((n) => n.id === w.from)!,
      m = f.nodes.find((n) => n.id === w.to)!;
    const l = Math.hypot(m.x - n.x, m.y - n.y),
      at = (o.offsetMm + o.widthMm / 2) / l;
    return { x: n.x + (m.x - n.x) * at, y: n.y + (m.y - n.y) * at, half: o.widthMm / 2 + 250 };
  });
  r.contour.forEach((p, i) => {
    const q = r.contour[(i + 1) % r.contour.length],
      l = Math.hypot(q.x - p.x, q.y - p.y),
      ux = (q.x - p.x) / l,
      uy = (q.y - p.y) / l;
    const busy = [
      ...holes.map((h) => ({ ...h, off: 260 })),
      ...a.spots.filter((s) => s.h > 0.95 || s.tag === "tv" || s.tag === "bed" || s.tag === "kitchen" || s.tag === "vanity").map((s) => ({ x: s.x, y: s.y, half: (Math.abs(ux) > 0.5 ? s.w : s.d) / 2 + 80, off: (Math.abs(ux) > 0.5 ? s.d : s.w) / 2 + 120 })),
    ]
      .filter((o) => Math.abs((o.x - p.x) * -uy + (o.y - p.y) * ux) < o.off)
      .map((o) => ({ at: (o.x - p.x) * ux + (o.y - p.y) * uy, half: o.half }))
      .sort((x, y) => x.at - y.at);
    let last = 0;
    for (const o of [...busy, { at: l, half: 0 }]) {
      const free = o.at - o.half - last;
      if (free > 900 && free > (best?.l || 0)) {
        const mid = last + free / 2,
          x = p.x + ux * mid,
          y = p.y + uy * mid;
        const cx = r.anchor.x - x,
          cy = r.anchor.y - y,
          side = Math.sign(-uy * cx + ux * cy) || 1;
        best = { x: (x - uy * side * 2) / 1000, z: (y + ux * side * 2) / 1000, turn: Math.atan2(-uy * side, ux * side), l: free };
      }
      last = Math.max(last, o.at + o.half);
    }
  });
  return best as { x: number; z: number; turn: number; l: number } | null;
}
function Rug({ kit, w, d }: { kit: Materials; w: number; d: number }) {
  return (
    <Boxes m={kit.get("boucle", { color: "#cdb795" })} list={[[0, 0.011, 0, w, 0.022, d]]} />
  );
}
function Round({ kit }: { kit: Materials }) {
  return (
    <Turned
      points={[
        [0.62, 0],
        [0.625, 0.012],
        [0.61, 0.02],
        [0, 0.02],
      ]}
      m={kit.get("boucle", { color: "#e6d6bd" })}
    />
  );
}
export function Interior({
  a,
  r,
  f,
  kit,
  lamp,
  seed,
  open,
}: {
  a: Layout;
  r: Room;
  f: Floor;
  kit: Materials;
  lamp: number;
  seed: number;
  /** Комната видна сверху: потолка и потолочных светильников нет. */
  open: boolean;
}) {
  const H = f.heightMm / 1000;
  return (
    <>
      {a.spots.map((s, i) => (
        <group key={i} position={[s.x / 1000, 0, s.y / 1000]} rotation-y={s.turn}>
          {pieces[s.tag]?.({ s, kit, H, lamp })}
        </group>
      ))}
      <Fixtures a={a} r={r} kit={kit} H={H} lamp={lamp} open={open} />
      <Decor a={a} r={r} f={f} kit={kit} seed={seed} open={open} />
    </>
  );
}
