import test from "node:test";
import assert from "node:assert/strict";
import {
  asWishes,
  hasSize, changeCount, lacksBathroom, mergeBrief, oneSize, roomArea, roomSides, roomsProblem, sideFromEntrance, usualFloor, windowSides } from "../src/brief.ts";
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
  // Очищенное поле площади — не ноль метров, а «не указано»: сервер отклонял 0 вместе со сторонами.
  for (const areaM2 of [0, ""])
    assert.deepEqual(oneSize({ ...form.site, areaM2 }), {
      ...form.site,
      areaM2: null,
    });
  assert.equal(hasSize(form.site), true);
  assert.equal(hasSize({ areaM2: 600 }), true);
  assert.equal(hasSize({ areaM2: "", widthMm: 20000, lengthMm: 0 }), false);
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
test("Yard objects can be asked for as wishes", () => {
  assert.deepEqual(
    asWishes({
      garageSpaces: { value: 1, required: true },
      canopySpaces: { value: 0, required: true },
      pool: { required: true },
      terrace: null,
    }),
    {
      garageSpaces: { value: 1, required: false },
      pool: { required: false },
    },
  );
  // Просить нечего — значит, двор ни при чём.
  assert.equal(asWishes({ terrace: null, garden: { required: true } }), null);
  assert.equal(asWishes(undefined), null);
});
test("A room can be described by its sides", () => {
  assert.equal(roomArea({ width: 4, length: 5 }), 20);
  // Поле площади принимает десятые.
  assert.equal(roomArea({ width: 3.25, length: 4.15 }), 13.5);
  assert.equal(roomArea({ width: 4 }), null);
  assert.equal(roomArea({ width: 4, length: 0 }), null);
  const sides = { width: 4, length: 5 };
  assert.deepEqual(roomSides(sides, 20), sides);
  // Площадь поменял помощник или сам человек — старые стороны ей уже не соответствуют.
  assert.deepEqual(roomSides(sides, 18), {});
  assert.deepEqual(roomSides({ width: 4 }, 18), { width: 4 });
  assert.deepEqual(roomSides(undefined, 18), {});
});
test("A second bathroom is suggested to a family of four", () => {
  const bath = (count) => ({ type: "bathroom", count }),
    kitchen = { type: "kitchen", count: 1 },
    suggest = (residents, area, ...rooms) =>
      lacksBathroom(rooms, residents, area);
  assert.equal(suggest(4, 65, kitchen, bath(1)), true);
  assert.equal(suggest(4, 65, kitchen), true);
  assert.equal(suggest(3, 65, kitchen, bath(1)), false);
  // Два санузла бывают и одной записью, и двумя.
  assert.equal(suggest(5, 65, bath(2)), false);
  assert.equal(suggest(5, 65, bath(1), bath(1)), false);
  // Гостевой туалет — тоже второй санузел.
  assert.equal(suggest(4, 65, bath(1), { type: "toilet", count: 1 }), false);
  // В маленькую квартиру второй не помещается, а пустой список сервер заполнит сам.
  assert.equal(suggest(4, 59, kitchen, bath(1)), false);
  assert.equal(suggest(4, 65), false);
});
test("A toilet and a boiler room go to the first floor, a boiler room only to a house", () => {
  assert.equal(usualFloor("toilet"), 1);
  assert.equal(usualFloor("boiler"), 1);
  const rooms = [room("kitchenLiving"), room("hallway"), room("boiler")];
  assert.match(roomsProblem(rooms, false, 1), /котельная/);
  assert.equal(roomsProblem(rooms, true, 1), "");
});
test("Bathrooms without a floor are shared between the floors", () => {
  const merge = (floors, ...rooms) =>
    mergeBrief(
      { mode: "house", house: { totalAreaM2: 160, floors: 1 } },
      { mode: "house", house: { totalAreaM2: 200, floors }, rooms },
    ).rooms;
  const bath = (count, floor) => ({ type: "bathroom", count, floor });
  // «Внизу санузел, наверху санузел» помощник иногда записывает как два санузла без этажа.
  assert.deepEqual(merge(2, bath(2, null)), [bath(1, 1), bath(1, 2)]);
  assert.deepEqual(merge(2, bath(3, null)), [bath(2, 1), bath(1, 2)]);
  // Названный этаж, единственный санузел и одноэтажный дом не меняются.
  for (const [floors, room] of [
    [2, bath(2, 1)],
    [2, bath(1, null)],
    [1, bath(2, null)],
    [2, { type: "bedroom", count: 2, floor: null }],
  ])
    assert.deepEqual(merge(floors, room), [room]);
});
test("Window sides are every side but the entrance until the person chooses", () => {
  assert.deepEqual(windowSides({ entranceSide: "south" }), ["north", "east", "west"]);
  assert.deepEqual(windowSides({}), ["north", "east", "west"]);
  assert.deepEqual(windowSides({ entranceSide: "east", windowSides: ["west"] }), ["west"]);
  assert.deepEqual(windowSides({ windowSides: [] }), []);
});
test("A side is named as seen by someone who walks in", () => {
  const names = (entrance) => ["north", "east", "south", "west"].map((s) => sideFromEntrance(s, entrance));
  assert.deepEqual(names("south"), ["напротив входа", "справа от входа", "сторона входа", "слева от входа"]);
  assert.deepEqual(names("west"), ["слева от входа", "напротив входа", "справа от входа", "сторона входа"]);
});
test("The assistant keeps the chosen window sides unless it names new ones", () => {
  const form = { apartment: { totalAreaM2: 65, windowSides: ["north"] } };
  const sides = (apartment) => mergeBrief(form, { mode: "apartment", apartment }).apartment.windowSides;
  assert.deepEqual(sides({ totalAreaM2: 70 }), ["north"]);
  assert.deepEqual(sides({ totalAreaM2: 70, windowSides: ["east"] }), ["east"]);
});
