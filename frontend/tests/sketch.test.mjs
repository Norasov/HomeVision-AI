import test from "node:test";
import assert from "node:assert/strict";
import { sketch } from "../src/sketch.ts";

test("sketch_ApartmentArea_UpdatesDefaultBedrooms", () => {
  const beds = (area) =>
    sketch({ totalAreaM2: area }, [], {}).levels[0].filter(
      (r) => r.type === "bedroom",
    ).length;
  assert.deepEqual([44, 45, 75, 76].map(beds), [1, 2, 2, 3]);
});

test("sketch_FourResidents_ShowsSecondBathroomWhereItFits", () => {
  const baths = (space, residents) =>
    sketch(space, [], {}, residents)
      .levels.flat()
      .filter((r) => r.type === "bathroom").length;
  assert.deepEqual(
    [undefined, 3, 4].map((n) => baths({ totalAreaM2: 65 }, n)),
    [1, 1, 2],
  );
  assert.equal(baths({ totalAreaM2: 44 }, 4), 1);
  assert.equal(baths({ totalAreaM2: 120, floors: 1 }, 4), 2);
  assert.equal(baths({ totalAreaM2: 160, floors: 2 }, 4), 2);
});

test("sketch_HouseDimensions_RespectsFloorsAndRoomWeights", () => {
  const rooms = [
    { type: "bedroom", count: 2, floor: 2, desiredAreaM2: 17 },
    { type: "living", count: 1, floor: 1 },
  ];
  const result = sketch({ widthMm: 10000, lengthMm: 8000, floors: 2 }, rooms, {
    living: 24,
  });
  assert.equal(result.area, 160);
  assert.equal(result.ratio, 1.25);
  assert.deepEqual(
    result.levels.map(
      (level) => level.filter((r) => r.type === "stairs").length,
    ),
    [1, 1],
  );
  assert.deepEqual(
    result.levels.map(
      (level) => level.filter((r) => r.type === "bedroom").length,
    ),
    [0, 2],
  );
  assert.equal(result.levels[1].find((r) => r.type === "bedroom").weight, 17);
  for (const level of result.levels) {
    assert.ok(Math.abs(level.reduce((s, r) => s + r.w * r.h, 0) - 1) < 1e-8);
    for (const r of level) {
      assert.ok(
        r.x >= 0 && r.y >= 0 && r.x + r.w <= 1.00001 && r.y + r.h <= 1.00001,
      );
    }
  }
});

test("sketch_EmptyDimension_NoMisleadingPlan", () => {
  assert.equal(sketch({ widthMm: 0, lengthMm: 8000 }, [], {}), null);
});

test("sketch_TwoFloors_StairsCoincide", () => {
  const plan = sketch({ totalAreaM2: 160, floors: 2 }, [], {});
  const stairs = plan.levels.map((level) =>
    level.find((r) => r.type === "stairs"),
  );
  assert.deepEqual(stairs[0], stairs[1]);
});

test("sketch_DesiredSizes_PreservesProportions", () => {
  const [a, b] = sketch(
    { totalAreaM2: 60 },
    [
      { type: "living", count: 1, desiredAreaM2: 20 },
      { type: "bedroom", count: 1, desiredAreaM2: 10 },
    ],
    {},
  ).levels[0];
  assert.ok(Math.abs(a.w * a.h - 2 * b.w * b.h) < 1e-8);
});

test("sketch_SingleWindowSide_TurnsLongSideToIt", () => {
  const ratio = (windowSides) => sketch({ totalAreaM2: 65, windowSides }, [], {}).ratio;
  assert.deepEqual([undefined, ["north"], ["east", "west"]].map(ratio), [1.5, 1.5, 1.5]);
  assert.deepEqual([["east"], ["west"]].map(ratio), [1 / 1.5, 1 / 1.5]);
});
