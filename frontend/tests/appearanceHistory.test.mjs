import test from "node:test";
import assert from "node:assert/strict";
import { openHistory, editHistory, switchSource, dirty, preset, match } from "../src/appearanceHistory.ts";
import plan from "./family.json" with { type: "json" };

const source = { key: "run:r:1", access: "local" };
const first = openHistory(plan, source);
const blue = preset(match(plan, { styleId: "american", variantId: "blue" }), 1);
const paint = (h) => editHistory(h, blue);

test("History_ЦветКрышаОтменаВозвратСброс_СохраняетПорядок", () => {
  const painted = paint(first);
  const roof = editHistory(painted, { ...blue, manualRoof: { roofType: "hip" } });
  const undo = editHistory(roof, "undo");
  assert.deepEqual(undo.current, blue);
  assert.deepEqual(editHistory(undo, "redo").current, roof.current);
  assert.ok(dirty(roof));
  assert.equal(dirty(editHistory(roof, "reset")), false);
  assert.equal(editHistory(roof, roof.current), roof);
});

test("History_НоваяПравкаПослеОтмены_ОчищаетВозврат", () => {
  const undone = editHistory(paint(first), "undo");
  const changed = editHistory(undone, { ...blue, light: 3 });
  assert.equal(changed.future.length, 0);
  assert.equal(editHistory(changed, "redo"), changed);
});

test("History_ДваВариантаЗапуска_Независимы", () => {
  const a = paint(first);
  const b = switchSource(a, plan, { ...source, key: "run:r:2" });
  assert.equal(b.past.length, 0);
  assert.equal(dirty(b), false);
  assert.deepEqual(a.current, blue);
  assert.equal(switchSource(a, plan, source), a);
});

test("History_АвторскийВид_ТолькоЧтение", () => {
  const h = openHistory(plan, { key: "listing:1", access: "read", initial: blue });
  assert.deepEqual(h.current, blue);
  assert.equal(editHistory(h, first.current), h);
});
