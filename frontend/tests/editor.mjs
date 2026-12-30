import catalog from "../src/catalog.v1.json" with { type: "json" };
import family from "./family.json" with { type: "json" };
import assert from "node:assert/strict";
import { mkdirSync } from "node:fs";
import { chromium } from "playwright-core";

const url = process.env.HOMEVISION_URL || "http://127.0.0.1:5196/";
const out = "test-results/stage13/";
mkdirSync(out, { recursive: true });
const browser = await chromium.launch({
  channel: "chrome",
  args: ["--use-angle=d3d11", "--enable-gpu", "--ignore-gpu-blocklist", "--enable-unsafe-swiftshader"],
});
const errors = [],
  writes = [];
async function open(width, fallback = false) {
  const p = await browser.newPage({
    viewport: { width, height: width < 600 ? 800 : 850 },
    hasTouch: width < 600,
    reducedMotion: "reduce",
  });
  p.setDefaultTimeout(15000);
  p.on("pageerror", (e) => errors.push(e.message));
  p.on("request", (r) => {
    if (!["GET", "OPTIONS", "HEAD"].includes(r.method())) writes.push(r.url());
  });
  if (fallback)
    await p.addInitScript(() => {
      const get = HTMLCanvasElement.prototype.getContext;
      HTMLCanvasElement.prototype.getContext = function (kind, ...args) {
        return kind === "webgl2" ? null : get.call(this, kind, ...args);
      };
    });
  await p.goto(url + "#ready/family");
  const btn = (name) => p.getByRole("button", { name, exact: true }).first();
  const click = (name) => btn(name).click();
  const field = (name) => p.getByLabel(name, { exact: true }).and(p.locator("select")).first();
  await click("3D-макет");
  if (!fallback) {
    await p.locator("canvas").first().waitFor({ timeout: 90000 });
    await p.locator(".renderLoading").waitFor({ state: "hidden", timeout: 90000 });
    await click("Весь дом");
  }
  return { p, btn, click, field };
}
try {
  const { p, btn, click, field } = await open(1366);
  await btn("Фасады").press("Enter");
  await p.getByText("Выбор сохранится вместе с проектом.").waitFor({ timeout: 4000 });
  const style = field("Фасад");
  await p.screenshot({ path: out + "before.png" });
  await style.selectOption("modern");
  await click("Другой вариант");
  await click("Крыша");
  await field("Тип крыши").selectOption("hip");
  await click("Отменить");
  assert.equal(await field("Тип крыши").inputValue(), "flat");
  await click("Вернуть");
  assert.equal(await field("Тип крыши").inputValue(), "hip");
  await click("Сбросить");
  await click("Стиль");
  assert.equal(await style.inputValue(), "legacy");
  await style.selectOption("modern");
  await click("В сравнение");
  await style.selectOption("brick");
  await click("В сравнение");
  await style.selectOption("american");
  await click("В сравнение");
  await p.screenshot({ path: out + "panel.png" });
  // Карта ещё в пути, а пользователь уже трижды изменил выбор.
  let release;
  const delayed = new Promise((resolve) => {
    release = resolve;
  });
  let intercepted = 0;
  await p.route("**/textures/facade/**", async (r) => {
    intercepted++;
    await delayed;
    await r.continue();
  });
  await style.selectOption("scandinavian");
  await p.waitForTimeout(300);
  await click("Сравнить");
  for (const id of ["classic", "brick", "american"]) await style.selectOption(id);
  release();
  assert.ok(intercepted > 0);
  await p.waitForTimeout(500);
  assert.equal(await p.locator(".comparisons").count(), 0);
  assert.equal(await style.inputValue(), "american");
  await p.evaluate(() => {
    const proto = HTMLCanvasElement.prototype,
      save = proto.toBlob;
    proto.toBlob = function (callback) {
      proto.toBlob = save;
      callback(null);
    };
  });
  await click("Сравнить");
  await p.getByText(/Не удалось получить снимок/).waitFor();
  assert.equal(await style.inputValue(), "american");
  await click("Сравнить");
  await p.locator(".comparisons img").nth(2).waitFor({ timeout: 60000 });
  assert.equal(await p.locator(".viewer canvas").count(), 1);
  await p.screenshot({ path: out + "compare.png" });
  const first = await p.locator(".comparisons img").first().getAttribute("src");
  await click("Сменить ракурс");
  await p.locator(".comparisons img").nth(2).waitFor({ timeout: 60000 });
  assert.notEqual(await p.locator(".comparisons img").first().getAttribute("src"), first);
  await p.locator(".comparisons button").filter({ hasText: "Выбрать" }).nth(1).click();
  assert.equal(await style.inputValue(), "brick");
  await click("Прогуляться");
  await click("К макету");
  await click("Весь дом");
  if (!(await style.isVisible())) await click("Фасады");
  assert.equal(await style.inputValue(), "brick");
  assert.equal(await p.locator(".pinned li").count(), 3);
  await click("В разрезе");
  const download = p.waitForEvent("download", { timeout: 60000 });
  await click("Фото");
  await (await download).saveAs(out + "photo.png");
  await click("Назад");
  await click("Продолжить редактирование");
  await click("Назад");
  await click("Выйти без записи");
  await p.close();
  const mobile = await open(360);
  await mobile.btn("Фасады").tap();
  await mobile.field("Фасад").selectOption("classic");
  for (const width of [360, 390, 768, 1366, 1920]) {
    await mobile.p.setViewportSize({ width, height: 800 });
    assert.ok(await mobile.p.locator(".appearance").evaluate((e) => e.scrollWidth <= e.clientWidth + 1));
    await mobile.p.screenshot({ path: out + width + ".png" });
  }
  await mobile.p.setViewportSize({ width: 360, height: 800 });
  await mobile.btn("В сравнение").tap();
  await mobile.btn("Другой вариант").tap();
  await mobile.btn("В сравнение").tap();
  await mobile.btn("Сравнить").tap();
  await mobile.p.locator(".comparisons").waitFor({ timeout: 60000 });
  await mobile.btn("Следующий").tap();
  await mobile.p.screenshot({ path: out + "mobile-compare.png" });
  await mobile.btn("Выбрать").tap();
  await mobile.p.close();
  const fallback = await open(390, true);
  await fallback.p
    .getByText(/Прежний вид/)
    .first()
    .waitFor();
  assert.equal(await fallback.p.locator(".viewer canvas").count(), 0);
  await fallback.click("Назад");
  // Авторский вариант приходит вместе с версией. Сценарий выполняется клавиатурой.
  for (const page of ["project", "listing"]) {
    const tab = await browser.newPage({ viewport: { width: 1366, height: 850 }, reducedMotion: "reduce" });
    tab.on("pageerror", (e) => errors.push(e.message));
    // Запись версии: как её отдаёт сервер
    const { id: variantId, name, ...codes } = catalog.styles
      .find((s) => s.id === "brick")
      .variants.find((v) => v.id === "gold");
    const saved = { schemaVersion: 1, catalogVersion: 1, styleId: "brick", variantId, appearanceSeed: 0, ...codes };
    await tab.route("**/api/v1/**", async (route) => {
      if (route.request().method() !== "GET") writes.push(route.request().method());
      const path = route.request().url().split("/api/v1/")[1].split("?")[0];
      const item = {
        id: "stage13",
        title: "Версия",
        plan: family,
        tags: [],
        mode: "house",
        price: 0,
        appearance: saved,
        currentVersionNumber: 1,
      };
      const data = path.endsWith("/versions") ? [{ number: 1, createdAt: "2026-01-01" }] : item;
      await route.fulfill({ json: { success: true, data } });
    });
    await tab.goto(url + "#" + page + "/stage13");
    const press = (name) => tab.getByRole("button", { name, exact: true }).first().press("Enter");
    await press("3D-макет");
    await tab.locator(".viewer canvas").first().waitFor();
    await tab.locator(".renderLoading").waitFor({ state: "hidden", timeout: 90000 });
    await press("Фасады");
    const select = tab.getByLabel("Фасад", { exact: true });
    assert.equal(await select.inputValue(), "brick");
    assert.equal(await select.isDisabled(), page === "listing");
    if (page === "project") {
      await press("В сравнение");
      await press("Другой вариант");
      await press("В сравнение");
      await press("Сравнить");
      await tab.locator(".comparisons button").filter({ hasText: "Выбрать" }).first().press("Enter");
      assert.ok(await tab.getByRole("button", { name: "Сбросить" }).isDisabled());
      assert.equal(await select.inputValue(), "brick");
    }
    await tab.close();
  }
  assert.deepEqual(errors, []);
  assert.deepEqual(writes, []);
  console.log("ПТ-67–71, ошибок и записей нет");
} finally {
  await browser.close();
}
