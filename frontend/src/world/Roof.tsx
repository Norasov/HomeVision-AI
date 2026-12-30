import { useEffect, useMemo } from "react";
import * as T from "three";
import type { Look } from "../appearance";
import { skin } from "../facade";
import type { Face, RoofModel } from "../roof";
import { finish, type Materials } from "./materials";

/** Две полосы фальцевой кровли на метр. Карта общая для всех скатов. */
let seams: T.CanvasTexture | undefined;
function seamTexture() {
  if (seams) return seams;
  const canvas = document.createElement("canvas");
  canvas.width = 256;
  canvas.height = 4;
  const ctx = canvas.getContext("2d")!;
  ctx.fillStyle = "#eee";
  ctx.fillRect(0, 0, 256, 4);
  for (const x of [0, 128]) {
    ctx.fillStyle = "#777";
    ctx.fillRect(x, 0, 5, 4);
    ctx.fillStyle = "#fff";
    ctx.fillRect(x + 5, 0, 4, 4);
  }
  seams = new T.CanvasTexture(canvas);
  seams.wrapS = seams.wrapT = T.RepeatWrapping;
  seams.colorSpace = T.SRGBColorSpace;
  seams.anisotropy = 8;
  return seams;
}

/** Стенки чердака в одной плоскости с отделкой стен. В расчёте крыши они утоплены на 10 мм. */
function flush({ faces, bounds }: RoofModel): Face[] {
  const walls = faces.filter((f) => f.material === "wall"),
    points = walls.flatMap((f) => f.points);
  const shift = (k: 0 | 2, low: number, high: number) => {
    const from = Math.min(...points.map((p) => p[k])), to = Math.max(...points.map((p) => p[k]));
    // Без свеса стенка осталась бы снаружи кровли, поэтому там она на прежнем месте.
    const move = (gap: number) => (gap > 40 ? 10 + skin : 0);
    return (v: number) => (v === from ? v - move(from - low) : v === to ? v + move(high - to) : v);
  };
  const x = shift(0, bounds.west, bounds.east), z = shift(2, bounds.north, bounds.south);
  return walls.map((f) => ({ ...f, points: f.points.map(([a, h, b]) => [x(a), h, z(b)]) }));
}

/**
 * Грани выпуклые. Общие рёбра не сглаживаем, фальцы направлены по скату.
 * base — высота верха стен, м: от неё продолжаются ряды отделки на торцах.
 */
function surface(faces: Face[], material: Face["material"], base?: number) {
  const positions: number[] = [], uv: number[] = [], indices: number[] = [];
  for (const face of faces) {
    if (face.material !== material) continue;
    const start = positions.length / 3;
    const vertices = face.points.map(p => new T.Vector3(...p).multiplyScalar(0.001));
    const [a, b, c] = vertices;
    const normal = b.clone().sub(a).cross(c.clone().sub(a)).normalize();
    const across = new T.Vector3(normal.z, 0, -normal.x);
    if (across.lengthSq() < 1e-10) across.set(1, 0, 0);
    across.normalize();
    const along = normal.clone().cross(across);
    for (const v of vertices) {
      positions.push(v.x, v.y, v.z);
      if (base !== undefined && material === "wall") uv.push(Math.abs(normal.z) > 0.5 ? v.x : v.z, v.y + base);
      else uv.push(v.dot(across), v.dot(along));
    }
    for (let i = 2; i < vertices.length; i++) indices.push(start, start + i - 1, start + i);
  }
  const g = new T.BufferGeometry();
  g.setAttribute("position", new T.Float32BufferAttribute(positions, 3));
  g.setAttribute("uv", new T.Float32BufferAttribute(uv, 2));
  g.setIndex(indices);
  g.computeVertexNormals();
  return g;
}

export function Roof({ model, kit, look, base }: {
  model: RoofModel; kit: Materials;
  /** Отделка стиля. Без неё материалы прежние. */
  look?: Look;
  base?: number;
}) {
  const parts = useMemo(() => (["metal", "slope", "wall", "soffit"] as const)
    .filter(key => model.faces.some(f => f.material === key))
    .map(key => ({ key, geometry: surface(look && key === "wall" ? flush(model) : model.faces, key, look && base) })),
  [model, look, base]);
  useEffect(() => () => parts.forEach(p => p.geometry.dispose()), [parts]);
  const materials = look ? {
    metal: kit.get("dark", { color: look.roof.edge, roughness: 0.55 }),
    slope: finish(kit, look.roof.cover),
    wall: finish(kit, look.gable ?? look.wall),
    soffit: finish(kit, look.roof.soffit),
  } : {
    metal: kit.get("dark", { color: "#3a332d", roughness: 0.55 }),
    slope: kit.get("dark", { color: "#3a332d", roughness: 0.55, map: seamTexture() }),
    wall: kit.get("facade"),
    soffit: kit.get("walnut"),
  };
  return parts.map(({ key, geometry }) => (
    <mesh key={key} geometry={geometry} material={materials[key]} castShadow receiveShadow />
  ));
}
