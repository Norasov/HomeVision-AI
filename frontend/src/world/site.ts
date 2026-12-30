import { bounds, pieces, type Plan, type Point, type Rect } from "../geometry.ts";
import { facadeSides } from "../facade.ts";
/** Габариты внедорожника с запасом на двери, мм. */
const car = { w: 2500, l: 4800 };
type Area = { x: number; y: number; w: number; h: number };
const area = (r: Rect): Area => ({
  x: r.x,
  y: r.y,
  w: r.widthMm,
  h: r.lengthMm,
});
const overlap = (a: Area, b: Area, gap = 0) =>
  a.x < b.x + b.w + gap &&
  a.x + a.w > b.x - gap &&
  a.y < b.y + b.h + gap &&
  a.y + a.h > b.y - gap;
/** Дом в координатах участка. */
export function footprint(plan: Plan): Area {
  const b = bounds(plan.floors[0].nodes),
    o = plan.site!.houseOffset;
  return { x: b.x + o.x, y: b.y + o.y, w: b.w, h: b.h };
}
/** Входная дверь. У дома наружу ведёт ещё и дверь на террасу, поэтому важна сторона входа. */
export function frontDoor(plan: Plan) {
  const doors = pieces(plan.floors[0]).filter(
      (p) => p.kind === "door" && p.external,
    ),
    b = bounds(plan.floors[0].nodes);
  const facing = {
    north: (p: Point) => p.y < b.y + b.h * 0.1,
    south: (p: Point) => p.y > b.y + b.h * 0.9,
    west: (p: Point) => p.x < b.x + b.w * 0.1,
    east: (p: Point) => p.x > b.x + b.w * 0.9,
  }[plan.site?.entranceSide || ""];
  if (doors.length > 1) {
    const floor = plan.floors[0];
    const hall = floor.rooms.find(r => r.type === "hallway");
    const sides = facadeSides(floor);
    const main = hall && doors.find(p => sides.some(s =>
      s.roomId === hall.id && s.openings.some(o => o.id === p.id)
    ));
    if (main) return main;
  }
  return (facing && doors.find(facing)) || doors[0];
}
/** Вход: середина наружной двери и сторона, в которую она выходит. */
export function entrance(plan: Plan) {
  const door = frontDoor(plan);
  if (!door || !plan.site) return null;
  const f = footprint(plan),
    x = door.x + plan.site.houseOffset.x,
    y = door.y + plan.site.houseOffset.y;
  return {
    x,
    y,
    dx: door.horizontal ? 0 : Math.sign(x - f.x - f.w / 2),
    dy: door.horizontal ? Math.sign(y - f.y - f.h / 2) : 0,
    width: door.horizontal ? door.w : door.d,
  };
}
/** Двор для прогулки: своего участка у квартиры нет, поэтому она стоит на первом этаже среди газона. */
export function withYard(plan: Plan): Plan {
  const b = bounds(plan.floors[0].nodes),
    gap = 9000;
  return {
    ...plan,
    site: {
      widthMm: b.w + gap * 2,
      lengthMm: b.h + gap * 2,
      houseOffset: { x: gap - b.x, y: gap - b.y },
      objects: [],
    },
  };
}
/** Места по обе стороны входной двери, в координатах дома. */
export function doorstep(plan: Plan) {
  const e = entrance(plan);
  if (!e) return null;
  const o = plan.site!.houseOffset,
    car = parking(plan);
  const at = (l: number) => ({ x: e.x + e.dx * l, y: e.y + e.dy * l });
  const free = (p: Point) => {
    const me = { x: p.x - 400, y: p.y - 400, w: 800, h: 800 };
    return (
      !plan.site!.objects.some((s) => /garage|pool/i.test(s.type) && overlap(me, area(s))) &&
      !(car && Math.hypot(car.x - p.x, car.y - p.y) < 3000)
    );
  };
  const home = (p: Point) => ({ x: p.x - o.x, y: p.y - o.y });
  return {
    inside: home(at(-900)),
    outside: home([3400, 2600, 1800].map(at).find(free) || at(1100)),
  };
}
/** Плиты дорожки от крыльца до границы участка, в обход объектов сервера. */
export function pathway(plan: Plan) {
  const e = entrance(plan),
    s = plan.site;
  if (!e || !s) return [];
  const out: { x: number; y: number }[] = [];
  for (let l = 1900; ; l += 640) {
    const x = e.x + e.dx * l,
      y = e.y + e.dy * l;
    if (x < 300 || y < 300 || x > s.widthMm - 300 || y > s.lengthMm - 300)
      return out;
    if (
      s.objects.some(
        (o) =>
          !/garden/i.test(o.type) &&
          overlap({ x: x - 800, y: y - 800, w: 1600, h: 1600 }, area(o)),
      )
    )
      return out;
    out.push({ x, y });
  }
}
/**
 * Место для машины: навес, затем въезд, затем площадка перед гаражом.
 * Если въезд короче машины, она стоит поперёк, вдоль улицы.
 * Если машина задевает дом, дорожку или другой объект, места нет.
 */
export function parking(plan: Plan) {
  const s = plan.site;
  if (!s) return null;
  const walk = pathway(plan),
    house = footprint(plan),
    garage = s.objects.find((o) => /garage/i.test(o.type));
  for (const type of [/canopy/i, /driveway/i, /garage/i])
    for (const o of s.objects.filter((o) => type.test(o.type)))
      for (const across of o === garage ? [false] : [false, true]) {
        const w = across ? car.l : car.w,
          l = across ? car.w : car.l;
        if (o !== garage && (o.lengthMm < l - 300 || o.widthMm < w)) continue;
        const middle = o.x + o.widthMm / 2,
          side = Math.max(0, (o.widthMm - w) / 2),
          y =
            o === garage
              ? o.y + o.lengthMm + l / 2 + 400
              : o.y + o.lengthMm / 2,
          places = [middle, middle - side, middle + side];
        // Поперёк машина встаёт подальше от ворот гаража.
        if (across && garage) {
          const gate = garage.x + garage.widthMm / 2;
          places.sort((p, q) => Math.abs(q - gate) - Math.abs(p - gate));
        }
        for (const x of places) {
          // Проверяется сам кузов, а запас на двери нужен только от стен.
          const place = { x: x - w / 2, y: y - l / 2, w, h: l };
          const free =
            place.y >= 0 &&
            place.y + place.h <= s.lengthMm + 300 &&
            !overlap(place, house) &&
            !walk.some((p) =>
              overlap(place, { x: p.x - 700, y: p.y - 300, w: 1400, h: 600 }),
            ) &&
            !s.objects.some(
              (other) =>
                other !== o &&
                !/driveway|garden/i.test(other.type) &&
                overlap(place, area(other)),
            );
          if (free) return { x, y, across };
        }
      }
  return null;
}
/** Предметы набора мебели для террасы: границы по x и середина в модели, размер, м. */
const lounge = {
  sofa: { from: -1.05, to: 1.08, x: 0.085, z: 0, w: 1.89, d: 1.96 },
  left: { from: -9, to: -1.05, x: -1.64, z: 0.07, w: 1.1, d: 1.12 },
  right: { from: 1.08, to: 9, x: 1.66, z: 0.06, w: 1.06, d: 1.08 },
};
/** Мебель на террасе. Перед дверью всегда остаётся свободный проход во всю глубину. */
export function terraceSet(plan: Plan) {
  const s = plan.site,
    t = s?.objects.find((o) => /terrace/i.test(o.type));
  if (!s || !t) return [];
  const a = area(t),
    door = pieces(plan.floors[0])
      .filter((p) => p.kind === "door" && p.external)
      .map((p) => ({ x: p.x + s.houseOffset.x, y: p.y + s.houseOffset.y, across: p.horizontal }))
      .find((p) => overlap({ x: p.x - 1, y: p.y - 1, w: 2, h: 2 }, a, 400));
  const across = door ? door.across : a.w >= a.h,
    middle = { x: a.x + a.w / 2, y: a.y + a.h / 2 },
    house = footprint(plan);
  // Направление от дома: туда смотрит диван.
  const out = across
    ? { x: 0, y: Math.sign(middle.y - house.y - house.h / 2) || 1 }
    : { x: Math.sign(middle.x - house.x - house.w / 2) || 1, y: 0 };
  const start = across ? a.x : a.y,
    end = start + (across ? a.w : a.h),
    depth = across ? a.h : a.w,
    at = door ? (across ? door.x : door.y) : start - 600,
    turn = Math.atan2(out.x, out.y);
  const sides = [
    { from: start, to: at - 600 },
    { from: at + 600, to: end },
  ].sort((p, q) => q.to - q.from - (p.to - p.from));
  const items: { x: number; y: number; w: number; h: number; k: number; turn: number; dx: number; dy: number; from: number; to: number }[] = [];
  sides.forEach((side, i) => {
    // Кресло стоит по другую сторону прохода и повёрнуто к дивану.
    const toward = (sides[0].from - side.from) * (across ? Math.cos(turn) : -Math.sin(turn)),
      v = i ? (toward > 0 ? lounge.left : lounge.right) : lounge.sofa,
      k = Math.min(1, (side.to - side.from - 60) / (v.w * 1000), (depth - 300) / (v.d * 1000));
    if (k < 0.75) return;
    const u = (side.from + side.to) / 2,
      far = (v.d * k * 1000) / 2 + 120 - depth / 2,
      x = across ? u : middle.x + out.x * far,
      y = across ? middle.y + out.y * far : u;
    items.push({
      x,
      y,
      w: (across ? v.w : v.d) * k * 1000,
      h: (across ? v.d : v.w) * k * 1000,
      k,
      turn,
      // Начало координат модели относительно середины предмета, м.
      dx: -k * (v.x * Math.cos(turn) + v.z * Math.sin(turn)),
      dy: -k * (v.z * Math.cos(turn) - v.x * Math.sin(turn)),
      from: v.from,
      to: v.to,
    });
  });
  return items;
}
/** Деревья и кусты вдоль границ участка. Одинаковый план всегда даёт одинаковый сад. */
export function planting(plan: Plan) {
  const s = plan.site;
  if (!s) return { trees: [], shrubs: [] };
  let seed = 977;
  const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
  const house = footprint(plan),
    walk = pathway(plan),
    e = entrance(plan);
  const free = (x: number, y: number, r: number) => {
    const p = { x: x - r, y: y - r, w: r * 2, h: r * 2 };
    return (
      !overlap(p, house, 300) &&
      !walk.some((q) => Math.hypot(q.x - x, q.y - y) < r + 900) &&
      !s.objects.some((o) => !/garden/i.test(o.type) && overlap(p, area(o), 200))
    );
  };
  const trees: { x: number; y: number; k: number; turn: number; kind: number }[] =
      [],
    shrubs: { x: number; y: number; k: number; turn: number }[] = [];
  const total = Math.min(14, Math.round((s.widthMm + s.lengthMm) / 4500));
  for (let i = 0; i < 400 && trees.length < total; i++) {
    const side = i % 3,
      inset = 1500 + rnd() * 1400,
      t = rnd();
    // Сторона улицы остаётся открытой: оттуда виден фасад.
    const x = side === 0 ? inset : side === 1 ? s.widthMm - inset : t * s.widthMm,
      y = side < 2 ? 1500 + t * (s.lengthMm - 5000) : inset;
    // Между домом и улицей деревьев нет: они закрыли бы вход.
    if (e && (x - e.x) * e.dx + (y - e.y) * e.dy > -2500) continue;
    if (!free(x, y, 1500)) continue;
    if (trees.some((q) => Math.hypot(q.x - x, q.y - y) < 4200)) continue;
    trees.push({ x, y, k: 0.75 + rnd() * 0.35, turn: rnd() * 6.28, kind: trees.length % 4 });
  }
  for (const [ax, ay, bx, by] of [
    [350, 350, s.widthMm - 350, 350],
    [350, 350, 350, s.lengthMm - 500],
    [s.widthMm - 350, 350, s.widthMm - 350, s.lengthMm - 500],
  ]) {
    const l = Math.hypot(bx - ax, by - ay);
    for (let d = 0; d < l; d += 950) {
      const x = ax + ((bx - ax) * d) / l,
        y = ay + ((by - ay) * d) / l;
      if (free(x, y, 350)) shrubs.push({ x, y, k: 0.85 + rnd() * 0.3, turn: rnd() * 6.28 });
    }
  }
  // Зелень у стен дома: сплошной ряд прерывается у дверей, террасы и других объектов.
  const doors = pieces(plan.floors[0]).filter((p) => p.kind === "door" && p.external);
  const { x: hx, y: hy, w, h } = house,
    off = 720;
  for (const [ax, ay, bx, by] of [
    [hx, hy - off, hx + w, hy - off],
    [hx, hy + h + off, hx + w, hy + h + off],
    [hx - off, hy, hx - off, hy + h],
    [hx + w + off, hy, hx + w + off, hy + h],
  ]) {
    const l = Math.hypot(bx - ax, by - ay);
    for (let d = 500; d < l - 300; d += 820) {
      const x = ax + ((bx - ax) * d) / l,
        y = ay + ((by - ay) * d) / l;
      if (
        free(x, y, 380) &&
        !doors.some((p) => Math.hypot(p.x + s.houseOffset.x - x, p.y + s.houseOffset.y - y) < 2100)
      )
        shrubs.push({ x, y, k: 0.5 + rnd() * 0.25, turn: rnd() * 6.28 });
    }
  }
  return { trees, shrubs };
}
/** Свободное место перед входной дверью до ближайшей постройки или границы участка, мм. */
export function aheadOf(plan: Plan, side = 1100) {
  const door = frontDoor(plan),
    e = entrance(plan),
    s = plan.site;
  if (!door || !e || !s) return Infinity;
  const half = (door.horizontal ? door.d : door.w) / 2;
  const gaps = [e.dx > 0 ? s.widthMm - e.x : e.dx < 0 ? e.x : e.dy > 0 ? s.lengthMm - e.y : e.y];
  for (const o of s.objects) {
    if (/garden|driveway/i.test(o.type)) continue;
    const across = e.dx ? [o.y - e.y, o.y + o.lengthMm - e.y] : [o.x - e.x, o.x + o.widthMm - e.x];
    if (across[0] > side || across[1] < -side) continue;
    const gap = e.dx > 0 ? o.x - e.x : e.dx < 0 ? e.x - o.x - o.widthMm : e.dy > 0 ? o.y - e.y : e.y - o.y - o.lengthMm;
    if (gap + (e.dx ? o.widthMm : o.lengthMm) > half) gaps.push(Math.max(half, gap));
  }
  return Math.min(...gaps) - half;
}

/** Вылет от оси двери в мм. Оставляем место для двух ступеней и проход шириной с дверь. */
export function porchLayout(plan: Plan) {
  const e = entrance(plan), door = frontDoor(plan), s = plan.site;
  if (!e || !door || !s) return;
  const wall = (door.horizontal ? door.d : door.w) / 2;
  const side = e.dx ? Math.min(e.y, s.lengthMm - e.y) : Math.min(e.x, s.widthMm - e.x);
  const half = Math.min(e.width / 2 + 900, side);
  const depth = Math.min(1875 - wall, aheadOf(plan, half));
  if (half < e.width / 2 || depth < 600) return;
  const lower = wall + depth, upper = lower - Math.min(325, Math.floor(depth / 2));
  return { e, wall, lower, upper, half, pots: upper >= 1000 && half >= e.width / 2 + 850 };
}
