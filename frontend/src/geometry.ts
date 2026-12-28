export type Point = { x: number; y: number };
export type Rect = Point & { widthMm: number; lengthMm: number };
export type Room = {
  id: string;
  type: string;
  name: string;
  areaMm2: number;
  anchor: Point;
  contour: Point[];
};
export type Floor = {
  number: number;
  elevationMm: number;
  heightMm: number;
  nodes: (Point & { id: string })[];
  walls: {
    id: string;
    from: string;
    to: string;
    thicknessMm: number;
    isExternal: boolean;
    heightMm: number;
  }[];
  openings: {
    wallId: string;
    id: string;
    offsetMm: number;
    widthMm: number;
    heightMm: number;
    sillMm: number;
    type: string;
  }[];
  rooms: Room[];
  stairs: Rect[];
};
export type Plan = {
  mode: string;
  floors: Floor[];
  site?: {
    widthMm: number;
    lengthMm: number;
    houseOffset: Point;
    entranceSide?: string;
    objects: (Rect & { type: string })[];
  };
};
export function bounds(points: Point[]) {
  const xs = points.map((p) => p.x),
    ys = points.map((p) => p.y),
    x = Math.min(...xs),
    y = Math.min(...ys);
  return { x, y, w: Math.max(...xs) - x, h: Math.max(...ys) - y };
}
export function inside(p: Point, poly: Point[]) {
  let c = false;
  poly.forEach((b, i) => {
    const a = poly[(i + 1) % poly.length];
    if (
      a.y > p.y != b.y > p.y &&
      p.x < ((b.x - a.x) * (p.y - a.y)) / (b.y - a.y) + a.x
    )
      c = !c;
  });
  return c;
}
export function pieces(f: Floor) {
  const nodes = new Map(f.nodes.map((n) => [n.id, n]));
  return f.walls.flatMap((w) => {
    const a = nodes.get(w.from)!,
      b = nodes.get(w.to)!,
      dx = Math.sign(b.x - a.x),
      dy = Math.sign(b.y - a.y),
      len = Math.abs(a.x - b.x) + Math.abs(a.y - b.y);
    function segment(
      start: number,
      end: number,
      low = 0,
      high = w.heightMm,
      kind = "wall",
      id = w.id,
    ) {
      const mid = (start + end) / 2;
      return {
        x: a.x + dx * mid,
        y: a.y + dy * mid,
        w: dx ? end - start : w.thicknessMm,
        d: dy ? end - start : w.thicknessMm,
        low,
        high,
        kind,
        id,
        external: w.isExternal,
        horizontal: !!dx,
      };
    }
    const out: ReturnType<typeof segment>[] = [];
    let last = 0;
    for (const o of f.openings
      .filter((o) => o.wallId === w.id)
      .sort((a, b) => a.offsetMm - b.offsetMm)) {
      const l = o.offsetMm,
        r = l + o.widthMm,
        t = o.sillMm + o.heightMm;
      if (l > last) out.push(segment(last, l));
      if (o.sillMm) out.push(segment(l, r, 0, o.sillMm));
      if (t < w.heightMm) out.push(segment(l, r, t));
      out.push(segment(l, r, o.sillMm, t, o.type.toLowerCase(), o.id));
      last = r;
    }
    if (last < len) out.push(segment(last, len));
    return out;
  });
}
export function blocked(
  p: Point,
  parts: ReturnType<typeof pieces>,
  closed: Set<string>,
  radius = 205,
) {
  return parts.some(
    (b) =>
      b.low < 1700 &&
      b.high > 100 &&
      (b.kind !== "door" || closed.has(b.id)) &&
      Math.abs(p.x - b.x) < b.w / 2 + radius &&
      Math.abs(p.y - b.y) < b.d / 2 + radius,
  );
}
function room(
  type: string,
  name: string,
  x: number,
  y: number,
  w: number,
  h: number,
): Room {
  return {
    id: type,
    type,
    name,
    areaMm2: w * h,
    anchor: { x: x + w / 2, y: y + h / 2 },
    contour: [
      { x, y },
      { x: x + w, y },
      { x: x + w, y: y + h },
      { x, y: y + h },
    ],
  };
}
const sample: Floor = {
  number: 1,
  heightMm: 2800,
  elevationMm: 0,
  stairs: [],
  nodes: [
    [-150, -150],
    [4075, -150],
    [6475, -150],
    [10150, -150],
    [4075, 4425],
    [6475, 4425],
    [7625, 4425],
    [10150, 4425],
    [-150, 6650],
    [4075, 6650],
    [7625, 6650],
    [10150, 6650],
  ].map(([x, y], i) => ({ id: String(i + 1), x, y })),
  walls: [
    [1, 2],
    [2, 3],
    [3, 4],
    [9, 10],
    [10, 11],
    [11, 12],
    [5, 6],
    [6, 7],
    [7, 8],
    [4, 8],
    [8, 12],
    [1, 9],
    [2, 5],
    [5, 10],
    [3, 6],
    [7, 11],
  ].map(([a, b], i) => {
    const isExternal = i < 6 || (i >= 9 && i < 12);
    return {
      from: String(a),
      to: String(b),
      id: String(i + 1),
      isExternal,
      heightMm: 2800,
      thicknessMm: isExternal ? 300 : 150,
    };
  }),
  openings: [
    [5, 1275, 1000],
    [14, 675, 900],
    [7, 825, 800],
    [8, 175, 800],
    [16, 775, 800],
    [12, 2400, 2000],
    [2, 425, 1550],
    [3, 875, 1800],
  ].map(([a, offsetMm, widthMm], i) => ({
    id: String(i),
    wallId: String(a),
    offsetMm,
    widthMm,
    type: i < 5 ? "door" : "window",
    heightMm: i < 5 ? 2100 : 1500,
    sillMm: i < 5 ? 0 : 900,
  })),
  rooms: [
    room("kitchenLiving", "Кухня-гостиная", 0, 0, 4000, 6500),
    room("children", "Детская", 4150, 0, 2250, 4350),
    room("bedroom", "Спальня родителей", 6550, 0, 3450, 4350),
    room("hallway", "Прихожая", 4150, 4500, 3400, 2000),
    room("bathroom", "Санузел", 7700, 4500, 2300, 2000),
  ],
};
export const demo: Plan = { mode: "apartment", floors: [sample] };

/** Local Z runs from the door to the intermediate landing, X across both flights. */
export function stairFrame(s: Rect, lower: Floor) {
  const wide = s.widthMm > s.lengthMm,
    L = wide ? s.widthMm : s.lengthMm,
    W = wide ? s.lengthMm : s.widthMm;
  const cx = s.x + s.widthMm / 2,
    cz = s.y + s.lengthMm / 2;
  const dist = (p: Point) => Math.hypot(cx - p.x, cz - p.y);
  const door = pieces(lower)
    .filter((b) => b.kind === "door")
    .sort((a, b) => dist(a) - dist(b))[0];
  const flip = door && (wide ? door.x > cx : door.y > cz);
  const angle = (wide ? Math.PI / 2 : 0) + (flip ? Math.PI : 0);
  const landing = Math.min(880, L * 0.245);
  function local(p: Point) {
    const x = p.x - cx,
      z = p.y - cz;
    return {
      across: x * Math.cos(angle) - z * Math.sin(angle),
      along: L / 2 + x * Math.sin(angle) + z * Math.cos(angle),
    };
  }
  function sample(p: Point, level: number) {
    const { across, along } = local(p);
    if (Math.abs(across) > W / 2 || along < 0 || along > L) return null;
    const t = Math.min(1, Math.max(0, (along - landing) / (L - 2 * landing)));
    const middle = t === 1;
    const forbidden =
      t > 0 && !middle && (level === 0 ? across > -85 : across < 85);
    return {
      forbidden,
      offset: t * 0.5 * (level ? -1 : 1),
      level: middle && Math.abs(across) > 85 ? Number(across > 0) : level,
    };
  }
  return { angle, cx, cz, W, L, landing, sample };
}
