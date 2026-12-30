import type { Floor } from "./geometry.ts";

/** Координаты вдоль стены всегда растут вправо или вниз, независимо от from/to. */
export function facadeSides(floor: Floor) {
  const nodes = new Map(floor.nodes.map(n => [n.id, n]));
  return floor.walls.filter(w => w.isExternal).map(wall => {
    const a = nodes.get(wall.from)!;
    const b = nodes.get(wall.to)!;
    const axis = a.y === b.y ? "x" : "y";
    const across = axis === "x" ? "y" : "x";
    const line = a[across];
    const start = Math.min(a[axis], b[axis]);
    const end = Math.max(a[axis], b[axis]);
    const half = wall.thicknessMm / 2;

    // Контур комнаты проходит по внутренней грани стены. Наружу — от комнаты.
    function adjacent(sign: number) {
      const inner = line - sign * half;
      return floor.rooms.find(({ contour }) => contour.some((p, i) => {
        const q = contour[(i + 1) % contour.length];
        return p[across] === inner && q[across] === inner &&
          Math.max(p[axis], q[axis]) > start && Math.min(p[axis], q[axis]) < end;
      }));
    }
    const positive = adjacent(1);
    const normal = positive ? 1 : -1;
    const room = positive ?? adjacent(-1);
    const openings = floor.openings.filter(o => o.wallId === wall.id).map(o => {
      const left = a[axis] === start ? start + o.offsetMm : end - o.offsetMm - o.widthMm;
      return {
        id: o.id, kind: o.type.toLowerCase(), start: left, end: left + o.widthMm,
        low: o.sillMm, high: o.sillMm + o.heightMm,
      };
    }).sort((l, r) => l.start - r.start);
    return {
      wallId: wall.id, roomId: room?.id, axis, line, start, end, normal,
      outside: line + normal * half, height: wall.heightMm, openings,
    };
  });
}

export type FacadeSide = ReturnType<typeof facadeSides>[number];

/** Прямоугольник на стене: вдоль неё и по высоте. */
type Zone = { start: number; end: number; low: number; high: number };
/** Свободные интервалы на заданной высоте. Все размеры в мм. */
export function freeSpans(side: { start: number; end: number; height: number; openings: Zone[] },
  gap: number, low = 0, high = side.height) {
  const spans: [number, number][] = [];
  let cursor = side.start + gap;
  const limit = side.end - gap;
  for (const o of side.openings) {
    if (o.high + gap <= low || o.low - gap >= high) continue;
    if (cursor < o.start - gap) spans.push([cursor, o.start - gap]);
    cursor = Math.max(cursor, o.end + gap);
  }
  if (cursor < limit) spans.push([cursor, limit]);
  return spans;
}

/** Отделка выступает из стены, поэтому её грань не спорит с гранью самой стены. Мм. */
export const skin = 12;

/**
 * Плоскости фасада: отрезки одной стены вместе, до наружных углов дома.
 * Проём по-прежнему помнит свою стену.
 */
export function facadePlanes(floor: Floor) {
  const sides = facadeSides(floor);
  const groups = new Map<string, FacadeSide[]>();
  for (const s of sides) {
    const at = s.axis + s.outside;
    groups.set(at, [...groups.get(at) ?? [], s]);
  }
  return Array.from(groups.values(), list => {
    const { axis, normal, line, outside } = list[0];
    const corner = (at: number) => {
      const turn = sides.find(s => s.axis !== axis && s.line === at);
      return turn ? turn.outside + turn.normal * skin : at;
    };
    return {
      // Тот же ключ стороны, по которому NearSide скрывает наружную стену.
      key: (axis === "x" ? "y" : "x") + line, axis, normal, outside: outside + normal * skin,
      start: corner(Math.min(...list.map(s => s.start))),
      end: corner(Math.max(...list.map(s => s.end))),
      height: Math.max(...list.map(s => s.height)),
      wallIds: list.map(s => s.wallId),
      openings: list.flatMap(s => s.openings.map(o => ({ ...o, wallId: s.wallId })))
        .sort((a, b) => a.start - b.start),
    };
  });
}
export type Plane = ReturnType<typeof facadePlanes>[number];

/** Какие детали есть у стиля и сколько места они просят. Все размеры в мм. */
export type Scheme = {
  base?: { height: number; depth: number };
  belt?: { height: number; depth: number; cap: number };
  cornice?: { height: number; depth: number; cap: number; dentils?: boolean };
  corner?: { kind: "board" | "quoin" | "pilaster"; width: number; min: number; depth: number };
  casing?: { width: number; min: number; depth: number; sill?: boolean; head?: boolean };
  shutters?: boolean;
  /** Рейки, плоская вставка или рамки на свободных простенках. */
  insert?: "slats" | "panel" | "moulding";
  /** side — запас по сторонам от двери, depth — вынос козырька. */
  entrance: { kind: "slab" | "gable" | "shed" | "portico" | "portal"; side: number; depth: number };
};
type Kind = "base" | "belt" | "cornice" | "corner" | "casing" | "shutter" | "insert" | "entrance" | "lamp";
export type Detail = {
  kind: Kind;
  /** Отделка из палитры, которой покрашена деталь. */
  part: "base" | "trim" | "accent" | "dark" | "frame";
  floor: number;
  key: string;
  /** Проём, к которому относится деталь. */
  of?: string;
  /** Центр и размеры в плане: x, высота, y. */
  box: [number, number, number, number, number, number];
};

const doorGap = 110, windowGap = 40;

/** Детали фасада в порядке важности: каждая следующая занимает только свободное место. */
export function facadeDetails(plan: { floors: Floor[] }, scheme: Scheme, mainDoor?: string, ahead = Infinity) {
  const details: Detail[] = [];
  const skipped: { kind: Kind; of: string; reason: string }[] = [];
  const lamps: (Zone & { key: string; axis: string; normal: number; outside: number; of: string })[] = [];
  let entrance: (ReturnType<typeof porch> & {}) | undefined;
  const last = plan.floors.length - 1;

  const levels = plan.floors.map((floor, i) => {
    const next = plan.floors[i + 1];
    return facadePlanes(floor).map(plane => ({
      plane, floor: i, y: floor.elevationMm,
      // Вертикальные границы свободной части стены: над цоколем и под карнизом.
      low: i ? 0 : scheme.base?.height ?? 0,
      high: plane.height - (next ? 0 : scheme.cornice?.height ?? 0),
      slab: next ? next.elevationMm - floor.elevationMm - floor.heightMm : 0,
      /** Занятые места. Окна и их наличники помечены: простенок между двумя окнами делится пополам. */
      busy: plane.openings.map((o): Zone & { window?: boolean } =>
        o.kind === "door" ? widen(o, doorGap) : { ...widen(o, windowGap), window: true }),
    }));
  });
  type Level = (typeof levels)[number][number];

  function widen<Z extends Zone>(z: Z, gap: number) {
    return { start: z.start - gap, end: z.end + gap, low: z.low, high: z.high + gap };
  }
  const free = (at: Level, low: number, high: number, busy = at.busy) =>
    freeSpans({ ...at.plane, openings: [...busy].sort((a, b) => a.start - b.start) }, 0, low, high);
  /** Кладёт брусок на стену. На углу дома деталь одной из сторон закрывает торец соседней. */
  function put(at: Level, kind: Kind, part: Detail["part"], z: Zone, depth: number, of?: string) {
    const { axis, start, end, outside, normal, key } = at.plane;
    let from = z.start, to = z.end;
    if (axis === "x") {
      if (from === start) from -= depth;
      if (to === end) to += depth;
    }
    const along = (from + to) / 2, across = outside + normal * depth / 2;
    const height = at.y + (z.low + z.high) / 2, h = z.high - z.low;
    details.push({ kind, part, floor: at.floor, key, ...(of && { of }), box: axis === "x"
      ? [along, height, across, to - from, h, depth]
      : [across, height, along, depth, h, to - from] });
  }

  // 1. Вход: сначала место двери и козырька, чтобы остальной декор его обошёл.
  function porch(at: Level, door: Plane["openings"][number]) {
    const center = (door.start + door.end) / 2, half = (door.end - door.start) / 2;
    const others = at.plane.openings.filter(o => o.id !== door.id);
    const room = free(at, door.high, door.high + 700, others).find(([a, b]) => a <= door.start && b >= door.end);
    const width = Math.min(half + scheme.entrance.side, room ? Math.min(center - room[0], room[1] - center) - 60 : 0);
    const depth = Math.min(scheme.entrance.depth, ahead - 150);
    for (const side of [-1, 1]) lamp(at, door, side, others);
    if (width < half + 100 || depth < 500) {
      skipped.push({ kind: "entrance", of: door.id, reason: "для козырька не хватает места перед дверью" });
      return;
    }
    at.busy.push({ start: center - width, end: center + width, low: 0, high: door.high + 200 });
    return {
      kind: scheme.entrance.kind, center, half: width, depth, door: half, high: door.high,
      // Выше начинается свес крыши или окно следующего этажа.
      top: at.plane.height + (at.floor < last ? at.slab : -40),
      axis: at.plane.axis, normal: at.plane.normal, outside: at.plane.outside, key: at.plane.key,
    };
  }
  function lamp(at: Level, door: Plane["openings"][number], side: number, others: Zone[]) {
    const center = side < 0 ? door.start - 300 : door.end + 300;
    const zone = { start: center - 70, end: center + 70, low: 1550, high: 1950 };
    if (!free(at, zone.low, zone.high, others).some(([a, b]) => a <= zone.start - 60 && b >= zone.end + 60)) return false;
    const { key, axis, normal, outside } = at.plane;
    lamps.push({ ...zone, low: at.y + zone.low, high: at.y + zone.high, key, axis, normal, outside, of: door.id });
    at.busy.push(widen({ ...zone, low: 0 }, 60));
    return true;
  }
  for (const at of levels[0]) for (const o of at.plane.openings) {
    if (o.kind !== "door") continue;
    const others = at.plane.openings.filter(v => v.id !== o.id);
    if (o.id === mainDoor) entrance = porch(at, o);
    else if (!lamp(at, o, 1, others)) lamp(at, o, -1, others);
  }

  for (const at of levels.flat()) {
    const { plane, slab, low, high } = at, H = plane.height;
    const whole = { start: plane.start, end: plane.end };
    // 2. Цоколь прерывается у дверей и остекления до пола.
    if (scheme.base && !at.floor) for (const [start, end] of free(at, 0, low)) {
      put(at, "base", "base", { start, end, low: -160, high: low - 30 }, scheme.base.depth);
      put(at, "base", "trim", { start, end, low: low - 30, high: low }, scheme.base.depth + 15);
    }
    // 3. Пояс закрывает перекрытие: окон на этой высоте нет.
    if (scheme.belt && slab) {
      const { height, depth, cap } = scheme.belt, h = Math.min(height, slab), from = H + (slab - h) / 2;
      put(at, "belt", "trim", { ...whole, low: from, high: from + h * (cap ? 0.75 : 1) }, depth);
      if (cap) put(at, "belt", "trim", { ...whole, low: from + h * 0.75, high: from + h }, depth + cap);
    }
    if (scheme.cornice && !slab) for (const [start, end] of free(at, high, H)) {
      const { height, depth, cap, dentils } = scheme.cornice, edge = high + height * 0.65;
      put(at, "cornice", "trim", { start, end, low: high, high: edge }, depth);
      put(at, "cornice", "trim", { start, end, low: edge, high: H }, depth + cap);
      const n = dentils ? Math.floor((end - start) / 190) : 0;
      for (let i = 0; i < n; i++) {
        const c = start + (i + 0.5) * (end - start) / n;
        put(at, "cornice", "trim", { start: c - 48, end: c + 48, low: edge - 85, high: edge }, depth + cap * 0.6);
      }
    }
    // 4. Углы.
    if (scheme.corner) for (const side of [-1, 1]) corner(at, side, scheme.corner);
  }
  function corner(at: Level, side: number, { kind, width, min, depth }: NonNullable<Scheme["corner"]>) {
    const { plane, low, high, slab } = at;
    const zone = (w: number): Zone => ({
      start: side < 0 ? plane.start : plane.end - w, end: side < 0 ? plane.start + w : plane.end, low, high: high + slab,
    });
    const w = [width, min].find(w => free(at, low, high).some(([a, b]) => a <= zone(w).start && b >= zone(w).end));
    if (!w) {
      skipped.push({ kind: "corner", of: plane.key, reason: "у угла не хватает места" });
      return;
    }
    at.busy.push(zone(w));
    if (kind === "quoin") {
      // Блоки по три ряда кирпича, длинные и короткие по очереди, на соседних сторонах — наоборот.
      const block = 3000 / 13;
      for (let k = Math.floor((at.y + low) / block); k * block < at.y + high + slab; k++) {
        const long = (k % 2 === 0) === (plane.axis === "x");
        const from = Math.max(low, k * block - at.y), to = Math.min(high + slab, (k + 1) * block - at.y - 12);
        if (to - from > 20) put(at, "corner", "trim", { ...zone(long ? w : Math.min(w, min)), low: from, high: to }, depth);
      }
      return;
    }
    put(at, "corner", "trim", zone(w), depth);
    if (kind === "pilaster") {
      put(at, "corner", "trim", { ...zone(w), high: low + 260 }, depth + 25);
      put(at, "corner", "trim", { ...zone(w), low: high - 150, high }, depth + 25);
    }
  }

  // 5. Наличники, затем ставни.
  for (const at of levels.flat()) for (const o of at.plane.openings) {
    const { casing } = scheme;
    const { low, high, plane } = at;
    if (!casing) continue;
    if (o.kind === "door") {
      const others = plane.openings.filter(v => v.id !== o.id)
        .map(v => widen(v, v.kind === "door" ? doorGap : windowGap));
      const span = free(at, 0, o.high + 100, others).find(([a, b]) => a <= o.start && b >= o.end);
      const w = span ? Math.min(100, o.start - span[0], span[1] - o.end, high - o.high) : 0;
      if (w < casing.min) {
        skipped.push({ kind: "casing", of: o.id, reason: "вокруг двери не хватает места для наличника" });
        continue;
      }
      const z = { low: 0, high: o.high };
      put(at, "casing", "trim", { ...z, start: o.start - w, end: o.start }, casing.depth, o.id);
      put(at, "casing", "trim", { ...z, start: o.end, end: o.end + w }, casing.depth, o.id);
      put(at, "casing", "trim", { start: o.start - w, end: o.end + w, low: o.high, high: o.high + w }, casing.depth, o.id);
      continue;
    }
    const mine = at.busy.filter(z => !z.window);
    const halves = plane.openings.filter(v => v.kind === "window" && v.id !== o.id).map((v): Zone => v.start >= o.end
      ? { ...v, start: (o.end + v.start) / 2 } : { ...v, end: (v.end + o.start) / 2 });
    const span = free(at, Math.max(low, o.low - casing.width), Math.min(high, o.high + casing.width), [...mine, ...halves])
      .find(([a, b]) => a <= o.start && b >= o.end) ?? [o.start, o.end];
    const w = Math.min(casing.width, o.start - span[0], span[1] - o.end, high - o.high, o.low > 0 ? o.low - low : Infinity);
    if (w < casing.min) {
      skipped.push({ kind: "casing", of: o.id, reason: "вокруг окна не хватает места для наличника" });
    } else {
      const { depth, sill, head } = casing, wide = { start: o.start - w, end: o.end + w };
      put(at, "casing", "trim", { ...wide, end: o.start, low: o.low, high: o.high }, depth, o.id);
      put(at, "casing", "trim", { ...wide, start: o.end, low: o.low, high: o.high }, depth, o.id);
      put(at, "casing", "trim", { ...wide, low: o.high, high: o.high + w }, depth, o.id);
      if (o.low > 0) put(at, "casing", "trim", { ...wide, low: o.low - w * (sill ? 0.6 : 1), high: o.low }, depth + (sill ? 35 : 0), o.id);
      if (head && o.high + w + 50 <= high)
        put(at, "casing", "trim", { start: wide.start - 35, end: wide.end + 35, low: o.high + w, high: o.high + w + 50 }, depth + 40, o.id);
      at.busy.push({ ...widen({ ...o, ...wide, low: o.low - w }, 40), window: true });
    }
    if (scheme.shutters) {
      const width = Math.min((o.end - o.start) / 2 - 20, 520), edge = Math.max(w, 0) + 20;
      const place = [[o.start - edge - width, o.start - edge], [o.end + edge, o.end + edge + width]];
      const spans = free(at, o.low, o.high, [...mine, ...halves]);
      if (width < 300 || !place.every(([s, e]) => spans.some(([a, b]) => a <= s && b >= e))) {
        skipped.push({ kind: "shutter", of: o.id, reason: "рядом с окном не хватает места для ставней" });
        continue;
      }
      for (const [start, end] of place) {
        shutter(at, { start, end, low: o.low, high: o.high }, o.id);
        at.busy.push({ start: start - 40, end: end + 40, low: o.low, high: o.high });
      }
    }
  }
  function shutter(at: Level, z: Zone, of: string) {
    const bar = 60, middle = (z.low + z.high) / 2;
    put(at, "shutter", "accent", { ...z, end: z.start + bar }, 40, of);
    put(at, "shutter", "accent", { ...z, start: z.end - bar }, 40, of);
    const inner = { start: z.start + bar, end: z.end - bar };
    for (const [a, b] of [[z.low, z.low + 80], [middle - 40, middle + 40], [z.high - 80, z.high]])
      put(at, "shutter", "accent", { ...inner, low: a, high: b }, 40, of);
    put(at, "shutter", "accent", { ...inner, low: z.low, high: z.high }, skin + 8, of);
    for (let y = z.low + 105; y < z.high - 100; y += 55)
      if (Math.abs(y + 15 - middle) > 65) put(at, "shutter", "accent", { ...inner, low: y, high: y + 30 }, 28, of);
  }

  // 6. Портал обшит деревом вокруг двери, остальные вставки занимают свободные простенки.
  if (entrance?.kind === "portal") {
    const at = levels[0].find(v => v.plane.key === entrance!.key)!, { center, half, door, high } = entrance;
    const z = { start: center - half, end: center + half, low: 0, high: high + 150 }, w = door + 100;
    put(at, "insert", "accent", { ...z, end: center - w }, 18);
    put(at, "insert", "accent", { ...z, start: center + w }, 18);
    put(at, "insert", "accent", { start: center - w, end: center + w, low: high + 100, high: z.high }, 18);
  }
  if (scheme.insert) for (const at of levels[0]) {
    const stack = levels.map(l => l.find(v => v.plane.key === at.plane.key)).filter(v => v !== undefined);
    if (scheme.insert === "moulding") stack.forEach(mouldings);
    else insert(stack, scheme.insert);
  }
  /** Вставка идёт через все этажи, если простенки совпали. Иначе у каждого этажа своя. */
  function insert(stack: Level[], kind: "slats" | "panel") {
    const lists = stack.map(v => free(v, v.low, v.high));
    const shared = lists.reduce((a, b) => a.flatMap(([s, e]) => b.map(([p, q]): [number, number] => [Math.max(s, p), Math.min(e, q)])));
    const door = entrance?.key === stack[0].plane.key ? entrance.center : undefined;
    const pick = (list: [number, number][]) => list.filter(([a, b]) => b - a >= 900).sort((p, q) => door === undefined
      ? q[1] - q[0] - (p[1] - p[0]) : Math.abs(p[0] + p[1] - 2 * door) - Math.abs(q[0] + q[1] - 2 * door))[0];
    const common = pick(shared);
    stack.forEach((at, i) => {
      const span = common ?? pick(lists[i]);
      if (!span) return;
      // У входа вставка стоит вплотную к двери, на других сторонах — посередине простенка.
      const width = Math.min(span[1] - span[0], kind === "slats" ? 2600 : 3200);
      const center = door === undefined ? (span[0] + span[1]) / 2 : span[0] > door ? span[0] + width / 2 : span[1] - width / 2;
      const z = { start: center - width / 2, end: center + width / 2, low: at.low, high: at.high + at.slab };
      if (kind === "panel") return put(at, "insert", "accent", z, 45);
      put(at, "insert", "dark", z, skin + 8);
      const n = Math.floor(width / 150);
      for (let k = 0; k < n; k++) {
        const c = z.start + (k + 0.5) * width / n;
        put(at, "insert", "accent", { ...z, start: c - 50, end: c + 50 }, 55);
      }
    });
  }
  /** Рамки из тонкого профиля: ритм классического фасада на глухой стене. */
  function mouldings(at: Level) {
    for (const [a, b] of free(at, at.low, at.high)) {
      if (b - a < 900) continue;
      const n = Math.max(1, Math.round((b - a) / 1900)), bay = (b - a) / n;
      for (let i = 0; i < n; i++) {
        const z = { start: a + i * bay + 170, end: a + (i + 1) * bay - 170, low: at.low + 260, high: at.high - 260 };
        put(at, "insert", "trim", { ...z, end: z.start + 45 }, 22);
        put(at, "insert", "trim", { ...z, start: z.end - 45 }, 22);
        const inner = { start: z.start + 45, end: z.end - 45 };
        put(at, "insert", "trim", { ...inner, low: z.low, high: z.low + 45 }, 22);
        put(at, "insert", "trim", { ...inner, low: z.high - 45, high: z.high }, 22);
      }
    }
  }
  return { details, lamps, entrance, skipped };
}
export type Facade = ReturnType<typeof facadeDetails>;

/** Детали не выше отметки top: в разрезе они не должны торчать над стеной. */
export function cutDetails(details: Detail[], top: number): Detail[] {
  return details.flatMap(d => {
    const [x, y, z, w, h, deep] = d.box, low = y - h / 2, high = Math.min(top, y + h / 2);
    return high > low ? [{ ...d, box: [x, (low + high) / 2, z, w, high - low, deep] }] : [];
  });
}
