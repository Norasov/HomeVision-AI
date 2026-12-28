import test from "node:test";
import assert from "node:assert/strict";
import { changeCount, mergeBrief, oneSize, roomsProblem, usualFloor } from "../src/brief.ts";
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
test("The assistant's sizes never leave the form unusable", () => {
  const form = { site: { widthMm: 20000, lengthMm: 30000 }, residents: 3 };
  // Размер участка не назван — остаётся тот, что виден в форме.
  assert.deepEqual(mergeBrief(form, { site: { entranceSide: "north" } }).site, {
    entranceSide: "north",
    widthMm: 20000,
    lengthMm: 30000,
  });
  assert.equal("site" in mergeBrief(form, { site: null }), false);
  assert.deepEqual(mergeBrief(form, { site: { areaM2: 800 } }).site, {
    areaM2: 800,
  });
  // Форма показывает площадь, значит отправляется только она.
  assert.deepEqual(oneSize({ areaM2: 600, widthMm: 20000, lengthMm: 30000 }), {
    areaM2: 600,
    widthMm: null,
    lengthMm: null,
  });
  assert.deepEqual(oneSize(form.site), form.site);
});
test("An apartment from the assistant always gets a hallway", () => {
  const rooms = [room("kitchenLiving")],
    types = (brief) => mergeBrief({}, brief).rooms.map((r) => r.type);
  assert.deepEqual(types({ mode: "apartment", rooms }), [
    "kitchenLiving",
    "hallway",
  ]);
  assert.deepEqual(types({ mode: "house", rooms }), ["kitchenLiving"]);
  assert.deepEqual(types({ mode: "apartment" }), []);
});
