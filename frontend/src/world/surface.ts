import * as T from "three";
import type { Plane } from "../facade.ts";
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
/** Поверхность из четырёхугольников: координаты, нормали, узор и карта освещения. */
export class Surface {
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
/**
 * Наружная отделка стены вокруг проёмов, размеры в мм. Узор отсчитывается от начала координат плана
 * и от пола первого этажа, поэтому ряды кирпича и досок совпадают на соседних стенах и этажах.
 */
export function skinGeometry(list: { plane: Plane; low: number; high: number; base: number }[]) {
  const s = new Surface();
  for (const { plane, low, high, base } of list) {
    const { axis, start, end, outside, normal } = plane;
    const at = (along: number, y: number, out = outside): [number, number, number] =>
      axis === "x" ? [along / 1000, y / 1000, out / 1000] : [out / 1000, y / 1000, along / 1000];
    const n = axis === "x" ? [0, 0, normal] : [normal, 0, 0];
    const holes = plane.openings.map((o) => ({
      from: o.start - start, to: o.end - start, low: o.low + base - low, high: o.high + base - low,
    }));
    for (const [a, b, c, d] of cutHoles(end - start, high - low, holes)) {
      const corners = [[a, c], [b, c], [b, d], [a, d]].map(([u, v]) => [start + u, low + v]);
      s.quad(corners.map(([u, v]) => at(u, v)), n,
        corners.map(([u, v]) => [u / 1000, v / 1000]), corners.map(() => [0, 0]));
    }
    // Верхнее ребро видно в разрезе: оно закрывает зазор между отделкой и стеной.
    const top = [[start, outside], [end, outside], [end, outside - normal * 20], [start, outside - normal * 20]];
    s.quad(top.map(([u, out]) => at(u, high, out)), [0, 1, 0],
      top.map(([u]) => [u / 1000, high / 1000]), top.map(() => [0, 0]));
  }
  return s.build();
}
