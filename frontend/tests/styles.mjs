/**
 * Стили фасада в браузере (ПТ-63 — ПТ-66). Части независимы, их можно запускать одновременно:
 *   node tests/styles.mjs --look modern brick    все варианты этих стилей с одного ракурса
 *   node tests/styles.mjs --sides modern brick   первый вариант с четырёх сторон (HOUSE, VARIANT)
 *   node tests/styles.mjs --roofs modern brick   четыре крыши на каждом стиле
 *   node tests/styles.mjs --light modern brick   утро, день, вечер, ночь и низкое качество
 *   node tests/styles.mjs --memory               повторный выбор ничего не загружает и не копит
 *   node tests/styles.mjs --fallback             одна карта не загрузилась
 *   node tests/styles.mjs --modes                выбор крыши, разрез, прогулка, фото
 *   node tests/styles.mjs --mobile               телефон 390 × 844
 * Адрес сайта — HOMEVISION_URL, кадры — в test-results/stage12.
 */
import assert from "node:assert/strict";
import { mkdirSync } from "node:fs";
import { chromium } from "playwright-core";
import { choicesFor, styles } from "../src/appearance.ts";
import family from "./family.json" with { type: "json" };

const url = process.env.HOMEVISION_URL || "http://localhost:5173/", out = "test-results/stage12/";
mkdirSync(out, { recursive: true });
const args = process.argv.slice(2), mode = args[0], only = args.slice(1);
const list = Object.keys(styles).filter(id => id !== "legacy" && (!only.length || only.includes(id)));

const browser = await chromium.launch({
  channel: "chrome",
  args: ["--use-angle=d3d11", "--enable-gpu", "--ignore-gpu-blocklist", "--enable-unsafe-swiftshader"],
});
/** Страница с готовым домом. problems — всё, чего в консоли быть не должно. */
async function open(house = "family", size = { width: 1050, height: 700 }, before) {
  const p = await browser.newPage({ viewport: size, reducedMotion: "reduce" });
  p.setDefaultTimeout(20000);
  p.on("dialog", d=>d.accept());
  const problems = [], files = [];
  let waiting = 0;
  p.on("request", () => waiting++);
  p.on("requestfinished", () => waiting--);
  p.on("requestfailed", () => waiting--);
  // Счётчики WebGL: сколько объектов живо и сколько вызовов рисования в кадре.
  await p.addInitScript(() => {
    const g = WebGL2RenderingContext.prototype, live = window.glLive = { Texture: 0, Buffer: 0, draws: 0 };
    for (const k of ["Texture", "Buffer"]) {
      const make = g["create" + k], drop = g["delete" + k];
      g["create" + k] = function () { live[k]++; return make.call(this); };
      g["delete" + k] = function (v) { if (v) live[k]--; return drop.call(this, v); };
    }
    for (const k of ["drawElements", "drawArrays", "drawElementsInstanced"]) {
      const draw = g[k];
      g[k] = function (...a) { live.draws++; return draw.apply(this, a); };
    }
  });
  p.on("pageerror", e => problems.push(e.message));
  p.on("console", m => m.type() === "error" && problems.push(m.text()));
  p.on("request", r => r.url().includes("/textures/") && files.push(new URL(r.url()).pathname));
  await before?.(p);
  await p.goto(url + "#ready/" + house);
  const click = name => p.getByRole("button", { name, exact: true }).first().click();
  const settle = async () => {
    await p.locator(".renderLoading").waitFor({ state: "hidden", timeout: 90000 });
    // Карты приходят после смены стиля: ждём, пока новых запросов не станет.
    for (let quiet = 0; quiet < 4; quiet = waiting ? 0 : quiet + 1) await p.waitForTimeout(200);
  };
  // У этих полей имя задано в aria-label, у остальных к нему добавлены варианты списка.
  const field = label => p.getByLabel(label, { exact: ["Фасад", "Тип крыши", "Этаж"].includes(label) }).and(p.locator("select")).first();
  const roofLabels = ["Тип крыши","Уклон крыши","Свес"];
  const value = async label => {
    await click("Фасады");
    if (roofLabels.includes(label)) await click("Крыша");
    const v = await field(label).inputValue();
    await click("Свернуть панель");
    return v;
  };
  const next = async () => {
    await click("Фасады");
    await click("Другой вариант");
    await click("Свернуть панель");
  };
  const set = async (values, toolbar) => {
    for (const [label, value] of Object.entries(values)) {
      const editor = label === "Фасад" || roofLabels.includes(label);
      if (!toolbar) await click(editor ? "Фасады" : "Параметры");
      if (roofLabels.includes(label)) await click("Крыша");
      await field(label).selectOption(value);
      if (!toolbar) await click(editor ? "Свернуть панель" : "Параметры");
    }
  };
  const variant = async (style, n) => {
    await click("Фасады");
    const select = field("Фасад");
    if (await select.inputValue() !== style) await select.selectOption(style);
    const name = choicesFor(family,style)[n].name;
    await p.locator(".swatches button").filter({hasText:name}).first().click();
    const selected = await p.locator('.swatches button[aria-pressed="true"]').innerText();
    await click("Свернуть панель");
    return selected.replace(/^✓\s*/,"");
  };
  /** OrbitControls поворачивает камеру с коэффициентом 0,6. */
  const orbit = async (degrees, up = 0) => {
    const dx = degrees / 360 * size.height / 0.6;
    await p.mouse.move(size.width / 2, size.height / 2);
    await p.mouse.down();
    await p.mouse.move(size.width / 2 + dx, size.height / 2 + up, { steps: 6 });
    await p.mouse.up();
  };
  const zoom = async n => {
    await p.mouse.move(size.width / 2, size.height / 2);
    for (let i = 0; i < Math.abs(n); i++) { await p.mouse.wheel(0, Math.sign(n) * -240); await p.waitForTimeout(60); }
  };
  const shot = async id => {
    await settle();
    await p.screenshot({ path: out + id + ".jpg", quality: 92 });
  };
  await click("3D-макет");
  await p.locator("canvas").first().waitFor();
  await settle();
  return { p, click, set, value, next, variant, orbit, zoom, shot, settle, problems, files };
}

/** Дом целиком днём — общее начало почти всех частей. */
async function outside(...options) {
  const s = await open(...options);
  await s.click("Весь дом");
  await s.set({ "Свет": "1" });
  return s;
}
const house = process.env.HOUSE ?? "family";
const parts = {
  async "--look"() {
    const s = await outside();
    for (const style of list) {
      const choices = choicesFor(family, style);
      assert.ok(choices.length >= 3);
      for (let n = 0; n < choices.length; n++) {
        assert.equal(await s.variant(style, n), choices[n].name);
        // Крыша — та, с которой вариант стоит в каталоге.
        assert.equal(await s.value("Тип крыши"), choices[n].look.roof.type);
        await s.shot(style + "-" + (n + 1));
        console.log(style, choices[n].name);
      }
    }
    return s;
  },
  async "--sides"() {
    const s = await outside(house);
    for (const style of list) {
      await s.variant(style, Number(process.env.VARIANT ?? 0));
      await s.click("Вернуть ракурс");
      await s.zoom(4);
      await s.orbit(0, -40);
      for (let side = 0; side < 4; side++) {
        await s.shot([house, style, "side" + side].join("-"));
        await s.orbit(90);
      }
    }
    return s;
  },
  async "--roofs"() {
    const s = await outside(house);
    for (const style of list) {
      await s.variant(style, 0);
      for (const type of ["flat", "shed", "gable", "hip"]) {
        await s.set({ "Тип крыши": type });
        await s.shot([house, style, "roof", type].join("-"));
      }
    }
    return s;
  },
  async "--light"() {
    const s = await outside(house);
    for (const style of list) {
      await s.variant(style, 0);
      for (const light of ["0", "1", "2", "3"]) {
        await s.set({ "Свет": light });
        await s.shot([house, style, "light" + light].join("-"));
      }
      await s.set({ "Качество": "1" });
      await s.shot([house, style, "low"].join("-"));
      await s.set({ "Качество": "0" });
    }
    return s;
  },
  async "--memory"() {
    const s = await outside();
    const circle = async () => {
      for (const style of list) await s.variant(style, 0);
      await s.settle();
      return s.p.evaluate(async () => {
        const { Texture, Buffer } = window.glLive, was = window.glLive.draws;
        let frames = 0;
        await new Promise(done => { const tick = () => ++frames < 20 ? requestAnimationFrame(tick) : done(); requestAnimationFrame(tick); });
        return { Texture, Buffer, draws: Math.round((window.glLive.draws - was) / frames) };
      });
    };
    await circle();
    const loaded = s.files.length, first = await circle(), second = await circle();
    console.log("карт загружено", loaded, first, second);
    assert.equal(s.files.length, loaded, "повторный выбор загрузил карты снова");
    assert.equal(new Set(s.files).size, s.files.length, "одна карта загружена дважды");
    assert.ok(second.Texture <= first.Texture && second.Buffer <= first.Buffer, "объекты WebGL копятся");
    return s;
  },
  async "--fallback"() {
    const s = await outside("family", undefined, p => p.route("**/facade/**brick_gold_color*", r => r.abort()));
    await s.variant("brick", 0);
    await s.shot("fallback-day");
    await s.set({ "Свет": "3" });
    await s.shot("fallback-night");
    // Сообщает о сбое сам браузер. Других ошибок быть не должно.
    assert.ok(s.problems.length > 0);
    s.problems = s.problems.filter(m => !m.includes("Failed to load resource"));
    return s;
  },
  async "--modes"() {
    const s = await outside();
    await s.variant("american", 0);
    // Свою крышу следующий вариант не меняет, каталожную — меняет.
    await s.set({ "Тип крыши": "hip" });
    await s.next();
    assert.equal(await s.value("Тип крыши"), "hip");
    await s.variant("scandinavian", 0);
    await s.next();
    assert.equal(await s.value("Тип крыши"), "shed");
    await s.variant("modern", 0);
    await s.set({ "Свес": "100" });
    await s.next();
    await s.next();
    assert.equal(await s.value("Свес"), "100");
    await s.variant("scandinavian", 0);
    assert.equal(await s.value("Свес"), "300");
    await s.set({ "Уклон крыши": "800", "Тип крыши": "shed" });
    await s.next();
    await s.next();
    assert.equal(await s.value("Тип крыши"), "shed");
    await s.set({ "Тип крыши": "gable" });
    assert.equal(await s.value("Уклон крыши"), "800");
    await s.variant("barnhouse", 0);
    assert.equal(await s.value("Свес"), "100");
    for (const style of list) {
      await s.variant(style, 0);
      await s.click("В разрезе");
      await s.shot("cut-" + style);
      await s.set({ "Этаж": "1" }, true);
      await s.shot("cut2-" + style);
      await s.set({ "Этаж": "0" }, true);
      await s.click("Весь дом");
    }
    const download = s.p.waitForEvent("download", { timeout: 60000 });
    await s.click("Фото");
    await (await download).saveAs(out + "photo.png");
    await s.p.locator(".viewer .tabs").getByText("Прогулка").click();
    await s.shot("walk-inside");
    await s.click("На улицу");
    await s.shot("walk-street");
    await s.click("К макету");
    assert.equal(await s.value("Фасад"), list.at(-1));
    // Прежний вид возвращается вместе со своей крышей.
    await s.set({ "Фасад": "legacy" });
    assert.equal(await s.value("Тип крыши"), "");
    return s;
  },
  async "--mobile"() {
    const s = await outside("family", { width: 390, height: 844 });
    for (const style of list) {
      await s.variant(style, 0);
      await s.shot("mobile-" + style);
    }
    await s.click("Фасады");
    await s.shot("mobile-panel");
    const facade = s.files.filter(f => f.includes("/facade/"));
    assert.ok(facade.length > 0 && facade.every(f => f.includes("/lite/")), "телефон загрузил большие карты");
    const wide = await s.p.evaluate(() => document.documentElement.scrollWidth);
    assert.ok(wide <= 390, "страница шире экрана");
    return s;
  },
};
try {
  const s = await parts[mode]();
  assert.deepEqual(s.problems, []);
  console.log(mode, "готово, ошибок в консоли нет");
} finally {
  await browser.close();
}
