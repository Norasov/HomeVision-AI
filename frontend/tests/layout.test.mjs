import test from "node:test";
import assert from "node:assert/strict";
import { demo, inside, pieces, blocked } from "../src/geometry.ts";
import { furnish, arrival, occupied } from "../src/layout.ts";
import { furnitureWorld } from "../src/physics.ts";
import { parking } from "../src/world/site.ts";
const floor = demo.floors[0],
  layouts = floor.rooms.map((r) => furnish(floor, r)),
  spots = layouts.flatMap((a) => a.spots);
test("Every room has a walkable spawn", () => {
  for (const r of floor.rooms) {
    const p = arrival(floor, r, spots, r.anchor);
    assert.ok(inside(p, r.contour));
    assert.equal(occupied(p, spots), false);
    assert.equal(blocked(p, pieces(floor), new Set()), false);
  }
});
test("Furniture layout is deterministic and leaves doors free", () => {
  assert.deepEqual(
    layouts,
    floor.rooms.map((r) => furnish(floor, r)),
  );
  assert.ok(spots.some((s) => s.tag === "bed"));
  assert.ok(spots.some((s) => s.tag === "kitchen"));
  for (const d of pieces(floor).filter((b) => b.kind === "door"))
    assert.ok(!occupied(d, spots, 470));
});
test("Rapier detects obstacles and allows walking through free space", async () => {
  const world = await furnitureWorld(spots);
  try {
    for (const s of spots) assert.equal(world.blocked(s), true);
    for (const r of floor.rooms)
      assert.equal(world.blocked(arrival(floor, r, spots, r.anchor)), false);
  } finally {
    world.dispose();
  }
});
test("Car stands across a short driveway and does not block the garage", () => {
  const plan = {
    ...demo,
    mode: "house",
    site: {
      widthMm: 20000,
      lengthMm: 30000,
      houseOffset: { x: 1000, y: 12000 },
      objects: [
        { type: "driveway", x: 12500, y: 26000, widthMm: 7500, lengthMm: 4000 },
        { type: "garage", x: 16500, y: 20000, widthMm: 3500, lengthMm: 6000 },
      ],
    },
  };
  assert.deepEqual(parking(plan), { x: 14900, y: 28000, across: true });
  plan.site.objects.push({
    type: "pool",
    x: 12500,
    y: 26000,
    widthMm: 7500,
    lengthMm: 4000,
  });
  assert.equal(parking(plan), null);
});
/** Комната w × h мм с дверью посередине нижней стены. */
function lonely(type, w, h) {
  const at = [[-150, -150], [w + 150, -150], [w + 150, h + 150], [-150, h + 150]];
  const f = {
    number: 1,
    elevationMm: 0,
    heightMm: 2800,
    stairs: [],
    nodes: at.map(([x, y], i) => ({ id: String(i), x, y })),
    walls: at.map((_, i) => ({ id: String(i), from: String(i), to: String((i + 1) % 4), isExternal: true, heightMm: 2800, thicknessMm: 300 })),
    openings: [{ id: "d", wallId: "2", offsetMm: (w + 300 - 800) / 2, widthMm: 800, type: "door", heightMm: 2100, sillMm: 0 }],
    rooms: [],
  };
  const r = { id: "r", type, name: type, areaMm2: w * h, desiredAreaMm2: w * h, anchor: { x: w / 2, y: h / 2 }, contour: [[0, 0], [w, 0], [w, h], [0, h]].map(([x, y]) => ({ x, y })) };
  f.rooms = [r];
  return furnish(f, r).spots.map((s) => s.tag);
}
test("A toilet has no shower and a boiler room has its equipment", () => {
  for (const [w, h] of [[1200, 1500], [1500, 1200], [1200, 2400], [1700, 1600], [2400, 1200]]) {
    const tags = lonely("toilet", w, h);
    assert.ok(tags.includes("toilet") && tags.includes("vanity"), `${w} × ${h}: ${tags}`);
    assert.ok(!tags.includes("shower") && !tags.includes("bath"), `${w} × ${h}: ${tags}`);
  }
  for (const [w, h] of [[2000, 3000], [3000, 2000], [2500, 2500], [2000, 4000]])
    assert.deepEqual(lonely("boiler", w, h).filter((t) => /boiler|tank/.test(t)).sort(), ["boiler", "tank"], `${w} × ${h}`);
});
