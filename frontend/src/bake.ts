/**
 * Расчёт рассеянного света в комнатах. Метры, x вправо, z вниз по плану, y вверх.
 *
 * Поверхности комнаты делятся на клетки. Для каждой клетки считается:
 *  1) свет неба через окна и свет светильников, с тенями от мебели;
 *  2) свет, отражённый от других поверхностей: лучи по полусфере, несколько проходов.
 * Прямое солнце в результат не входит: его рисует видеокарта с чёткими тенями,
 * но здесь оно участвует в отражениях.
 * Файл не зависит от Three.js, поэтому работает в фоновом потоке и проверяется тестами.
 */
export type RGB = [number, number, number];
export type BakeBox = {
  x: number;
  y: number;
  z: number;
  w: number;
  h: number;
  d: number;
  albedo: RGB;
};
export type BakeLamp = {
  x: number;
  y: number;
  z: number;
  radius: number;
  power: RGB;
};
export type BakeHole = {
  ax: number;
  az: number;
  bx: number;
  bz: number;
  low: number;
  high: number;
  /** Номер соседней комнаты, -1 — улица. */
  to: number;
};
export type BakeRoom = {
  contour: [number, number][];
  height: number;
  holes: BakeHole[];
  boxes: BakeBox[];
  lamps: BakeLamp[];
  floor: RGB;
  walls: RGB;
};
export type BakeSky = { zenith: RGB; horizon: RGB; sun: RGB; sunDir: RGB };
export type BakeJob = {
  rooms: BakeRoom[];
  sky: BakeSky;
  /** Без потолка: так освещается макет в разрезе. */
  open: boolean;
  cell: number;
  rays: number;
  passes: number;
};
/** Прямоугольник одной поверхности внутри карты освещения комнаты. */
export type Patch = { x: number; y: number; w: number; h: number };
export type RoomLight = {
  width: number;
  height: number;
  data: Float32Array;
  /** 0 — пол, 1 — потолок, дальше стены по порядку точек контура. */
  patches: Patch[];
};
export type ProbeGrid = {
  min: RGB;
  max: RGB;
  size: RGB;
  /** По 27 чисел на точку: 9 коэффициентов сферических гармоник × RGB. */
  data: Float32Array;
};

type Surface = {
  o: RGB;
  u: RGB;
  v: RGB;
  n: RGB;
  nu: number;
  nv: number;
  first: number;
  albedo: RGB;
};
type Emitter = { o: RGB; u: RGB; v: RGB; n: RGB; area: number; k: number };
type Scene = {
  room: BakeRoom;
  surfaces: Surface[];
  emitters: Emitter[];
  count: number;
  /** Свет неба и ламп, солнце отдельно, отражённый свет. */
  direct: Float32Array;
  sun: Float32Array;
  bounce: Float32Array;
  mean: RGB;
  minX: number;
  minZ: number;
  maxX: number;
  maxZ: number;
};
const EPS = 1e-4;
const add = (a: RGB, b: RGB, k: number): RGB => [
  a[0] + b[0] * k,
  a[1] + b[1] * k,
  a[2] + b[2] * k,
];
function generator(seed: number) {
  return () => {
    seed = (seed * 16807) % 2147483647;
    return seed / 2147483647;
  };
}

function build(room: BakeRoom, open: boolean, cell: number): Scene {
  const xs = room.contour.map((p) => p[0]),
    zs = room.contour.map((p) => p[1]);
  const minX = Math.min(...xs),
    maxX = Math.max(...xs),
    minZ = Math.min(...zs),
    maxZ = Math.max(...zs);
  const surfaces: Surface[] = [];
  let count = 0;
  function surface(o: RGB, u: RGB, v: RGB, n: RGB, albedo: RGB, step = cell) {
    const nu = Math.max(1, Math.round(Math.hypot(...u) / step)),
      nv = Math.max(1, Math.round(Math.hypot(...v) / step));
    surfaces.push({ o, u, v, n, nu, nv, first: count, albedo });
    count += nu * nv;
  }
  const w = maxX - minX,
    d = maxZ - minZ,
    H = room.height;
  surface([minX, 0, minZ], [w, 0, 0], [0, 0, d], [0, 1, 0], room.floor);
  surface(
    [minX, H, minZ],
    [w, 0, 0],
    [0, 0, d],
    [0, -1, 0],
    open ? [0, 0, 0] : [0.82, 0.8, 0.77],
  );
  const cx = (minX + maxX) / 2,
    cz = (minZ + maxZ) / 2;
  room.contour.forEach((a, i) => {
    const b = room.contour[(i + 1) % room.contour.length];
    const dx = b[0] - a[0],
      dz = b[1] - a[1],
      l = Math.hypot(dx, dz) || 1;
    let n: RGB = [-dz / l, 0, dx / l];
    // Нормаль смотрит внутрь: проверяем точку рядом с серединой стены.
    if (
      !inPolygon(
        (a[0] + b[0]) / 2 + n[0] * 0.02,
        (a[1] + b[1]) / 2 + n[2] * 0.02,
        room.contour,
      )
    )
      n = [-n[0], 0, -n[2]];
    surface([a[0], 0, a[1]], [dx, 0, dz], [0, H, 0], n, room.walls);
  });
  for (const b of room.boxes) {
    const x0 = b.x - b.w / 2,
      z0 = b.z - b.d / 2,
      s = 0.6;
    const X: RGB = [b.w, 0, 0],
      Y: RGB = [0, b.h, 0],
      Z: RGB = [0, 0, b.d];
    surface([x0, b.y + b.h, z0], X, Z, [0, 1, 0], b.albedo, s);
    surface([x0, b.y, z0], X, Y, [0, 0, -1], b.albedo, s);
    surface([x0, b.y, z0 + b.d], X, Y, [0, 0, 1], b.albedo, s);
    surface([x0, b.y, z0], Z, Y, [-1, 0, 0], b.albedo, s);
    surface([x0 + b.w, b.y, z0], Z, Y, [1, 0, 0], b.albedo, s);
  }
  const emitters: Emitter[] = room.holes
    .filter((h) => h.to < 0)
    .map((h) => {
      const dx = h.bx - h.ax,
        dz = h.bz - h.az,
        l = Math.hypot(dx, dz);
      let n: RGB = [-dz / l, 0, dx / l];
      if ((cx - h.ax) * n[0] + (cz - h.az) * n[2] < 0) n = [-n[0], 0, -n[2]];
      return {
        o: [h.ax, h.low, h.az],
        u: [dx, 0, dz],
        v: [0, h.high - h.low, 0],
        n,
        area: l * (h.high - h.low),
        k: 4,
      };
    });
  if (open)
    emitters.push({
      o: [minX, H, minZ],
      u: [w, 0, 0],
      v: [0, 0, d],
      n: [0, -1, 0],
      area: w * d,
      k: 6,
    });
  return {
    room,
    surfaces,
    emitters,
    count,
    direct: new Float32Array(count * 3),
    sun: new Float32Array(count * 3),
    bounce: new Float32Array(count * 3),
    mean: [0, 0, 0],
    minX,
    minZ,
    maxX,
    maxZ,
  };
}
function inPolygon(x: number, z: number, poly: [number, number][]) {
  let c = false;
  for (let i = 0, j = poly.length - 1; i < poly.length; j = i++) {
    const [ax, az] = poly[i],
      [bx, bz] = poly[j];
    if (az > z !== bz > z && x < ((bx - ax) * (z - az)) / (bz - az) + ax)
      c = !c;
  }
  return c;
}
function skyColor(sky: BakeSky, y: number): RGB {
  // Ниже горизонта — земля, она темнее неба.
  const t = Math.min(1, Math.max(0, y)),
    k = y < 0 ? 0.35 : 1;
  return [0, 1, 2].map(
    (i) => (sky.horizon[i] * (1 - t) + sky.zenith[i] * t) * k,
  ) as RGB;
}
/** Расстояние до ближайшего предмета мебели или Infinity. face — номер грани. */
const boxHit = { t: Infinity, box: -1, face: 0 };
function hitBoxes(s: Scene, o: RGB, d: RGB, limit: number) {
  boxHit.t = limit;
  boxHit.box = -1;
  const boxes = s.room.boxes;
  for (let i = 0; i < boxes.length; i++) {
    const b = boxes[i];
    const ix = 1 / (d[0] || 1e-9),
      iy = 1 / (d[1] || 1e-9),
      iz = 1 / (d[2] || 1e-9);
    const x1 = (b.x - b.w / 2 - o[0]) * ix,
      x2 = (b.x + b.w / 2 - o[0]) * ix,
      y1 = (b.y - o[1]) * iy,
      y2 = (b.y + b.h - o[1]) * iy,
      z1 = (b.z - b.d / 2 - o[2]) * iz,
      z2 = (b.z + b.d / 2 - o[2]) * iz;
    const tx = Math.min(x1, x2),
      ty = Math.min(y1, y2),
      tz = Math.min(z1, z2);
    const near = Math.max(tx, ty, tz),
      far = Math.min(Math.max(x1, x2), Math.max(y1, y2), Math.max(z1, z2));
    if (near > EPS && near <= far && near < boxHit.t) {
      boxHit.t = near;
      boxHit.box = i;
      boxHit.face =
        near === ty ? 0 : near === tz ? (d[2] > 0 ? 1 : 2) : d[0] > 0 ? 3 : 4;
    }
  }
  return boxHit;
}
/** Стена невыпуклой комнаты тоже может закрыть свет. */
function wallDistance(s: Scene, o: RGB, d: RGB) {
  const c = s.room.contour;
  let best = Infinity,
    edge = -1;
  for (let i = 0; i < c.length; i++) {
    const a = c[i],
      b = c[(i + 1) % c.length];
    const ex = b[0] - a[0],
      ez = b[1] - a[1],
      det = d[0] * ez - d[2] * ex;
    if (Math.abs(det) < 1e-9) continue;
    const rx = a[0] - o[0],
      rz = a[1] - o[2];
    const t = (rx * ez - rz * ex) / det,
      k = (rx * d[2] - rz * d[0]) / det;
    if (t > EPS && t < best && k >= -EPS && k <= 1 + EPS) {
      best = t;
      edge = i;
    }
  }
  return { t: best, edge };
}
function visible(s: Scene, o: RGB, d: RGB, limit: number) {
  if (hitBoxes(s, o, d, limit - 0.01).box >= 0) return false;
  return s.room.contour.length < 5 || wallDistance(s, o, d).t > limit - 0.02;
}
/** Свет неба через окна и свет ламп в точке. Каждый источник передаётся в add. */
function lights(
  s: Scene,
  sky: BakeSky,
  p: RGB,
  random: () => number,
  use: (dir: RGB, amount: RGB) => void,
  closest = 0.12,
) {
  for (const e of s.emitters) {
    const n = e.k;
    for (let i = 0; i < n; i++)
      for (let j = 0; j < n; j++) {
        const q = add(
          add(e.o, e.u, (i + random()) / n),
          e.v,
          (j + random()) / n,
        );
        const v: RGB = [q[0] - p[0], q[1] - p[1], q[2] - p[2]];
        const d2 = Math.max(
            v[0] * v[0] + v[1] * v[1] + v[2] * v[2],
            closest * closest,
          ),
          l = Math.sqrt(d2);
        const dir: RGB = [v[0] / l, v[1] / l, v[2] / l];
        const facing = -(
          dir[0] * e.n[0] +
          dir[1] * e.n[1] +
          dir[2] * e.n[2]
        );
        if (facing <= 0 || !visible(s, p, dir, l)) continue;
        const c = skyColor(sky, dir[1]),
          k = (facing * e.area) / (n * n * d2);
        use(dir, [c[0] * k, c[1] * k, c[2] * k]);
      }
  }
  for (const lamp of s.room.lamps) {
    const n = 4;
    for (let i = 0; i < n; i++) {
      const a = random() * 6.283,
        y = random() * 2 - 1,
        r = Math.sqrt(1 - y * y) * lamp.radius;
      const v: RGB = [
        lamp.x + Math.cos(a) * r - p[0],
        lamp.y + y * lamp.radius - p[1],
        lamp.z + Math.sin(a) * r - p[2],
      ];
      const l = Math.hypot(...v),
        dir: RGB = [v[0] / l, v[1] / l, v[2] / l];
      if (!visible(s, p, dir, l)) continue;
      const k = 1 / (n * Math.max(l * l, closest * closest, 0.09));
      use(dir, [lamp.power[0] * k, lamp.power[1] * k, lamp.power[2] * k]);
    }
  }
}
function sunAt(s: Scene, sky: BakeSky, p: RGB, open: boolean) {
  const d = sky.sunDir;
  if (d[1] <= 0) return false;
  const top = (s.room.height - p[1]) / d[1],
    wall = wallDistance(s, p, d);
  const limit = Math.min(top, wall.t);
  if (hitBoxes(s, p, d, limit).box >= 0) return false;
  if (top <= wall.t) return open;
  const q = add(p, d, wall.t);
  return s.room.holes.some(
    (h) =>
      h.to < 0 &&
      q[1] > h.low &&
      q[1] < h.high &&
      q[0] > Math.min(h.ax, h.bx) - 0.02 &&
      q[0] < Math.max(h.ax, h.bx) + 0.02 &&
      q[2] > Math.min(h.az, h.bz) - 0.02 &&
      q[2] < Math.max(h.az, h.bz) + 0.02,
  );
}
/** Сколько света приходит из точки, куда попал луч. */
function radiance(
  all: Scene[],
  s: Scene,
  o: RGB,
  d: RGB,
  open: boolean,
  out: RGB,
) {
  out[0] = out[1] = out[2] = 0;
  const up = d[1] > 0,
    flat = Math.abs(d[1]) > 1e-9 ? ((up ? s.room.height : 0) - o[1]) / d[1] : 1e9;
  const wall = wallDistance(s, o, d),
    limit = Math.min(flat, wall.t);
  if (!isFinite(limit)) return;
  const box = hitBoxes(s, o, d, limit);
  const p = add(o, d, box.t);
  let index: number;
  if (box.box >= 0) index = 2 + s.room.contour.length + box.box * 5 + box.face;
  else if (flat <= wall.t) {
    // Небо над открытым макетом уже учтено как источник света.
    if (up && open) return;
    index = up ? 1 : 0;
  } else {
    for (const h of s.room.holes)
      if (
        p[1] > h.low &&
        p[1] < h.high &&
        p[0] > Math.min(h.ax, h.bx) - 0.02 &&
        p[0] < Math.max(h.ax, h.bx) + 0.02 &&
        p[2] > Math.min(h.az, h.bz) - 0.02 &&
        p[2] < Math.max(h.az, h.bz) + 0.02
      ) {
        // Окно уже учтено, а через дверь виден средний свет соседней комнаты.
        if (h.to >= 0) {
          const m = all[h.to].mean;
          out[0] = m[0];
          out[1] = m[1];
          out[2] = m[2];
        }
        return;
      }
    index = 2 + wall.edge;
  }
  const f = s.surfaces[index];
  const rx = p[0] - f.o[0],
    ry = p[1] - f.o[1],
    rz = p[2] - f.o[2];
  const uu = f.u[0] * f.u[0] + f.u[1] * f.u[1] + f.u[2] * f.u[2],
    vv = f.v[0] * f.v[0] + f.v[1] * f.v[1] + f.v[2] * f.v[2];
  const a = Math.min(
      f.nu - 1,
      Math.max(
        0,
        Math.floor(((rx * f.u[0] + ry * f.u[1] + rz * f.u[2]) / uu) * f.nu),
      ),
    ),
    b = Math.min(
      f.nv - 1,
      Math.max(
        0,
        Math.floor(((rx * f.v[0] + ry * f.v[1] + rz * f.v[2]) / vv) * f.nv),
      ),
    );
  const k = (f.first + a + b * f.nu) * 3;
  for (let i = 0; i < 3; i++)
    out[i] =
      ((s.direct[k + i] + s.sun[k + i] + s.bounce[k + i]) * f.albedo[i]) /
      Math.PI;
}
function eachTexel(
  s: Scene,
  visit: (f: Surface, p: RGB, index: number) => void,
) {
  for (const f of s.surfaces)
    for (let j = 0; j < f.nv; j++)
      for (let i = 0; i < f.nu; i++) {
        const p = add(
          add(add(f.o, f.u, (i + 0.5) / f.nu), f.v, (j + 0.5) / f.nv),
          f.n,
          0.012,
        );
        visit(f, p, (f.first + i + j * f.nu) * 3);
      }
}
/** Средняя яркость стен нужна соседям: столько света уходит через дверь. */
function updateMean(s: Scene) {
  const sum: RGB = [0, 0, 0];
  let n = 0;
  for (const f of s.surfaces.slice(0, 2 + s.room.contour.length))
    for (let k = f.first; k < f.first + f.nu * f.nv; k++, n++)
      for (let i = 0; i < 3; i++)
        sum[i] +=
          ((s.direct[k * 3 + i] + s.sun[k * 3 + i] + s.bounce[k * 3 + i]) *
            f.albedo[i]) /
          Math.PI;
  s.mean = sum.map((v) => v / n) as RGB;
}
/**
 * Генератор: после каждого прохода можно забрать промежуточный результат,
 * поэтому первое изображение появляется быстро, а затем уточняется.
 */
export function* bake(job: BakeJob) {
  const random = generator(20261),
    out: RGB = [0, 0, 0];
  const scenes = job.rooms.map((r) => build(r, job.open, job.cell));
  for (const s of scenes) {
    eachTexel(s, (f, p, k) => {
      lights(s, job.sky, p, random, (dir, c) => {
        const cos = dir[0] * f.n[0] + dir[1] * f.n[1] + dir[2] * f.n[2];
        if (cos > 0)
          for (let i = 0; i < 3; i++) s.direct[k + i] += c[i] * cos;
      });
      const cos =
        job.sky.sunDir[0] * f.n[0] +
        job.sky.sunDir[1] * f.n[1] +
        job.sky.sunDir[2] * f.n[2];
      if (cos > 0 && sunAt(s, job.sky, p, job.open))
        for (let i = 0; i < 3; i++) s.sun[k + i] = job.sky.sun[i] * cos;
    });
    updateMean(s);
  }
  for (let pass = 0; pass < job.passes; pass++) {
    // Первые проходы набирают отражения, следующие усредняются и убирают шум.
    const weight = pass < 2 ? 1 : 1 / pass;
    for (const s of scenes) {
      const next = new Float32Array(s.bounce.length);
      eachTexel(s, (f, p, k) => {
        const t: RGB = Math.abs(f.n[1]) > 0.5 ? [1, 0, 0] : [0, 1, 0];
        const b: RGB = [
          f.n[1] * t[2] - f.n[2] * t[1],
          f.n[2] * t[0] - f.n[0] * t[2],
          f.n[0] * t[1] - f.n[1] * t[0],
        ];
        const turn = random() * 6.283,
          shift = random();
        for (let i = 0; i < job.rays; i++) {
          const r2 = (i + shift) / job.rays,
            r = Math.sqrt(r2),
            a = turn + i * 2.399963,
            z = Math.sqrt(1 - r2),
            x = Math.cos(a) * r,
            y = Math.sin(a) * r;
          radiance(
            scenes,
            s,
            p,
            [
              t[0] * x + b[0] * y + f.n[0] * z,
              t[1] * x + b[1] * y + f.n[1] * z,
              t[2] * x + b[2] * y + f.n[2] * z,
            ],
            job.open,
            out,
          );
          for (let c = 0; c < 3; c++)
            next[k + c] += (out[c] * Math.PI) / job.rays;
        }
      });
      for (let k = 0; k < next.length; k++)
        s.bounce[k] += (next[k] - s.bounce[k]) * weight;
    }
    scenes.forEach(updateMean);
    yield {
      done: pass === job.passes - 1,
      rooms: scenes.map(pack),
      probes: probes(scenes, job, random),
    };
  }
}
/** Складывает пол, потолок и стены в одну картинку с запасом в одну клетку по краям. */
function pack(s: Scene): RoomLight {
  const list = s.surfaces.slice(0, 2 + s.room.contour.length);
  const width = Math.max(64, ...list.map((f) => f.nu + 2));
  let x = 0,
    y = 0,
    row = 0;
  const patches = list.map((f) => {
    if (x + f.nu + 2 > width) {
      x = 0;
      y += row;
      row = 0;
    }
    const p = { x: x + 1, y: y + 1, w: f.nu, h: f.nv };
    x += f.nu + 2;
    row = Math.max(row, f.nv + 2);
    return p;
  });
  const height = y + row,
    data = new Float32Array(width * height * 4);
  list.forEach((f, n) => {
    const p = patches[n];
    const at = (i: number, j: number, c: number) => {
      const k =
        (f.first +
          Math.min(f.nu - 1, Math.max(0, i)) +
          Math.min(f.nv - 1, Math.max(0, j)) * f.nu) *
          3 +
        c;
      return s.direct[k] + s.bounce[k];
    };
    for (let j = -1; j <= f.nv; j++)
      for (let i = -1; i <= f.nu; i++) {
        const k = ((p.y + j) * width + p.x + i) * 4;
        // Сглаживание 3 × 3 скрывает остаток шума.
        for (let c = 0; c < 3; c++)
          data[k + c] =
            at(i, j, c) * 0.25 +
            (at(i - 1, j, c) +
              at(i + 1, j, c) +
              at(i, j - 1, c) +
              at(i, j + 1, c)) *
              0.125 +
            (at(i - 1, j - 1, c) +
              at(i + 1, j - 1, c) +
              at(i - 1, j + 1, c) +
              at(i + 1, j + 1, c)) *
              0.0625;
        data[k + 3] = 1;
      }
  });
  return { width, height, data, patches };
}
/** Свет в объёме комнаты для мебели и персонажа: сетка точек с девятью гармониками. */
function probes(
  scenes: Scene[],
  job: BakeJob,
  random: () => number,
): ProbeGrid {
  const min: RGB = [
      Math.min(...scenes.map((s) => s.minX)),
      0,
      Math.min(...scenes.map((s) => s.minZ)),
    ],
    max: RGB = [
      Math.max(...scenes.map((s) => s.maxX)),
      Math.max(...scenes.map((s) => s.room.height)),
      Math.max(...scenes.map((s) => s.maxZ)),
    ];
  const size: RGB = [
    Math.max(2, Math.round((max[0] - min[0]) / 0.45)),
    5,
    Math.max(2, Math.round((max[2] - min[2]) / 0.45)),
  ];
  const data = new Float32Array(size[0] * size[1] * size[2] * 27),
    out: RGB = [0, 0, 0];
  for (let iz = 0; iz < size[2]; iz++)
    for (let iy = 0; iy < size[1]; iy++)
      for (let ix = 0; ix < size[0]; ix++) {
        const p: RGB = [
          min[0] + ((ix + 0.5) * (max[0] - min[0])) / size[0],
          min[1] + ((iy + 0.5) * (max[1] - min[1])) / size[1],
          min[2] + ((iz + 0.5) * (max[2] - min[2])) / size[2],
        ];
        // Точка внутри стены берёт свет ближайшей комнаты.
        let s = scenes[0],
          best = Infinity;
        for (const c of scenes) {
          const dx = Math.max(c.minX - p[0], 0, p[0] - c.maxX),
            dz = Math.max(c.minZ - p[2], 0, p[2] - c.maxZ),
            l = dx + dz;
          if (l < best) {
            best = l;
            s = c;
          }
        }
        p[0] = Math.min(s.maxX - 0.05, Math.max(s.minX + 0.05, p[0]));
        p[2] = Math.min(s.maxZ - 0.05, Math.max(s.minZ + 0.05, p[2]));
        // Точка внутри шкафа поднимается над ним, иначе мебель вокруг станет чёрной.
        for (const b of s.room.boxes)
          if (
            Math.abs(p[0] - b.x) < b.w / 2 &&
            Math.abs(p[2] - b.z) < b.d / 2 &&
            p[1] > b.y &&
            p[1] < b.y + b.h
          )
            if (b.y + b.h < s.room.height - 0.15) p[1] = b.y + b.h + 0.06;
            else {
              const dx = p[0] - b.x > 0 ? 1 : -1,
                dz = p[2] - b.z > 0 ? 1 : -1;
              if (b.w < b.d)
                p[0] = b.x + dx * (b.w / 2 + 0.06);
              else p[2] = b.z + dz * (b.d / 2 + 0.06);
            }
        const at = (ix + (iy + iz * size[1]) * size[0]) * 27;
        const store = (d: RGB, c: RGB) => {
          const [x, y, z] = d;
          const basis = [
            0.282095,
            0.488603 * y,
            0.488603 * z,
            0.488603 * x,
            1.092548 * x * y,
            1.092548 * y * z,
            0.315392 * (3 * z * z - 1),
            1.092548 * x * z,
            0.546274 * (x * x - y * y),
          ];
          for (let b = 0; b < 9; b++)
            for (let i = 0; i < 3; i++)
              data[at + b * 3 + i] += basis[b] * c[i];
        };
        lights(s, job.sky, p, random, store, 0.7);
        const n = 48;
        for (let i = 0; i < n; i++) {
          const y = 1 - (2 * (i + 0.5)) / n,
            r = Math.sqrt(1 - y * y),
            a = i * 2.399963;
          const d: RGB = [Math.cos(a) * r, y, Math.sin(a) * r];
          radiance(scenes, s, p, d, job.open, out);
          const k = (4 * Math.PI) / n;
          store(d, [out[0] * k, out[1] * k, out[2] * k]);
        }
      }
  return { min, max, size, data };
}
