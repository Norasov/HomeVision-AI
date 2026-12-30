import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { bounds, demo, pieces } from "../src/geometry.ts";
import { facadeDetails, facadePlanes, facadeSides, freeSpans } from "../src/facade.ts";
import { choicesFor, choose, nextChoice } from "../src/appearance.ts";
import { frontDoor } from "../src/world/site.ts";

const family = JSON.parse(readFileSync(new URL("./family.json", import.meta.url)));
const [ground, upper] = family.floors;

test("Family_ИсходныйДом_ПятьОконИЮжныйВход", () => {
  const south = (floor) => {
    const b = bounds(floor.nodes);
    return pieces(floor).filter(p => p.external && p.horizontal &&
      p.y === b.y + b.h && p.kind !== "wall");
  };
  const windows = family.floors.map(f => pieces(f).filter(p => p.kind === "window").length);
  assert.deepEqual(windows, [2, 3]);
  assert.deepEqual(south(ground), [frontDoor(family)]);
  assert.equal(south(ground)[0].kind, "door");
  assert.deepEqual(south(upper).map(p => p.kind), ["window"]);
});

test("FacadeSides_РазворотСтен_ТеЖеПроёмыИНормали", () => {
  const reversed = structuredClone(ground);
  for (const w of reversed.walls) {
    const a = reversed.nodes.find(n => n.id === w.from);
    const b = reversed.nodes.find(n => n.id === w.to);
    const length = Math.abs(a.x - b.x) + Math.abs(a.y - b.y);
    for (const o of reversed.openings.filter(o => o.wallId === w.id))
      o.offsetMm = length - o.offsetMm - o.widthMm;
    [w.from, w.to] = [w.to, w.from];
  }
  reversed.openings.reverse();

  const sides = facadeSides(ground);
  assert.deepEqual(facadeSides(reversed), sides);
  assert.equal(sides.length, ground.walls.filter(w => w.isExternal).length);
  for (const f of family.floors) {
    for (const s of facadeSides(f)) {
      assert.ok(f.rooms.some(r => r.id === s.roomId));
      assert.equal(s.normal, s.line === -150 ? -1 : 1);
    }
  }
  const south = sides.find(s => s.wallId === "W10");
  assert.equal(south.axis, "x");
  assert.equal(south.line, 6850);
  assert.deepEqual(south.openings.map(o => [o.id, o.start, o.end]), [["D1", 4750, 5750]]);
});

test("FreeSpans_БлизкиеОкна_ОбщийЗазорИСвободныйПояс", () => {
  const wall = { start: 0, end: 5000, height: 2800, openings: [
    { start: 600, end: 1800, low: 900, high: 2400 },
    { start: 1900, end: 3200, low: 900, high: 2400 },
  ] };
  assert.deepEqual(freeSpans(wall, 100), [[100, 500], [3300, 4900]]);
  assert.deepEqual(freeSpans(wall, 100, 0, 800), [[100, 4900]]);
  assert.deepEqual(freeSpans({ ...wall, openings: [] }, 100), [[100, 4900]]);
  assert.deepEqual(freeSpans({ ...wall, end: 180, openings: [] }, 100), []);
});

test("FreeSpans_ВыходНаТеррасу_ЦокольПрерывается", () => {
  const wall = facadeSides(ground).find(s => s.wallId === "W15");
  assert.deepEqual(wall.openings.map(o => o.id), ["D6", "O2"]);
  assert.deepEqual(freeSpans(wall, 100, 0, 300), [[1845, 2146], [3146, 6750]]);
});

test("Choice_ПовторИПереход_СтабильныйЦиклБезДублей", () => {
  const choices = choicesFor(family, "modern");
  const initial = choose(choices, 7);
  assert.ok(choices.length >= 2);
  assert.equal(initial, choices[7 % choices.length]);
  assert.equal(choose(choices, 7), initial);
  assert.equal(nextChoice(choices, initial).styleId, "modern");
  assert.notEqual(nextChoice(choices, initial), initial);
  assert.equal(choices.reduce(c => nextChoice(choices, c), initial), initial);
  assert.equal(nextChoice([initial, initial], initial), initial);
});

test("Choice_КвартираИУсловныйДвор_ТолькоПрежнийВид", () => {
  const only = choicesFor(family, "legacy");
  assert.equal(nextChoice(only, only[0]), only[0]);
  assert.deepEqual(choicesFor({ ...demo, site: family.site }, "brick"), []);
  assert.deepEqual(choicesFor({ ...family, site: undefined }, "modern"), []);
  assert.equal(choose(choicesFor(demo, "modern"), 0), undefined);
});

test("FacadeDetails_СменаСтиляИОбратно_ДеталиПривязаныКСвоейСтене", () => {
  const plan = structuredClone(family);
  const original = JSON.stringify(plan);
  const result = [];
  for (const style of ["modern", "brick", "modern"]) {
    const appearance = choose(choicesFor(plan, style), 0);
    const { details } = facadeDetails(plan, appearance.look.scheme, frontDoor(plan).id);
    result.push({ appearance, details });
    plan.floors.forEach((f, i) => {
      const planes = new Map(facadePlanes(f).map(p => [p.key, p]));
      const level = details.filter(d => d.floor === i);
      assert.deepEqual([...new Set(level.map(d => d.key))].sort(), [...planes.keys()].sort());
      for (const { key, box: [x, , z] } of level) {
        const p = planes.get(key), across = p.axis === "x" ? z : x;
        assert.ok((across - p.outside) * p.normal > 0, "деталь стоит снаружи своей стены");
      }
    });
  }
  assert.deepEqual(result[0], result[2]);
  assert.equal(JSON.stringify(plan), original);
});
