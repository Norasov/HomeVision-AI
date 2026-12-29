import { needsTwoBathrooms, usualFloor } from "./brief.ts";

type Space = {
  totalAreaM2?: number | null;
  widthMm?: number;
  lengthMm?: number;
  floors?: number;
  windowSides?: string[] | null;
};
type Wish = {
  type: string;
  count: number;
  floor?: number | null;
  desiredAreaM2?: number;
};
type Zone = {
  type: string;
  weight: number;
  x: number;
  y: number;
  w: number;
  h: number;
};

// Относительные веса для работы без справочника API.
const weights: Record<string, number> = {
  kitchenLiving: 26,
  kitchenDining: 18,
  living: 22,
  kitchen: 10,
  bedroom: 14,
  children: 12,
  bathroom: 5,
  toilet: 2.5,
  boiler: 7,
  hallway: 7,
  hall: 6,
  stairs: 8,
};

function defaults(
  house: boolean,
  floors: number,
  area: number,
  residents: number,
): Wish[] {
  const baths = needsTwoBathrooms(residents, area) ? 2 : 1;
  return house
    ? [
        { type: "living", count: 1 },
        { type: "kitchenDining", count: 1 },
        { type: "bedroom", count: 3 },
        ...Array.from({ length: floors }, (_, i) => ({
          type: "bathroom",
          count: floors === 1 ? baths : 1,
          floor: i + 1,
        })),
      ]
    : [
        { type: "kitchenLiving", count: 1 },
        { type: "bedroom", count: area < 45 ? 1 : area <= 75 ? 2 : 3 },
        { type: "bathroom", count: baths },
        { type: "hallway", count: 1 },
      ];
}

const sum = (zones: Zone[]) => zones.reduce((n, r) => n + r.weight, 0);

// Делим длинную сторону на две группы примерно равного веса.
// Координаты — доли эскиза, в расчёт настоящего плана они не попадают.
function divide(zones: Zone[], ratio: number, x = 0, y = 0, w = 1, h = 1) {
  if (zones.length < 2) {
    if (zones.length) Object.assign(zones[0], { x, y, w, h });
    return;
  }
  const total = sum(zones);
  let i = 1,
    part = zones[0].weight;
  while (i < zones.length - 1 && part + zones[i].weight / 2 < total / 2)
    part += zones[i++].weight;
  const dx = w * ratio >= h ? (w * part) / total : 0,
    dy = dx ? 0 : (h * part) / total;
  divide(zones.slice(0, i), ratio, x, y, dx || w, dy || h);
  divide(zones.slice(i), ratio, x + dx, y + dy, w - dx, h - dy);
}

export function sketch(
  space: Space,
  wishes: Wish[],
  sizes: Record<string, number>,
  residents = 0,
) {
  const floors = space.floors === 2 ? 2 : 1,
    house = !!space.floors;
  const { widthMm = 0, lengthMm = 0, totalAreaM2 } = space;
  const area = totalAreaM2 ?? (widthMm * lengthMm * floors) / 1e6;
  if (!(area > 0) || (totalAreaM2 == null && (widthMm <= 0 || lengthMm <= 0)))
    return null;
  // Если окна квартиры на одной стороне, сервер поворачивает к ней длинную сторону.
  const turned = !house && /^(east|west)$/.test(space.windowSides?.join() ?? "");
  const ratio = totalAreaM2 ? (turned ? 1 / 1.5 : 1.5) : widthMm / lengthMm;
  const levels: Zone[][] = Array.from({ length: floors }, () => []);
  function add(type: string, floor: number, desired?: number) {
    const weight = desired || sizes[type] || weights[type] || 4;
    levels[floor - 1].push({ type, weight, x: 0, y: 0, w: 1, h: 1 });
  }
  const rooms = wishes.length ? wishes : defaults(house, floors, area, residents);
  if (house) {
    add("hallway", 1, rooms.find((r) => r.type === "hallway")?.desiredAreaM2);
    if (floors === 2) {
      add("hall", 2, rooms.find((r) => r.type === "hall")?.desiredAreaM2);
      add("stairs", 1);
      add("stairs", 2);
    }
  }
  const free: Wish[] = [];
  for (const r of rooms) {
    if (house && ["hall", "hallway"].includes(r.type)) continue;
    const floor = floors === 1 ? 1 : r.floor || usualFloor(r.type);
    for (let i = 0; i < r.count; i++) {
      if (floor) add(r.type, floor, r.desiredAreaM2);
      else free.push(r);
    }
  }
  for (const r of free)
    add(r.type, sum(levels[0]) <= sum(levels[1]) ? 1 : 2, r.desiredAreaM2);
  for (const level of levels) {
    const main = level.filter(
      (r) => !["stairs", "hall", "hallway"].includes(r.type),
    );
    if (floors === 2) {
      // На обоих этажах оставляем одну полосу под лестницу и холл.
      const strip = Math.min(0.36, Math.max(0.16, 16 / (area / 2)));
      const stairs = level.find((r) => r.type === "stairs")!;
      const hall = level.find(
        (r) => r.type === "hall" || r.type === "hallway",
      )!;
      Object.assign(stairs, { x: 1 - strip, w: strip, h: 0.5 });
      Object.assign(hall, { x: 1 - strip, y: 0.5, w: strip, h: 0.5 });
      divide(
        main.sort((a, b) => b.weight - a.weight),
        ratio,
        0,
        0,
        1 - strip,
        1,
      );
    } else
      divide(
        level.sort((a, b) => b.weight - a.weight),
        ratio,
      );
  }
  return { area, ratio, levels };
}
