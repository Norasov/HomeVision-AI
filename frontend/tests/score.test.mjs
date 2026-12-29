import test from "node:test";
import assert from "node:assert/strict";
import { scoreReasons } from "../src/score.ts";
const best = {
  doors: 25,
  light: 5,
  sun: 10,
  proportions: 15,
  pipes: 15,
  areas: 20,
  corridors: 10,
};
test("A perfect plan has seven good reasons and no weak ones", () => {
  const { good, weak } = scoreReasons(best);
  assert.equal(good.length, 7);
  assert.deepEqual(weak, []);
});
test("A lost part moves from good reasons to weak ones", () => {
  const { good, weak } = scoreReasons({ ...best, pipes: 0, corridors: 5 });
  assert.equal(good.length, 5);
  assert.deepEqual(weak, [
    "Санузлы стоят неудобно для труб",
    "Много места уходит на коридоры",
  ]);
});
test("A middle result is not mentioned", () => {
  const { good, weak } = scoreReasons({ ...best, areas: 13 });
  assert.equal(good.length, 6);
  assert.deepEqual(weak, []);
});
test("One bedroom without a door to the hallway is already weak", () => {
  const { weak } = scoreReasons({ ...best, doors: 20 });
  assert.equal(weak.length, 1);
  assert.match(weak[0], /прихожую/);
});
test("A run saved before the sun score says nothing about the sun", () => {
  const { sun: _, ...old } = best;
  const { good, weak } = scoreReasons({ ...old, light: 15 });
  assert.equal(good.length, 6);
  assert.deepEqual(weak, []);
});
