import {
  bounds,
  inside,
  pieces,
  blocked,
  type Point,
  type Floor,
  type Room,
} from "./geometry.ts";
/**
 * Предмет мебели. x и y — центр на плане в мм, w и d — место на полу по осям плана.
 * turn — поворот вокруг вертикали: при нуле спинка смотрит на верхнюю сторону плана.
 * width и depth — собственные размеры предмета в метрах, h — высота в метрах.
 */
export type Obstacle = Point & {
  w: number;
  d: number;
  tag: string;
  turn: number;
  width: number;
  depth: number;
  h: number;
};
export type Layout = ReturnType<typeof furnish>;
type Portal = ReturnType<typeof pieces>[number];
type Extra = { tall?: boolean; at?: number; gap?: number; h?: number };
/** Важность предмета: по сумме выбирается лучший из четырёх поворотов комнаты. */
const weight: Record<string, number> = {
  bed: 14,
  kitchen: 14,
  bath: 10,
  shower: 8,
  toilet: 6,
  vanity: 6,
  boiler: 10,
  tank: 8,
  sofa: 9,
  tv: 5,
  table: 6,
  wardrobe: 5,
  desk: 4,
};
const heights: Record<string, number> = {
  kitchen: 0.9,
  fridge: 2,
  table: 0.76,
  chair: 0.8,
  sofa: 0.75,
  coffee: 0.42,
  tv: 0.6,
  bed: 0.55,
  nightstand: 0.55,
  wardrobe: 2.4,
  desk: 0.75,
  bath: 0.57,
  shower: 0.06,
  toilet: 0.42,
  boiler: 1.1,
  tank: 1.5,
  vanity: 0.85,
  shoes: 1.1,
  shelf: 0.62,
  plant: 0.9,
  armchair: 0.7,
};
export function stairsInside(f: Floor, r: Room) {
  const b = bounds(r.contour);
  return f.stairs.some(
    (t) =>
      t.x < b.x + b.w &&
      t.x + t.widthMm > b.x &&
      t.y < b.y + b.h &&
      t.y + t.lengthMm > b.y,
  );
}
export function furnish(f: Floor, r: Room) {
  const b = bounds(r.contour),
    cx = b.x + b.w / 2,
    cz = b.y + b.h / 2;
  const portals = pieces(f).filter(
    (s) =>
      s.kind !== "wall" &&
      s.x > b.x - 400 &&
      s.x < b.x + b.w + 400 &&
      s.y > b.y - 400 &&
      s.y < b.y + b.h + 400,
  );
  const home = bounds(f.rooms.flatMap((v) => v.contour)),
    mid = { x: home.x + home.w / 2, y: home.y + home.h / 2 };
  /** Двери именно этой комнаты. cost — цена открывания без мебели. */
  const doors = portals
    .filter(
      (p) =>
        p.kind === "door" &&
        [-1, 1].some((k) =>
          inside(
            {
              x: p.x + (p.horizontal ? 0 : k * (p.w / 2 + 100)),
              y: p.y + (p.horizontal ? k * (p.d / 2 + 100) : 0),
            },
            r.contour,
          ),
        ),
    )
    .map((p) => {
      const out = outOf(p, mid);
      return { p, out, cost: swingOf(p, f, [], out).cost };
    });
  // Сетка захватывает и проёмы: floor — здесь можно стоять, если нет мебели.
  const step = 100,
    cols = Math.ceil((b.w + 600) / step),
    parts = pieces(f);
  const cells = Array.from(
    { length: cols * Math.ceil((b.h + 600) / step) },
    (_, i) => {
      const c = {
        x: b.x - 300 + ((i % cols) + 0.5) * step,
        y: b.y - 300 + (Math.floor(i / cols) + 0.5) * step,
      };
      return {
        ...c,
        floor:
          (inside(c, r.contour) || doors.some((d) => touches(c, d.p, 1))) &&
          !blocked(c, parts, new Set()),
      };
    },
  );
  /** Место перед каждой дверью, куда мебель не ставят: метр вглубь, в тесной комнате — её треть. */
  const entries = doors.map(({ p }) => {
    const deep = Math.min(1000, (p.horizontal ? b.h : b.w) / 3),
      inward = p.horizontal ? Math.sign(cz - p.y) : Math.sign(cx - p.x);
    return p.horizontal
      ? { x: p.x, y: p.y + (inward * (p.d + deep)) / 2, w: p.w, d: deep }
      : { x: p.x + (inward * (p.w + deep)) / 2, y: p.y, w: deep, d: p.d };
  });
  /** За порогом должно быть где встать: 0,4 м², а в тесной комнате — треть пустого пола. */
  const roomy = Math.min(40, cells.filter((c) => c.floor).length / 3);
  const options = stairsInside(f, r)
    ? [arrange(0, true)]
    : [0, 1, 2, 3].flatMap((turn) =>
        /child/i.test(r.type)
          ? [arrange(turn, false), arrange(turn, false, -1)]
          : [arrange(turn, false)],
      );
  /** hand: −1 — кровать у другого угла той же стены. */
  function arrange(turn: number, empty: boolean, hand = 1) {
    const angle = (turn * Math.PI) / 2,
      sin = Math.round(Math.sin(angle)),
      cos = Math.round(Math.cos(angle));
    const w = (turn % 2 ? b.h : b.w) / 1000,
      d = (turn % 2 ? b.w : b.h) / 1000;
    const spots: Obstacle[] = [];
    /** facing: к какой стене стоит спинка — 0 верхняя, 1 левая, 2 нижняя, 3 правая. */
    function box(
      tag: string,
      x: number,
      z: number,
      width: number,
      depth: number,
      facing: number,
      h = heights[tag],
    ): Obstacle {
      const across = (turn + facing) % 2 === 1;
      return {
        tag,
        x: Math.round(cx + 1000 * (x * cos + z * sin)),
        y: Math.round(cz + 1000 * (z * cos - x * sin)),
        w: Math.round(1000 * (across ? depth : width)),
        d: Math.round(1000 * (across ? width : depth)),
        turn: angle + (facing * Math.PI) / 2,
        width,
        depth,
        h,
      };
    }
    function free(s: Obstacle, tall: boolean) {
      if (s.w <= 0 || s.d <= 0) return false;
      for (const dx of [-1, 1])
        for (const dy of [-1, 1])
          if (
            !inside(
              {
                x: s.x + dx * (s.w / 2 - 1),
                y: s.y + dy * (s.d / 2 - 1),
              },
              r.contour,
            )
          )
            return false;
      const near = (p: Point & { w: number; d: number }, gap: number) =>
        Math.abs(s.x - p.x) < (p.w + s.w) / 2 + gap &&
        Math.abs(s.y - p.y) < (p.d + s.d) / 2 + gap;
      if (
        portals.some((p) =>
          p.kind === "door" ? near(p, 480) : tall && near(p, 20),
        )
      )
        return false;
      if (entries.some((e) => near(e, 0))) return false;
      return !spots.some(
        (o) =>
          Math.abs(s.x - o.x) < (s.w + o.w) / 2 + 30 &&
          Math.abs(s.y - o.y) < (s.d + o.d) / 2 + 30,
      );
    }
    function put(
      tag: string,
      x: number,
      z: number,
      width: number,
      depth: number,
      facing = 0,
      extra: Extra = {},
    ) {
      const s = box(tag, x, z, width, depth, facing, extra.h);
      if (!free(s, !!extra.tall)) return false;
      spots.push(s);
      if (!passable(spots)) {
        spots.pop();
        return false;
      }
      return true;
    }
    /** Двигает предмет вдоль стен, начиная с места at (от -1 до 1), пока он не встанет. */
    function along(
      tag: string,
      walls: number[],
      sizes: [number, number][],
      extra: Extra = {},
    ) {
      for (const [width, depth] of sizes)
        for (const facing of walls) {
          const length = facing % 2 ? d : w,
            room = facing % 2 ? w : d;
          const half = (length - width) / 2 - 0.02,
            shift = room / 2 - depth / 2 - (extra.gap ?? 0.015);
          if (half < 0 || shift < 0) continue;
          const start = (extra.at ?? 0) * half;
          const tries = Array.from(
            { length: 41 },
            (_, i) => (i / 20 - 1) * half,
          )
            .concat(start)
            .sort((a, c) => Math.abs(a - start) - Math.abs(c - start));
          for (const t of tries)
            if (
              put(
                tag,
                facing === 1 ? -shift : facing === 3 ? shift : t,
                facing === 0 ? -shift : facing === 2 ? shift : t,
                width,
                depth,
                facing,
                extra,
              )
            )
              return { facing, at: t, shift };
        }
      return null;
    }
    const kitchen = /kitchen/i.test(r.type),
      lounge = /living/i.test(r.type),
      child = /child/i.test(r.type);
    if (empty) {
      // В комнате с лестницей мебель мешала бы проходу.
    } else if (kitchen || lounge) {
      let front = -d / 2;
      if (kitchen && w > 2.1) {
        const run =
          along("kitchen", [0], [[w - 0.05, 0.64]], { tall: true }) ||
          along(
            "kitchen",
            [0],
            [3.6, 3, 2.4, 1.8].filter((v) => v < w).map((v) => [v, 0.64]),
            { tall: true, at: -1 },
          );
        if (run) front += 0.66;
      }
      const back = d / 2 - front;
      if (lounge && w > 2.8 && back > 3) {
        // Зона отдыха — дальняя от кухни половина комнаты.
        const target = kitchen ? 0.35 : 0;
        const wide = Math.min(2.18, d * 0.6);
        const sofa =
          along("sofa", [1, 3], [[wide, 1.12]], { at: target, gap: 0.1 }) ||
          along("sofa", [2], [[2.18, 1.12]], { gap: 0.1 });
        if (sofa) {
          const opposite = (sofa.facing + 2) % 4,
            half = ((opposite % 2 ? d : w) - 1.63) / 2;
          along("tv", [opposite], [[1.63, 0.46]], {
            at: half > 0 ? Math.max(-1, Math.min(1, sofa.at / half)) : 0,
            tall: true,
          });
          const reach = sofa.shift - 0.56 - 0.35 - 0.45;
          const side = sofa.facing === 1 ? -1 : 1;
          if (sofa.facing === 2) put("coffee", sofa.at, reach, 0.9, 0.9);
          else put("coffee", side * reach, sofa.at, 0.9, 0.9);
        }
      }
      if (kitchen && back > 2.1) {
        const large = w > 4.4 && d > 5;
        const [tw, td] = large ? [1.61, 0.95] : [1.05, 1.05];
        const rows = [1.42, 1.3, 1.6, 1.9, 2.2, 1.18].map((z) => front + z);
        const columns = [0, -0.35, 0.35, -0.7, 0.7, -1, 1];
        search: for (const z of rows)
          for (const x of columns) {
            // Стулья задвинуты под стол, поэтому место проверяется для всей группы сразу.
            const group = box(
              "table",
              x,
              z,
              large ? 1.7 : 1.5,
              large ? 1.95 : 1.5,
              0,
            );
            if (!free(group, false)) continue;
            const before = spots.length;
            spots.push(box("table", x, z, tw, td, 0));
            for (const i of [-1, 1])
              for (const j of [-1, 1])
                spots.push(
                  large
                    ? box("chair", x + i * 0.38, z + j * 0.69, 0.49, 0.5, 1 - j)
                    : {
                        ...box("chair", x + i * 0.5, z + j * 0.5, 0.5, 0.5, 0),
                        turn: angle + Math.atan2(-i, -j),
                      },
                );
            if (passable(spots)) break search;
            spots.length = before;
          }
      }
      if (lounge) {
        for (const at of [0.95, -0.95])
          if (along("armchair", [2], [[0.6, 0.7]], { at, gap: 0.12 })) break;
        along("plant", [2, 1, 3], [[0.5, 0.5]], { at: 1, gap: 0.08 });
      }
    } else if (/bed/i.test(r.type)) {
      const large = w > 3.2 && d > 3.5;
      const width = large ? 1.6 : 1.5;
      const bed = along("bed", [0], [[width, 2.12]], { gap: 0.03 });
      if (bed) {
        for (const i of [-1, 1])
          put(
            "nightstand",
            bed.at + i * (width / 2 + 0.29),
            -d / 2 + 0.25,
            0.46,
            0.4,
          );
        along(
          "wardrobe",
          [2, 1, 3],
          [
            [2.4, 0.6],
            [1.8, 0.6],
            [1.2, 0.6],
            [0.9, 0.5],
          ],
          { tall: true, at: 1 },
        );
        along("armchair", [1, 3, 2], [[0.6, 0.7]], { at: 0.9, gap: 0.12 });
        along("plant", [2, 1, 3], [[0.45, 0.45]], { at: -1, gap: 0.08 });
      }
    } else if (child) {
      if (along("bed", [0], [[0.98, 2.05]], { at: -hand, gap: 0.03 })) {
        along("desk", hand > 0 ? [3, 0, 2, 1] : [1, 0, 2, 3], [[1.1, 0.56]], {
          at: -1,
        });
        along(
          "wardrobe",
          hand > 0 ? [2, 3, 1] : [2, 1, 3],
          [
            [1.6, 0.55],
            [1.2, 0.55],
            [0.8, 0.5],
          ],
          { tall: true, at: -1 },
        );
        along("shelf", [1, 3, 2, 0], [[0.79, 0.38]], { at: 0.5, tall: true });
      }
    } else if (/toilet/i.test(r.type)) {
      along("toilet", [0, 1, 3, 2], [[0.42, 0.56]], { at: 1 });
      along(
        "vanity",
        [0, 1, 3, 2],
        [
          [0.6, 0.42],
          [0.45, 0.35],
        ],
        { tall: true, at: -1 },
      );
    } else if (/boiler/i.test(r.type)) {
      along("boiler", [0, 1, 3, 2], [[0.6, 0.6]], { tall: true, at: -1 });
      along("tank", [0, 1, 3, 2], [[0.6, 0.6]], { tall: true });
    } else if (/bath|shower/i.test(r.type)) {
      const bath =
        d > 1.72 && w > 1.9
          ? along("bath", [3], [[Math.min(1.7, d - 0.06), 0.78]], { gap: 0.04 })
          : null;
      if (!bath)
        along(
          "shower",
          [3, 0],
          [
            [1.2, 0.9],
            [0.9, 0.9],
            [0.9, 0.8],
          ],
          { at: -1, gap: 0, tall: true },
        );
      along(
        "vanity",
        [0, 2, 1],
        [
          [1, 0.48],
          [0.8, 0.48],
          [0.6, 0.42],
        ],
        { tall: true },
      );
      along("toilet", [2, 1, 0], [[0.42, 0.56]], { at: 0.6 });
    } else if (/hall|corridor/i.test(r.type)) {
      along(
        "wardrobe",
        [1, 0, 2, 3],
        [
          [1.8, 0.45],
          [1.2, 0.45],
          [0.8, 0.45],
        ],
        { tall: true, at: 1 },
      );
      along("shoes", [0, 1, 2, 3], [[0.75, 0.26]], { tall: true });
      along("plant", [2, 3, 1], [[0.4, 0.4]], { at: 1, gap: 0.06 });
    } else
      for (const facing of [1, 3])
        along(
          "wardrobe",
          [facing],
          [
            [d - 0.1, 0.5],
            [Math.min(1.8, d - 0.3), 0.45],
            [0.9, 0.4],
          ],
          { tall: true },
        );
    // Кровать ставят подальше от двери: каждый метр ценится почти как письменный стол.
    const bed = spots.find((s) => s.tag === "bed"),
      away = bed
        ? Math.min(
            4,
            ...doors.map(
              ({ p }) => Math.hypot(bed.x - p.x, bed.y - p.y) / 1000,
            ),
          )
        : 0;
    const score =
      spots.reduce((n, s) => n + (weight[s.tag] || 1), 0) +
      away * 3 -
      turn * 0.01;
    return { angle, w, d, cx, cz, spots, score, child };
  }
  /**
   * С открытыми дверями человек входит в комнату через каждую дверь и доходит до остальных.
   * Заливка по сетке 10 см, правила столкновений те же, что в прогулке.
   */
  function passable(spots: Obstacle[]) {
    const swings = doors.map(({ p, out }) => swingOf(p, f, spots, out));
    // Мебель не должна отталкивать створку на другую сторону стены: там она перекроет чужой проход.
    if (swings.some((s, i) => s.cost > doors[i].cost)) return false;
    const leaves = swings.map((s, i) => leafOf(doors[i].p, s));
    const open = cells.map(
      (c) =>
        c.floor &&
        !occupied(c, spots, 200) &&
        !leaves.some((l) => touches(c, l)),
    );
    const starts = doors.map(({ p }) =>
      cells.findIndex((c, i) => open[i] && touches(c, p, 1)),
    );
    if (!starts.length) return true;
    if (starts.includes(-1)) return false;
    const seen = new Set([starts[0]]);
    for (const i of seen)
      for (const n of [
        i % cols ? i - 1 : -1,
        (i + 1) % cols ? i + 1 : -1,
        i - cols,
        i + cols,
      ])
        if (open[n]) seen.add(n);
    return (
      starts.every((s) => seen.has(s)) &&
      seen.size > open.filter(Boolean).length / 2 &&
      seen.size >= roomy
    );
  }
  return options.sort((a, c) => c.score - a.score)[0];
}
export function occupied(p: Point, spots: Obstacle[], radius = 185) {
  return spots.some(
    (s) =>
      Math.hypot(
        Math.max(0, Math.abs(p.x - s.x) - s.w / 2),
        Math.max(0, Math.abs(p.y - s.y) - s.d / 2),
      ) < radius,
  );
}
export function arrival(f: Floor, room: Room, spots: Obstacle[], start: Point) {
  const parts = pieces(f),
    empty = new Set<string>();
  const free = (p: Point) =>
    inside(p, room.contour) &&
    !blocked(p, parts, empty) &&
    !occupied(p, spots, 210);
  if (free(start)) return start;
  const b = bounds(room.contour);
  const candidates: Point[] = [];
  for (let x = b.x + 255; x < b.x + b.w - 220; x += 175)
    for (let y = b.y + 255; y < b.y + b.h - 220; y += 175)
      if (free({ x, y })) candidates.push({ x, y });
  const distance = (p: Point) => Math.hypot(p.x - start.x, p.y - start.y);
  return candidates.sort((a, b) => distance(a) - distance(b))[0] || room.anchor;
}
const doorCache = new WeakMap<Floor, Portal[]>();
function doorsOf(f: Floor) {
  let list = doorCache.get(f);
  if (!list) {
    list = pieces(f).filter((s) => s.kind === "door");
    doorCache.set(f, list);
  }
  return list;
}
/** Куда открывается дверь: туда, где створка не задевает мебель и не закрывает соседнюю дверь. x и y — середина открытой створки, мм. */
export function swingOf(p: Portal, f: Floor, spots: Obstacle[], out: number) {
  const w = (p.horizontal ? p.w : p.d) / 1000,
    t = (p.horizontal ? p.d : p.w) / 1000,
    leaf = w - 0.08;
  const options = [-1, 1].flatMap((side) =>
    [-1, 1].map((swing) => {
      const lx = side * (w / 2 - 0.04),
        lz = swing * (t / 2 + leaf / 2);
      const x = p.x + 1000 * out * (p.horizontal ? lx : lz),
        y = p.y + 1000 * out * (p.horizontal ? lz : -lx);
      const half = leaf * 500;
      const hits = spots.filter(
        (s) =>
          Math.abs(s.x - x) < s.w / 2 + (p.horizontal ? 60 : half) &&
          Math.abs(s.y - y) < s.d / 2 + (p.horizontal ? half : 60),
      ).length;
      const room = f.rooms.find((r) => inside({ x, y }, r.contour));
      const leafBox = leafOf(p, { x, y }),
        covers = doorsOf(f).some(
          (d) =>
            d.id !== p.id &&
            Math.abs(d.x - x) <
              (d.w + leafBox.w) / 2 + (d.horizontal ? 0 : 400) &&
            Math.abs(d.y - y) <
              (d.d + leafBox.d) / 2 + (d.horizontal ? 400 : 0),
        );
      // В коридоре створки мешали бы друг другу, поэтому дверь открывается в комнату.
      // На лестницу дверь не открывается: створка заняла бы площадку перед ступенями.
      const tight = !room
        ? 9
        : room.type === "stairs"
          ? 12
          : /hall|corridor/i.test(room.type)
            ? 2
            : 0;
      return {
        side,
        swing,
        x,
        y,
        cost: hits * 3 + (covers ? 8 : 0) + tight,
      };
    }),
  );
  return options.sort((a, b) => a.cost - b.cost)[0];
}
/** Место, которое занимает открытая створка. */
export function leafOf(p: Portal, at: Point) {
  const leaf = (p.horizontal ? p.w : p.d) - 80;
  return {
    x: at.x,
    y: at.y,
    w: p.horizontal ? 40 : leaf,
    d: p.horizontal ? leaf : 40,
  };
}
/** Человек в точке q задевает створку. */
export const touches = (
  q: Point,
  s: Point & { w: number; d: number },
  gap = 120,
) => Math.abs(q.x - s.x) < s.w / 2 + gap && Math.abs(q.y - s.y) < s.d / 2 + gap;
/** Сторона, на которую смотрит проём: от середины дома наружу. */
export const outOf = (p: Portal, mid: Point) =>
  Math.sign(p.horizontal ? p.y - mid.y : p.x - mid.x) || 1;
