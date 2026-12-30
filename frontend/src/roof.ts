import type { Plan, Rect } from "./geometry.ts";
import { entrance } from "./world/site.ts";

export const roofNames = {
  flat: "Плоская",
  shed: "Односкатная",
  gable: "Двускатная",
  hip: "Вальмовая",
};
export type RoofType = keyof typeof roofNames;
type Side = "west" | "east" | "north" | "south";
type Edges = Record<Side, number>;
type Input = { walls: Edges; top: number; entrance: Side };

// Координаты Three.js в мм. Высоты отсчитываем от верха стен.
export type Vertex = [x: number, height: number, z: number];
export type Face = { material: "metal" | "slope" | "wall" | "soffit"; points: Vertex[] };
export type RoofModel = {
  faces: Face[];
  bounds: Edges & { bottom: number; top: number };
};

export function roofInput(plan: Plan): Input | undefined {
  if (!plan.site || plan.mode !== "house") return;
  const floor = plan.floors.at(-1)!;
  const nodes = new Map(floor.nodes.map(n => [n.id, n]));
  const walls = { west: Infinity, east: -Infinity, north: Infinity, south: -Infinity };
  for (const wall of floor.walls) {
    if (!wall.isExternal) continue;
    const a = nodes.get(wall.from)!;
    const b = nodes.get(wall.to)!;
    const half = wall.thicknessMm / 2;
    if (a.x === b.x) {
      walls.west = Math.min(walls.west, a.x - half);
      walls.east = Math.max(walls.east, a.x + half);
    } else {
      walls.north = Math.min(walls.north, a.y - half);
      walls.south = Math.max(walls.south, a.y + half);
    }
  }
  const door = entrance(plan);
  const side = door?.dx ? (door.dx > 0 ? "east" : "west") : (door?.dy === -1 ? "north" : "south");
  return { walls, top: floor.elevationMm + floor.heightMm, entrance: side };
}

export function ridgeAlongX(walls: Edges, side: Side) {
  const width = walls.east - walls.west;
  const depth = walls.south - walls.north;
  return width === depth ? side === "north" || side === "south" : width > depth;
}

type Site = NonNullable<Plan["site"]>;

/** Нижняя грань свеса не ниже верха стен. Размеры препятствий соответствуют House.tsx. */
export function eaves(input: Input, site: Site, requested: number, barnhouse = false): Edges {
  const max = Math.max(0, Math.min(requested, barnhouse ? 100 : 450));
  const { walls, top } = input;
  const { x, y } = site.houseOffset;
  const west = x + walls.west, east = x + walls.east;
  const north = y + walls.north, south = y + walls.south;
  const limits = {
    west: Math.min(max, west), east: Math.min(max, site.widthMm - east),
    north: Math.min(max, north), south: Math.min(max, site.lengthMm - south),
  };
  const clearance = 20;
  if (top <= 2495 + clearance) limits[input.entrance] = 0;
  for (const o of site.objects) {
    const type = o.type.toLowerCase();
    const garage = type === "garage";
    const height = garage ? 2750 + o.widthMm / 4 + 270
      : type === "canopy" ? 2745 : type === "terrace" ? 160 : 0;
    if (height + clearance < top) continue;
    const pad = (garage ? 400 : type === "canopy" ? 150 : 0) + clearance;
    // Сохраняем зазор даже у углов, где проекции самих стен не перекрываются.
    const gaps = {
      west: west - o.x - o.widthMm, east: o.x - east,
      north: north - o.y - o.lengthMm, south: o.y - south,
    };
    if (Object.values(gaps).some(g => g >= max + pad)) continue;
    for (const side of Object.keys(gaps) as Side[]) {
      if (gaps[side] >= 0) limits[side] = Math.min(limits[side], gaps[side] - pad);
    }
  }
  for (const side of Object.keys(limits) as Side[]) limits[side] = Math.max(0, limits[side]);
  return limits;
}

function expanded(w: Edges, over: Edges): Edges {
  return {
    west: w.west - over.west, east: w.east + over.east,
    north: w.north - over.north, south: w.south + over.south,
  };
}

function ring(r: Edges, h: number): Vertex[] {
  return [[r.west, h, r.north], [r.east, h, r.north],
          [r.east, h, r.south], [r.west, h, r.south]];
}

/** Кольца обходятся от северо-запада по часовой стрелке на плане. */
function join(faces: Face[], lower: Vertex[], upper: Vertex[], material: Face["material"]) {
  lower.forEach((a, i) => {
    const j = (i + 1) % lower.length;
    const points = [lower[j], a, upper[i], upper[j]];
    const unique = points.filter((p, n) => points.findIndex(q =>
      q[0] === p[0] && q[1] === p[1] && q[2] === p[2]) === n);
    if (unique.length >= 3) faces.push({ material, points: unique });
  });
}

export function flatRoof(input: Input, over: Edges): RoofModel {
  const outer = expanded(input.walls, over);
  const inner = expanded(outer, { west: -140, east: -140, north: -140, south: -140 });
  const bottom = ring(outer, 0), edge = ring(outer, 320);
  const rim = ring(inner, 320), deck = ring(inner, 190);
  const faces: Face[] = [{ material: "soffit", points: bottom }];
  join(faces, bottom, edge, "metal");
  join(faces, edge, rim, "metal");
  join(faces, rim, deck, "metal");
  faces.push({ material: "metal", points: deck.slice().reverse() });
  return { faces, bounds: { ...outer, bottom: input.top, top: input.top + 320 } };
}

/** Стенки чердака, подшивка свеса и лобовая доска. */
function pitched(input: Input, outer: Edges, outline: (r: Edges) => Vertex[],
  height: (x: number, z: number) => number, panels: (edge: Vertex[]) => Vertex[][]): RoofModel {
  // Торец немного утоплен в стену, в том числе при нулевом свесе.
  const inner = expanded(input.walls, { north: -10, south: -10, west: -10, east: -10 });
  const base = outline(inner);
  const underside = (r: Edges) => outline(r).map(([x,,z]): Vertex => [x, 40 + height(x,z), z]);
  const wall = underside(inner), lip = underside(outer);
  const edge = lip.map(([x,y,z]): Vertex => [x, y + 140, z]);
  const faces: Face[] = [];
  // Внизу контур двускатной крыши также разделён в проекции конька.
  if (base.length === 6) {
    faces.push({ material: "soffit", points: [base[0],base[1],base[2],base[5]] },
      { material: "soffit", points: base.slice(2) });
  } else faces.push({ material: "soffit", points: base });
  join(faces, base, wall, "wall");
  join(faces, wall, lip, "soffit");
  join(faces, lip, edge, "metal");
  const slopes = panels(edge);
  for (const points of slopes) faces.push({ material: "slope", points: points.reverse() });
  const peak = Math.max(...slopes.flat().map(p => p[1]));
  return { faces, bounds: { ...outer, bottom: input.top, top: input.top + peak } };
}

export function shedRoof(input: Input, over: Edges): RoofModel {
  const r = expanded(input.walls, over);
  const height = (x: number, z: number) => {
    const distance = {
      north: r.south - z, south: z - r.north,
      west: r.east - x, east: x - r.west,
    };
    return distance[input.entrance] * 200 / 1000;
  };
  return pitched(input, r, rect => ring(rect, 0), height, edge => [edge]);
}

/** Профиль прежней двускатной крыши дома и гаража. Длины в единицах пролёта. */
export function gableProfile(span: number, slope: number) {
  const angle = Math.atan(slope);
  return { rise: span / 2 * slope, angle, length: span / 2 / Math.cos(angle) };
}

export function gableRoof(input: Input, over: Edges, risePer1000 = 500,
  alongX = ridgeAlongX(input.walls, input.entrance)): RoofModel {
  const { north, south, west, east } = input.walls;
  const center = alongX ? (north + south) / 2 : (west + east) / 2;
  const span = alongX ? south - north : east - west;
  const slope = risePer1000 / 1000;
  const extra = alongX ? Math.max(over.north, over.south) : Math.max(over.west, over.east);
  const peak = gableProfile(span, slope).rise + extra * slope;
  const outline = (r: Edges): Vertex[] => {
    const [nw, ne, se, sw] = ring(r, 0);
    return alongX
      ? [nw, ne, [r.east, 0, center], se, sw, [r.west, 0, center]]
      : [ne, se, [center, 0, r.south], sw, nw, [center, 0, r.north]];
  };
  return pitched(input, expanded(input.walls, over), outline,
    (x, z) => peak - Math.abs((alongX ? z : x) - center) * slope,
    ([a,b,c,d,e,f]) => [[a,b,c,f], [c,d,e,f]]);
}

export function hipRoof(input: Input, over: Edges): RoofModel {
  // Общий карниз и одинаковые уклоны оставляют конёк по центру стен.
  const gap = Math.min(...Object.values(over));
  const r = expanded(input.walls, { north: gap, south: gap, west: gap, east: gap });
  const width = r.east - r.west, depth = r.south - r.north;
  const half = Math.min(width, depth) / 2;
  const slope = 400 / 1000;
  const peak = 180 + half * slope;
  const first: Vertex = [r.west + half, peak, r.north + half];
  const last: Vertex = [r.east - half, peak, r.south - half];
  return pitched(input, r, rect => ring(rect, 0),
    (x,z) => Math.min(x-r.west, r.east-x, z-r.north, r.south-z) * slope,
    ([nw, ne, se, sw]) => {
      if (width === depth) return [[nw,ne,first], [ne,se,first], [se,sw,first], [sw,nw,first]];
      return width > depth
        ? [[nw,ne,last,first], [ne,se,last], [se,sw,first,last], [sw,nw,first]]
        : [[nw,ne,first], [ne,se,last,first], [se,sw,last], [sw,nw,first,last]];
    });
}

const evenly = (v: number): Edges => ({ north: v, south: v, west: v, east: v });

/**
 * Козырёк над входом. Начало координат — стена над дверью, вынос идёт в сторону +z.
 * room — сколько места есть по высоте. Если его мало, козырька нет.
 */
export function canopyRoof(kind: "gable" | "shed", half: number, depth: number, room: number) {
  const input: Input = {
    walls: { west: -half, east: half, north: 0, south: depth }, top: 0, entrance: "north",
  };
  // 180 мм — толщина самой кровли с подшивкой.
  const rise = Math.min(550, Math.floor((room - 180) / half * 1000));
  if (kind === "shed") return room >= depth / 5 + 180 ? shedRoof(input, evenly(0)) : undefined;
  return rise >= 150 ? gableRoof(input, evenly(0), rise, false) : undefined;
}

/** Крыша гаража повторяет конструкцию дома. high — сторона дома, к ней поднимается односкатная кровля. */
export function garageRoof(garage: Rect, site: Pick<Rect, "widthMm" | "lengthMm">, type: RoofType,
  rise: number, high: "west" | "east") {
  const { widthMm: width, lengthMm: depth, x, y } = garage;
  const input: Input = {
    walls: { west: -width / 2, east: width / 2, north: -depth / 2, south: depth / 2 }, top: 0, entrance: high,
  };
  const limit = (gap: number) => Math.max(0, Math.min(type === "gable" ? 100 : 150, gap));
  const over = {
    west: limit(x), east: limit(site.widthMm - x - width),
    north: limit(y), south: limit(site.lengthMm - y - depth),
  };
  switch (type) {
    case "flat": return flatRoof(input, over);
    case "shed": return shedRoof(input, evenly(0));
    // Крутой скат на гараже ограничен: его высоту учитывает расчёт свесов дома.
    case "gable": return gableRoof(input, over, Math.min(rise, 500), false);
    case "hip": return hipRoof(input, over);
  }
}

export function houseRoof(plan: Plan, type?: RoofType, requested = 450, rise = 500, short = false) {
  if (!type || !plan.site) return;
  const input = roofInput(plan);
  if (!input) return;
  const over = eaves(input, plan.site, requested, short);
  switch (type) {
    case "flat": return flatRoof(input, over);
    case "shed": return shedRoof(input, over);
    case "gable": return gableRoof(input, over, rise);
    case "hip": return hipRoof(input, over);
  }
}
