import test from "node:test";
import assert from "node:assert/strict";
import { existsSync, readFileSync, statSync } from "node:fs";
import { recipes } from "../src/world/materials.ts";

const root = new URL("../public/textures/", import.meta.url);
const assets = readFileSync(new URL("../ASSETS.md", import.meta.url), "utf8");
const facade = Object.entries(recipes).filter(([, [file]]) => file.startsWith("facade/"));

test("Recipes_ФасадныеМатериалы_ПолныйИОблегчённыйНаборЛежатВПроекте", () => {
  assert.ok(facade.length >= 9);
  for (const [name, [file, , base]] of facade) {
    const maps = [(base.tone ?? file) + "_color", file + "_normal", file + "_rough"];
    for (const map of maps) {
      const full = new URL(map + ".webp", root);
      const lite = new URL(map.replace("facade/", "facade/lite/") + ".webp", root);
      assert.ok(existsSync(full), `${name}: нет ${map}`);
      assert.ok(existsSync(lite), `${name}: нет облегчённой ${map}`);
      assert.ok(statSync(lite).size < statSync(full).size, `${name}: ${map} не легче`);
    }
  }
});

test("Recipes_ФасадныеМатериалы_ЕстьРазмерПовтораИРезервныйЦвет", () => {
  for (const [name, [, size, , fallback]] of facade) {
    assert.ok(size >= 0.5 && size <= 4, `${name}: повтор ${size} м`);
    assert.match(fallback ?? "", /^#[0-9a-f]{6}$/, `${name}: нет резервного цвета`);
  }
});

test("Assets_ФасадныеМатериалы_ЗаписаныИсточникИЛицензия", () => {
  for (const [name, [file]] of facade) assert.ok(assets.includes(file), `${name}: нет в ASSETS.md`);
  assert.match(assets, /facade-textures\.mjs/);
});
