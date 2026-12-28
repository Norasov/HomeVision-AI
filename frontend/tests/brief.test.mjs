import test from "node:test";
import assert from "node:assert/strict";
import { changeCount, roomsProblem, usualFloor } from "../src/brief.ts";
const room = (type, floor, count = 1) => ({ type, floor, count });
test("Incomplete room lists are explained before the request", () => {
  assert.equal(roomsProblem([], true, 2), "");
  assert.match(roomsProblem([room("living", 2)], true, 2), /этаж 1/);
  assert.match(roomsProblem([room("living")], true, 2), /этаж 2/);
  assert.match(
    roomsProblem([room("living"), room("hall", 2)], true, 2),
    /этаж 2/,
  );
  assert.equal(
    roomsProblem([room("living"), room("bedroom", null, 3)], true, 2),
    "",
  );
  assert.equal(roomsProblem([room("living")], true, 1), "");
  assert.match(
    roomsProblem([room("kitchenLiving"), room("bedroom")], false, 1),
    /прихожая/,
  );
  assert.match(
    roomsProblem([room("hallway"), room("bedroom")], false, 1),
    /кухню/,
  );
  assert.equal(
    roomsProblem([room("hallway"), room("kitchenLiving")], false, 1),
    "",
  );
});
test("A room without a floor goes where the server puts it", () => {
  assert.deepEqual(
    ["kitchen", "hallway", "hall", "bedroom"].map(usualFloor),
    [1, 1, 2, null],
  );
});
test("Ready projects have complete briefs and plans", async () => {
  const { default: list } = await import("../src/ready.json", {
    with: { type: "json" },
  });
  assert.equal(new Set(list.map((v) => v.id)).size, list.length);
  for (const { id, brief, plan } of list) {
    const house = brief.mode === "house";
    assert.equal(
      roomsProblem(brief.rooms, house, brief.house?.floors || 1),
      "",
      id,
    );
    assert.ok(/^\d+$/.test(brief.seed), id);
    assert.equal(plan.floors.length, brief.house?.floors || 1, id);
    assert.equal(!!plan.site, house, id);
  }
});
test("Rooms are counted by type and floor without repeated rows", () => {
  let list = changeCount([], "bedroom", 1);
  list = changeCount(list, "bedroom", 1);
  assert.deepEqual(list, [
    { required: true, type: "bedroom", count: 2, floor: null },
  ]);
  list[0].desiredAreaM2 = 14;
  list = changeCount(list, "bedroom", 1, 2);
  assert.deepEqual(
    list.map((r) => [r.count, r.floor, r.desiredAreaM2]),
    [
      [2, null, 14],
      [1, 2, 14],
    ],
  );
  list = changeCount(list, "bedroom", -1, 1);
  assert.equal(list.length, 2);
  for (let i = 0; i < 3; i++) list = changeCount(list, "bedroom", -1);
  assert.deepEqual(list, []);
});
