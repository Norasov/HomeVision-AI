import { useEffect, useMemo, useState } from "react";
import * as T from "three";
import type { BakeJob, BakeRoom, ProbeGrid, RGB, RoomLight } from "../bake";
import { bounds, pieces, type Floor, type Room } from "../geometry";
import type { Layout, Obstacle } from "../layout";
type Light = {
  sky: string;
  /** Направление на солнце: x — восток, y — вверх, z — юг. */
  sun: RGB;
  power: RGB;
  zenith: RGB;
  horizon: RGB;
  /** Яркость карты неба для улицы. */
  outside: number;
  /** Яркость неба за окном, если смотреть из комнаты. */
  window: number;
  lamps: number;
  /** Желаемая яркость стен: в комнате и на макете. Выдержку по ней подбирает сама камера. */
  key: [number, number];
  /** Выдержка камеры на улице. */
  exposure: number;
  backdrop: [string, string];
  /** Оттенок и яркость снимка города: сам снимок сделан вечером. */
  city: [string, number];
};
/** Поправка: небо за окном в расчёте ярче настоящего, иначе днём комнаты были бы тёмными. */
const windowGain = 3.4;
export const lights: Light[] = [
  {
    sky: "morning",
    sun: [0.86, 0.36, 0.36],
    power: [5.6, 4.4, 3.1],
    zenith: [0.62, 0.78, 1.05],
    horizon: [1.35, 1.12, 0.95],
    outside: 1.25,
    window: 1.15,
    lamps: 0.12,
    key: [0.31, 0.32],
    exposure: 0.8,
    backdrop: ["#f1e6d8", "#cdbba6"],
    city: ["#f3f0ee", 1.5],
  },
  {
    sky: "day",
    sun: [-0.42, 0.78, 0.46],
    power: [6.6, 6.1, 5.4],
    zenith: [0.72, 0.92, 1.25],
    horizon: [1.25, 1.27, 1.3],
    outside: 0.72,
    window: 1.25,
    lamps: 0,
    key: [0.34, 0.35],
    exposure: 0.8,
    backdrop: ["#eef0ef", "#c3c4bf"],
    city: ["#bcd6ff", 2.3],
  },
  {
    sky: "evening",
    sun: [-0.92, 0.33, 0.21],
    power: [6.2, 4.4, 2.7],
    zenith: [0.5, 0.55, 0.72],
    horizon: [1.2, 0.97, 0.76],
    outside: 0.62,
    window: 1.2,
    lamps: 0.7,
    key: [0.27, 0.27],
    exposure: 0.95,
    backdrop: ["#f1e3d0", "#c2a88c"],
    city: ["#ffffff", 1],
  },
  {
    sky: "night",
    sun: [0.5, 0.72, 0.48],
    power: [0.12, 0.16, 0.26],
    zenith: [0.012, 0.018, 0.04],
    horizon: [0.03, 0.035, 0.06],
    outside: 0.1,
    window: 0.35,
    lamps: 1,
    key: [0.17, 0.17],
    exposure: 1.7,
    backdrop: ["#2a2c38", "#0d0f16"],
    city: ["#2b3558", 1],
  },
];
export const sunVector = (l: Light) => new T.Vector3(...l.sun).normalize();
/** Все карты неба сняты с солнцем на отметке u = 0,6: поворот ставит его на место солнца сцены. */
export function skyRotation(l: Light) {
  const map = (0.6 - 0.5) * 2 * Math.PI,
    sun = Math.atan2(l.sun[2], l.sun[0]);
  return map - sun;
}

export type Lamp = {
  kind: "pendant" | "ceiling" | "table" | "strip" | "mirror";
  x: number;
  y: number;
  z: number;
  power: number;
  radius: number;
};
/** Светильники комнаты. По этому списку они и рисуются, и освещают. */
export function lampsOf(a: Layout, room: Room, height: number): Lamp[] {
  const out: Lamp[] = [];
  const add = (
    kind: Lamp["kind"],
    s: { x: number; y: number },
    y: number,
    power: number,
    radius = 0.08,
  ) => out.push({ kind, x: s.x / 1000, y, z: s.y / 1000, power, radius });
  const ahead = (s: Obstacle, side: number, front: number) => ({
    x: s.x + 1000 * (Math.cos(s.turn) * side + Math.sin(s.turn) * front),
    y: s.y + 1000 * (Math.cos(s.turn) * front - Math.sin(s.turn) * side),
  });
  for (const s of a.spots) {
    if (s.tag === "table") add("pendant", s, 1.72, 1.7, 0.16);
    if (s.tag === "nightstand") add("table", s, 0.95, 0.55, 0.13);
    if (s.tag === "vanity") add("mirror", ahead(s, 0, 0.1), 1.6, 0.75, 0.2);
    if (s.tag === "kitchen")
      for (const i of [-0.25, 0.25])
        add("strip", ahead(s, i * s.width, 0.12), 1.4, 0.32, 0.1);
  }
  const b = bounds(room.contour),
    long = Math.max(b.w, b.h) / 1000;
  const n = long > 5 ? 2 : 1;
  for (let i = 0; i < n; i++) {
    const k = n === 1 ? 0.5 : 0.3 + i * 0.42;
    const p =
      b.w > b.h
        ? { x: b.x + b.w * k, y: b.y + b.h / 2 }
        : { x: b.x + b.w / 2, y: b.y + b.h * k };
    // Над столом уже висит подвес.
    if (out.some((l) => l.kind === "pendant" && Math.hypot(l.x - p.x / 1000, l.z - p.y / 1000) < 1.3))
      continue;
    add("ceiling", p, height - 0.12, 1.15, 0.16);
  }
  return out;
}

type Finish = {
  floor: "floor" | "tileFloor" | "stone";
  walls: "plaster" | "stone";
  wallColor?: string;
};
export function finishOf(type: string): Finish {
  if (/bath|toilet|shower/i.test(type))
    return { floor: "tileFloor", walls: "stone" };
  if (/boiler/i.test(type)) return { floor: "tileFloor", walls: "plaster" };
  if (/hallway/i.test(type))
    return { floor: "stone", walls: "plaster", wallColor: "#ece1d1" };
  if (/child/i.test(type))
    return { floor: "floor", walls: "plaster", wallColor: "#e6e3d3" };
  if (/bed/i.test(type))
    return { floor: "floor", walls: "plaster", wallColor: "#e9dccb" };
  return { floor: "floor", walls: "plaster" };
}
const albedo: Record<string, RGB> = {
  floor: [0.4, 0.27, 0.17],
  stone: [0.55, 0.48, 0.4],
  tileFloor: [0.5, 0.47, 0.42],
  plaster: [0.74, 0.69, 0.62],
  tile: [0.68, 0.64, 0.58],
};
const wood: RGB = [0.27, 0.17, 0.1],
  cloth: RGB = [0.66, 0.6, 0.52],
  white: RGB = [0.78, 0.76, 0.73];
/** Мебель для расчёта теней: несколько простых ящиков на предмет. */
function boxesOf(s: Obstacle) {
  const box = (y: number, h: number, albedo: RGB, inset = 0) => ({
    x: s.x / 1000,
    y,
    z: s.y / 1000,
    w: s.w / 1000 - inset,
    h,
    d: s.d / 1000 - inset,
    albedo,
  });
  switch (s.tag) {
    case "table":
      return [box(0.7, 0.05, wood, 0.12)];
    case "coffee":
      return [box(0.36, 0.05, wood, 0.12)];
    case "desk":
      return [box(0.6, 0.15, wood)];
    case "chair":
    case "armchair":
      return [box(0.36, 0.1, cloth, 0.08)];
    case "plant":
      return [box(0, 0.45, white, 0.15)];
    case "sofa":
      return [box(0.12, 0.38, cloth, 0.04)];
    case "tv":
      return [box(0.14, 0.45, wood)];
    case "bed":
      return [box(0.18, 0.37, cloth, 0.04)];
    case "kitchen": {
      const dx = Math.sin(s.turn),
        dz = Math.cos(s.turn),
        top = box(1.46, 0.92, wood);
      const across = Math.abs(dx) > 0.5;
      if (across) top.w = 0.36;
      else top.d = 0.36;
      top.x -= dx * 0.14;
      top.z -= dz * 0.14;
      return [box(0, 0.9, wood), top];
    }
    default:
      return [box(0, s.h, s.tag === "wardrobe" ? wood : white, 0.02)];
  }
}

export type Hole = {
  from: number;
  to: number;
  low: number;
  high: number;
  kind: string;
  id: string;
};
/** Проёмы на каждой стороне контура комнаты, в метрах от начала стороны. */
export function holesOf(f: Floor, r: Room): Hole[][] {
  const openings = pieces(f).filter((p) => p.kind !== "wall");
  return r.contour.map((a, i) => {
    const b = r.contour[(i + 1) % r.contour.length],
      flat = a.y === b.y;
    const start = flat ? a.x : a.y,
      end = flat ? b.x : b.y,
      sign = Math.sign(end - start);
    return openings
      .filter((o) => {
        if (o.horizontal !== flat) return false;
        const off = flat ? Math.abs(o.y - a.y) - o.d / 2 : Math.abs(o.x - a.x) - o.w / 2;
        const at = flat ? o.x : o.y;
        return (
          Math.abs(off) < 15 &&
          at > Math.min(start, end) &&
          at < Math.max(start, end)
        );
      })
      .map((o) => {
        const at = ((flat ? o.x : o.y) - start) * sign,
          half = (flat ? o.w : o.d) / 2;
        return {
          from: (at - half) / 1000,
          to: (at + half) / 1000,
          low: o.low / 1000,
          high: o.high / 1000,
          kind: o.kind,
          id: o.id,
        };
      })
      .sort((x, y) => x.from - y.from);
  });
}
/** Яркость ламп в комнате. Где нет окна, свет горит и днём. */
export function lampLevel(f: Floor, r: Room, light: Light) {
  const window = holesOf(f, r).some((side) => side.some((h) => h.kind === "window"));
  return window ? light.lamps : Math.max(light.lamps, 0.6);
}
function describe(f: Floor, layouts: Layout[], light: Light): BakeRoom[] {
  const holes = f.rooms.map((r) => holesOf(f, r));
  return f.rooms.map((r, n) => {
    const finish = finishOf(r.type),
      lamp = lampLevel(f, r, light);
    return {
      contour: r.contour.map((p) => [p.x / 1000, p.y / 1000]),
      height: f.heightMm / 1000,
      floor: albedo[finish.floor],
      walls: albedo[finish.walls],
      boxes: layouts[n].spots.flatMap(boxesOf),
      lamps: lampsOf(layouts[n], r, f.heightMm / 1000).map((l) => ({
        x: l.x,
        y: l.y,
        z: l.z,
        radius: l.radius,
        power: [1, 0.83, 0.62].map((c) => c * l.power * lamp * 2.1) as RGB,
      })),
      holes: holes[n].flatMap((side, i) => {
        const a = r.contour[i],
          b = r.contour[(i + 1) % r.contour.length],
          l = Math.hypot(b.x - a.x, b.y - a.y) || 1;
        return side.flatMap((h) => {
          const to = holes.findIndex(
            (other, m) => m !== n && other.flat().some((v) => v.id === h.id),
          );
          // Входная дверь закрыта и света не пропускает.
          if (h.kind === "door" && to < 0) return [];
          const at = (k: number): [number, number] => [
            a.x / 1000 + ((b.x - a.x) / l) * k,
            a.y / 1000 + ((b.y - a.y) / l) * k,
          ];
          const [ax, az] = at(h.from),
            [bx, bz] = at(h.to);
          return [{ ax, az, bx, bz, low: h.low, high: h.high, to }];
        });
      }),
    };
  });
}

/** Свет в объёме для мебели и персонажа в том виде, который понимает Three.js. */
class Probes extends T.Light {
  isLightProbeGrid = true;
  priority = 0;
  boundingBox: T.Box3;
  resolution: T.Vector3;
  texture: T.Data3DTexture;
  constructor(g: ProbeGrid) {
    super();
    this.boundingBox = new T.Box3(new T.Vector3(...g.min), new T.Vector3(...g.max));
    this.resolution = new T.Vector3(...g.size);
    const [nx, ny, nz] = g.size;
    // Семь подмассивов подряд по Z, у каждого запас в один слой с двух сторон.
    this.texture = new T.Data3DTexture(
      new Uint16Array(nx * ny * 7 * (nz + 2) * 4),
      nx,
      ny,
      7 * (nz + 2),
    );
    this.texture.format = T.RGBAFormat;
    this.texture.type = T.HalfFloatType;
    this.texture.minFilter = this.texture.magFilter = T.LinearFilter;
    this.fill(g);
  }
  fill(g: ProbeGrid) {
    const [nx, ny, nz] = g.size,
      out = this.texture.image.data as Uint16Array;
    for (let part = 0; part < 7; part++)
      for (let slice = 0; slice < nz + 2; slice++) {
        const z = Math.min(nz - 1, Math.max(0, slice - 1));
        for (let y = 0; y < ny; y++)
          for (let x = 0; x < nx; x++)
            for (let c = 0; c < 4; c++)
              out[(((part * (nz + 2) + slice) * ny + y) * nx + x) * 4 + c] =
                T.DataUtils.toHalfFloat(
                  g.data[(x + (y + z * ny) * nx) * 27 + part * 4 + c] || 0,
                );
      }
    // У последней гармоники нет четвёртого числа: туда попало бы значение соседней точки.
    for (let i = 6 * (nz + 2) * ny * nx * 4 + 3; i < out.length; i += 4) out[i] = 0;
    this.texture.needsUpdate = true;
  }
}
/** Среднее геометрическое по стенам: яркое пятно у окна не затемняет всю комнату. */
function brightness(r: RoomLight) {
  let sum = 0,
    n = 0;
  for (const p of r.patches.slice(2))
    for (let y = p.y; y < p.y + p.h; y++)
      for (let x = p.x; x < p.x + p.w; x++) {
        sum += Math.log(1e-3 + r.data[(y * r.width + x) * 4 + 1]);
        n++;
      }
  return Math.exp(sum / Math.max(1, n));
}
export type Baked = {
  /** Этаж, для которого посчитан свет. */
  floor: Floor;
  maps: { texture: T.DataTexture; patches: RoomLight["patches"] }[];
  probes: T.Light;
  /** Средняя освещённость стен каждой комнаты. */
  levels: number[];
  done: boolean;
};
type Entry = Baked & { probes: Probes };
/** Последние расчёты: переключение света и этажей туда и обратно происходит сразу. */
const ready = new Map<string, Entry>();
let task = 0;
function keep(key: string, e: Entry) {
  ready.delete(key);
  ready.set(key, e);
  if (ready.size > 6) {
    const [old, first] = ready.entries().next().value!;
    first.maps.forEach((m) => m.texture.dispose());
    first.probes.texture.dispose();
    ready.delete(old);
  }
}
const ids = new WeakMap<Floor, number>();
let count = 0;
export function useBaked(
  f: Floor,
  layouts: Layout[],
  mode: number,
  open: boolean,
  fine: boolean,
) {
  const worker = useMemo(
    () =>
      new Worker(new URL("../bake.worker.ts", import.meta.url), {
        type: "module",
      }),
    [],
  );
  useEffect(() => () => worker.terminate(), [worker]);
  const [shown, show] = useState<Baked | null>(null);
  useEffect(() => {
    if (!ids.has(f)) ids.set(f, ++count);
    const key = [ids.get(f), mode, open, fine].join();
    const known = ready.get(key);
    if (known?.done) {
      keep(key, known);
      show(known);
      return;
    }
    const light = lights[mode],
      up = (c: RGB) => c.map((v) => v * (open ? 1 : windowGain)) as RGB;
    const job: BakeJob = {
      rooms: describe(f, layouts, light),
      sky: {
        zenith: up(light.zenith),
        horizon: up(light.horizon),
        sun: light.power,
        sunDir: sunVector(light).toArray() as RGB,
      },
      open,
      cell: fine ? 0.08 : 0.12,
      rays: fine ? 36 : 24,
      passes: fine ? 6 : 5,
    };
    const id = ++task;
    let entry: Entry | null = null;
    worker.onmessage = (
      e: MessageEvent<{
        id: number;
        done: boolean;
        rooms: RoomLight[];
        probes: ProbeGrid;
      }>,
    ) => {
      if (e.data.id !== id) return;
      const { rooms, probes, done } = e.data;
      // У точного расчёта карты другого размера, поэтому текстуры создаются заново.
      const rough = entry;
      entry = {
          floor: f,
          probes: new Probes(probes),
          maps: rooms.map((r) => {
            const t = new T.DataTexture(
              new Uint16Array(r.data.length),
              r.width,
              r.height,
              T.RGBAFormat,
              T.HalfFloatType,
            );
            t.channel = 1;
            t.minFilter = t.magFilter = T.LinearFilter;
            return { texture: t, patches: r.patches };
          }),
          levels: [],
          done,
        };
      rough?.maps.forEach((m) => m.texture.dispose());
      rough?.probes.texture.dispose();
      const maps = entry.maps;
      rooms.forEach((r, i) => {
        const out = maps[i].texture.image.data as Uint16Array;
        for (let k = 0; k < r.data.length; k++)
          out[k] = T.DataUtils.toHalfFloat(Math.min(r.data[k], 60000));
        maps[i].texture.needsUpdate = true;
      });
      entry = { ...entry, levels: rooms.map(brightness), done };
      if (done) keep(key, entry);
      show(entry);
    };
    worker.postMessage({ id, job });
  }, [f, layouts, mode, open, fine, worker]);
  return shown;
}
