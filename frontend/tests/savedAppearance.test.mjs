import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { choicesFor, lookName, styles } from "../src/appearance.ts";
import { fromSaved, toSaved, wrongField } from "../src/savedAppearance.ts";
import { editHistory, openHistory, roofSettings, settle, unsaved } from "../src/appearanceHistory.ts";
import ready from "../src/ready.json" with { type: "json" };
import plan from "./family.json" with { type: "json" };

const backend = "../../backend/";
const json = (path) => JSON.parse(readFileSync(new URL(path, import.meta.url), "utf8"));
const { bases, cases } = json(backend + "tests/HomeVision.Application.Tests/Appearance/cases.json");
const apartment = ready.find((r) => r.plan.mode === "apartment").plan;
const all = Object.keys(styles).flatMap((id) => choicesFor(plan, id));

test("Catalog_КопияСайта_СовпадаетССервером", () => {
  assert.deepEqual(
    json("../src/catalog.v1.json"),
    json(backend + "src/HomeVision.Application/Appearance/catalog.v1.json"),
    "Запустите npm run catalog",
  );
});

test("Catalog_ВсеВарианты_СобраныИзСуществующихКодов", () => {
  assert.equal(all.length, 21);
  for (const { styleId, variantId, look } of all.slice(1)) {
    const name = styleId + "/" + variantId;
    for (const part of ["scheme", "wall", "base", "trim", "accent", "door", "frame", "roof", "lamp"])
      assert.ok(look[part], `${name}: нет ${part}`);
    assert.ok(look.scheme.casing && look.scheme.entrance.kind && look.roof.cover && look.roof.edge, name);
  }
});

// Те же сочетания проверяет сервер: AppearanceCatalogTests
for (const { name, base, change, field } of cases)
  test(`Saved_${name}_${field ?? "допустимо"}`, () => {
    assert.equal(wrongField({ ...bases[base], ...change }), field ?? undefined);
  });

test("Saved_КаждыйВариантИКрыша_ЧитаетсяТакимЖе", () => {
  const roofs = [{}, { roofType: "gable", rise: 800 }, { roofType: "shed" }, { roofType: "hip", overhang: 100 }, { overhang: 0 }];
  for (const { styleId, variantId } of all)
    for (const manualRoof of roofs) {
      const settings = { appearance: { styleId, variantId }, manualRoof, light: 2 };
      const saved = toSaved(plan, settings);
      if (styleId === "legacy" && !manualRoof.roofType) {
        assert.equal(saved, null);    // прежний вид целиком — пустое поле, а не запись
        continue;
      }
      assert.equal(wrongField(saved), undefined, JSON.stringify(settings));
      const opened = { ...fromSaved(saved), light: 2 };
      assert.deepEqual(roofSettings(plan, opened), roofSettings(plan, settings));
      assert.deepEqual(toSaved(plan, opened), saved);
    }
});

// После «Тип крыши» и возврата к типу варианта запись не должна отличаться от нетронутой
test("Saved_РучнаяНастройкаРавнаВарианту_НеСчитаетсяРучной", () => {
  const saved = toSaved(plan, { appearance: { styleId: "brick", variantId: "red" }, manualRoof: { roofType: "gable", rise: 500 }, light: 0 });
  assert.deepEqual(fromSaved(saved), { appearance: { styleId: "brick", variantId: "red" }, manualRoof: {} });
});

test("Saved_КрутойУклонПотомВальмовая_УклонБерётсяПоТипу", () => {
  const settings = { appearance: { styleId: "modern", variantId: "white" }, manualRoof: { roofType: "gable" }, light: 2 };
  assert.equal(roofSettings(plan, settings).rise, 500);    // 0 плоской крыши сюда не попадает
  assert.equal(roofSettings(plan, { ...settings, manualRoof: { roofType: "hip", rise: 800 } }).rise, 400);
});

test("Saved_Квартира_ОформленияНет", () => {
  assert.equal(toSaved(apartment, { appearance: { styleId: "brick", variantId: "red" }, manualRoof: {}, light: 2 }), null);
});

// ПТ-80: вид из будущей версии каталога показать нельзя, но и затирать его нельзя
test("History_НеизвестнаяВерсияКаталога_ТолькоПросмотрСПредупреждением", () => {
  const h = openHistory(plan, { key: "p", access: "local", saved: { ...bases.modern, catalogVersion: 2 } });
  assert.equal(h.source.access, "read");
  assert.equal(h.unsupported, true);
  assert.equal(h.current.appearance.styleId, "legacy");
  assert.equal(openHistory(plan, { key: "p", access: "local", saved: bases.modern }).unsupported, false);
});

// Свет — настройка просмотра: из-за него не спрашиваем о потере оформления и не создаём версию
test("History_НесохранённоеОформление_НеЗависитОтСветаИТойЖеКрыши", () => {
  const h = openHistory(plan, { key: "p", access: "local", saved: bases.modern });
  assert.equal(unsaved(plan, h), false);
  assert.equal(unsaved(plan, editHistory(h, { ...h.current, light: 0 })), false);
  assert.equal(unsaved(plan, editHistory(h, { ...h.current, manualRoof: { overhang: 450 } })), false);
  const changed = editHistory(h, { ...h.current, manualRoof: { overhang: 100 } });
  assert.equal(unsaved(plan, changed), true);
  const saved = settle(changed);
  assert.equal(unsaved(plan, saved), false);
  assert.equal(unsaved(plan, editHistory(saved, "undo")), true);    // отмена после сохранения — снова правка
});

test("LookName_КодыИзСписка_ДаютПодпись", () => {
  assert.equal(lookName({ styleId: "brick", variantId: "red" }), "Кирпичный · Терракота");
  assert.equal(lookName({ styleId: null, variantId: null }), "");
  assert.equal(lookName(undefined), "");
  assert.equal(lookName({ styleId: "gothic", variantId: "one" }), "Неизвестное оформление");
});
