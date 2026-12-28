import test from "node:test";
import assert from "node:assert/strict";
import {
  stairFrame,
  demo,
  pieces,
  inside,
  blocked,
  bounds,
} from "../src/geometry.ts";
const f = demo.floors[0],
  walls = pieces(f);
test("apartment bounds and anchors", () => {
  assert.deepEqual(bounds(f.nodes), { x: -150, y: -150, w: 10300, h: 6800 });
  for (const r of f.rooms) assert.ok(inside(r.anchor, r.contour));
});
test("five passable doors with lintels and closing collision", () => {
  const doors = walls.filter((b) => b.kind === "door");
  assert.equal(doors.length, 5);
  for (const d of doors) {
    assert.equal(blocked(d, walls, new Set()), false);
    assert.ok(blocked(d, walls, new Set([d.id])));
    assert.ok(walls.some((b) => b.low === 2100 && b.x === d.x && b.y === d.y));
  }
});
test("windows block walking", () => {
  for (const b of walls.filter((b) => b.kind === "window"))
    assert.ok(blocked(b, walls, new Set()));
});
test("negative direction offset is measured from start node", () => {
  const g = structuredClone(f);
  g.walls[4].from = "11";
  g.walls[4].to = "10";
  g.openings[0].offsetMm = 300;
  assert.equal(pieces(g).find((b) => b.id === "0").x, 6825);
});

for (const horizontal of [true, false])
  test(
    "stairs turn with door and connect landings " + (horizontal ? "X" : "Y"),
    () => {
      const lower = structuredClone(f);
      lower.openings = lower.openings.slice(0, 1);
      const d = pieces(lower).find((v) => v.kind === "door");
      const rect = {
        x: d.x - (horizontal ? 4000 : 1000),
        y: d.y - (horizontal ? 1000 : 4000),
        widthMm: horizontal ? 4000 : 2000,
        lengthMm: horizontal ? 2000 : 4000,
      };
      const frame = stairFrame(rect, lower);
      function sample(across, along, level) {
        return frame.sample(
          {
            x:
              frame.cx +
              Math.cos(frame.angle) * across +
              Math.sin(frame.angle) * (along - 2000),
            y:
              frame.cz -
              Math.sin(frame.angle) * across +
              Math.cos(frame.angle) * (along - 2000),
          },
          level,
        );
      }
      assert.equal(sample(0, 300, 0).offset, 0);
      assert.ok(sample(-470, 2000, 0).offset > 0);
      assert.ok(sample(470, 2000, 0).forbidden);
      assert.equal(sample(470, 3600, 0).level, 1);
      assert.equal(
        sample(470, 3600, 0).offset,
        1 + sample(470, 3600, 1).offset,
      );
      assert.equal(sample(-470, 3600, 1).level, 0);
      assert.equal(Math.abs(sample(0, 300, 1).offset), 0);
    },
  );
