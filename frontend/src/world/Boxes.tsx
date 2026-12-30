import { useEffect, useMemo } from "react";
import * as T from "three";
/** Центр и размеры ящика в метрах. */
export type Solid = [
  x: number,
  y: number,
  z: number,
  w: number,
  h: number,
  d: number,
];
/**
 * Несколько ящиков одной сеткой: одна команда рисования вместо десятков.
 * Координаты текстуры — в метрах, поэтому узор не растягивается.
 * along — ось, вдоль которой идут волокна дерева.
 */
type Alignment = "x" | "y" | "z" | "facade";
export function boxGeometry(list: Solid[], along: Alignment = "y") {
  const position: number[] = [],
    normal: number[] = [],
    uv: number[] = [],
    index: number[] = [];
  list.forEach(([cx, cy, cz, w, h, d], n) => {
    const half = [w / 2, h / 2, d / 2],
      centre = [cx, cy, cz];
    for (let axis = 0; axis < 3; axis++)
      for (const side of [-1, 1]) {
        const u = (axis + 1) % 3,
          v = (axis + 2) % 3,
          first = position.length / 3;
        for (const [a, b] of [
          [-1, -1],
          [1, -1],
          [1, 1],
          [-1, 1],
        ]) {
          const p = [0, 0, 0];
          p[axis] = side * half[axis];
          p[u] = a * half[u];
          p[v] = b * half[v];
          position.push(p[0] + centre[0], p[1] + centre[1], p[2] + centre[2]);
          const q = [0, 0, 0];
          q[axis] = side;
          normal.push(...q);
          // Сдвиг узора у каждого ящика свой, чтобы доски не повторялись.
          const grain = "xyz".indexOf(along);
          const [s, t] = grain === u ? [p[v], p[u]] : [p[u], p[v]];
          if (along === "facade" && axis !== 1) {
            // Единые координаты кладки для простенков и перемычек.
            const horizontal = axis === 0 ? 2 : 0;
            uv.push(p[horizontal] + centre[horizontal], p[1] + cy);
          } else uv.push(s + n * 0.37, t + n * 0.61);
        }
        index.push(
          ...(side > 0 ? [0, 1, 2, 0, 2, 3] : [0, 2, 1, 0, 3, 2]).map(
            (i) => i + first,
          ),
        );
      }
  });
  const g = new T.BufferGeometry();
  g.setAttribute("position", new T.Float32BufferAttribute(position, 3));
  g.setAttribute("normal", new T.Float32BufferAttribute(normal, 3));
  g.setAttribute("uv", new T.Float32BufferAttribute(uv, 2));
  g.setIndex(index);
  return g;
}
export function Boxes({
  list,
  m,
  along,
  cast = true,
}: {
  list: Solid[];
  m: T.Material;
  along?: Alignment;
  cast?: boolean;
}) {
  const key = JSON.stringify(list);
  const geometry = useMemo(
    () => boxGeometry(JSON.parse(key), along),
    [key, along],
  );
  useEffect(() => () => geometry.dispose(), [geometry]);
  return (
    <mesh geometry={geometry} material={m} castShadow={cast} receiveShadow />
  );
}
