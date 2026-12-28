import { bounds, inside, pieces, blocked } from "../src/geometry.ts";
import {
  furnish,
  leafOf,
  occupied,
  outOf,
  swingOf,
  touches,
} from "../src/layout.ts";
/** Комнаты, в которые нельзя войти от прихожей, если все двери открыты. Правила те же, что в прогулке. */
export function closedRooms(floor) {
  const step = 50,
    parts = pieces(floor),
    spots = floor.rooms.flatMap((r) => furnish(floor, r).spots),
    b = bounds(floor.rooms.flatMap((r) => r.contour)),
    mid = { x: b.x + b.w / 2, y: b.y + b.h / 2 };
  const leaves = parts
    .filter((d) => d.kind === "door")
    .map((d) => leafOf(d, swingOf(d, floor, spots, outOf(d, mid))));
  const cols = Math.ceil(b.w / step),
    rows = Math.ceil(b.h / step),
    at = (i) => ({
      x: b.x + (i % cols) * step,
      y: b.y + Math.floor(i / cols) * step,
    });
  const open = Array.from({ length: cols * rows }, (_, i) => {
    const p = at(i);
    return (
      !blocked(p, parts, new Set()) &&
      !occupied(p, spots) &&
      !leaves.some((s) => touches(p, s))
    );
  });
  const cells = (r) =>
    open.flatMap((ok, i) => (ok && inside(at(i), r.contour) ? [i] : []));
  const hall = floor.rooms.find((r) => /^hall/.test(r.type)),
    // Начинаем с самого большого свободного куска прихожей.
    seen = cells(hall).reduce((best, i) => {
      if (best.has(i)) return best;
      const area = new Set([i]);
      for (const c of area)
        for (const n of [c - 1, c + 1, c - cols, c + cols])
          if (open[n] && Math.abs((n % cols) - (c % cols)) < 2) area.add(n);
      return area.size > best.size ? area : best;
    }, new Set());
  return floor.rooms
    .filter(
      (r) =>
        r.type !== "stairs" &&
        !(cells(r).filter((i) => seen.has(i)).length * step * step > 3e5),
    )
    .map((r) => r.name);
}
