import test from "node:test";
import assert from "node:assert/strict";
import {
  roomSize,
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

test("Stairs with a door in the long side start and end at the door", () => {
  // Лестница 2,56 × 4 м, дверь посередине её левой длинной стены.
  const wall = {
      ...f.walls[0],
      id: "W1",
      from: "N1",
      to: "N2",
      thicknessMm: 150,
    },
    door = f.openings.find((o) => o.type === "door");
  const frame = stairFrame(
    { x: 9090, y: 1760, widthMm: 2560, lengthMm: 4000 },
    {
      ...f,
      nodes: [
        { id: "N1", x: 9015, y: 1685 },
        { id: "N2", x: 9015, y: 5835 },
      ],
      walls: [wall],
      openings: [{ ...door, wallId: "W1", offsetMm: 1675, widthMm: 800 }],
    },
  );
  assert.ok(frame.around);
  const { L, W, landing } = frame,
    at = frame.around.door;
  const sample = (across, along, level) => {
    const z = along - L / 2;
    return frame.sample(
      {
        x: frame.cx + Math.cos(frame.angle) * across + Math.sin(frame.angle) * z,
        y: frame.cz - Math.sin(frame.angle) * across + Math.cos(frame.angle) * z,
      },
      level,
    );
  };
  // У двери ровная площадка на обоих этажах.
  for (const level of [0, 1]) {
    const door = sample(-W / 2 + 100, at, level);
    assert.ok(!door.forbidden);
    assert.ok(Math.abs(door.offset) < 1e-9);
    assert.ok(!frame.sample(frame.start(level).p, level).forbidden);
  }
  // Весь путь наверх проходим: высота растёт плавно и заканчивается у двери второго этажа.
  const path = [];
  for (let l = at; l < L - landing / 2; l += 40) path.push([-W / 4, l]);
  for (let x = -W / 4; x < W / 4; x += 40) path.push([x, L - landing / 2]);
  for (let l = L - landing / 2; l > landing / 2; l -= 40) path.push([W / 4, l]);
  for (let x = W / 4; x > -W / 4; x -= 40) path.push([x, landing / 2]);
  for (let l = landing / 2; l < at; l += 40) path.push([-W / 4, l]);
  let level = 0,
    height = 0;
  for (const [x, l] of path) {
    const s = sample(x, l, level);
    assert.ok(!s.forbidden, `${x} ${l} ${level}`);
    const now = level + s.offset;
    assert.ok(now >= height - 1e-9 && now - height < 0.13, `${height} ${now}`);
    height = now;
    level = s.level;
  }
  assert.equal(level, 1);
  assert.ok(Math.abs(height - 1) < 1e-9);
});
test("Room size is width by length, an L-shaped room has none", () => {
  const room = (...points) => ({
    contour: points.map(([x, y]) => ({ x, y })),
  });
  assert.equal(
    roomSize(room([100, 0], [4285, 0], [4285, 3000], [100, 3000])),
    "4,19 × 3 м",
  );
  assert.equal(
    roomSize(
      room([0, 0], [4000, 0], [4000, 2000], [2000, 2000], [2000, 3000], [0, 3000]),
    ),
    "",
  );
  for (const r of f.rooms) assert.match(roomSize(r), /^[\d,]+ × [\d,]+ м$/);
});
