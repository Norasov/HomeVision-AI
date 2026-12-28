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
