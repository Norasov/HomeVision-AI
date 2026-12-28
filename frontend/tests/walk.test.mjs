import test from "node:test";
import assert from "node:assert/strict";
import { bounds, demo, inside, pieces } from "../src/geometry.ts";
import { furnish, outOf, swingOf } from "../src/layout.ts";
import { terraceSet } from "../src/world/site.ts";
import { closedRooms } from "./walk.mjs";
import ready from "../src/ready.json" with { type: "json" };
test("Every room can be entered and still has a bed", () => {
  for (const { title, plan } of [{ title: "demo", plan: demo }, ...ready])
    for (const floor of plan.floors) {
      assert.deepEqual(closedRooms(floor), [], title + " " + floor.number);
      for (const r of floor.rooms.filter((r) => /bed|child/.test(r.type)))
        assert.ok(
          furnish(floor, r).spots.some((s) => s.tag === "bed"),
          title,
        );
    }
});
test("Doors never open onto the stairs", () => {
  let checked = 0;
  for (const { id, plan } of ready)
    for (const f of plan.floors) {
      const b = bounds(f.rooms.flatMap((r) => r.contour)),
        mid = { x: b.x + b.w / 2, y: b.y + b.h / 2 },
        spots = f.rooms.flatMap((r) => furnish(f, r).spots);
      for (const stairs of f.rooms.filter((r) => r.type === "stairs"))
        for (const d of pieces(f).filter((p) => p.kind === "door")) {
          assert.ok(!inside(swingOf(d, f, spots, outOf(d, mid)), stairs.contour), id);
          checked++;
        }
    }
  assert.ok(checked > 0);
});
test("Terrace furniture never stands in front of the terrace door", () => {
  let checked = 0;
  for (const { id, plan } of ready) {
    const o = plan.site?.houseOffset;
    for (const door of pieces(plan.floors[0]).filter((p) => p.kind === "door" && p.external))
      for (const s of terraceSet(plan)) {
        checked++;
        const along = door.horizontal
          ? Math.abs(s.x - o.x - door.x) - s.w / 2
          : Math.abs(s.y - o.y - door.y) - s.h / 2;
        const away = door.horizontal
          ? Math.abs(s.y - o.y - door.y)
          : Math.abs(s.x - o.x - door.x);
        assert.ok(along >= 590 || away > 3500, id);
      }
  }
  assert.ok(checked > 0);
});
