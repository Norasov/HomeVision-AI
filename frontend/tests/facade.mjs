import assert from "node:assert/strict";
import { chromium } from "playwright-core";
import { demo } from "../src/geometry.ts";
import family from "./family.json" with { type: "json" };

// Локальный редактор и сравнение. Для архивных кадров остаются прежние флаги.
if (process.argv.includes("--editor")) {
  await import("./editor.mjs");
  process.exit(0);
}
const baseline = process.argv.includes("--baseline");
const browser = await chromium.launch({
  channel: "chrome",
  args: ["--use-angle=d3d11", "--enable-gpu", "--ignore-gpu-blocklist", "--enable-unsafe-swiftshader"],
});
try {
  for (const [name, plan] of [["apartment", demo], ["family", family]]) {
    const check = process.argv.includes("--legacy");
    if (check && !plan.site) continue;
    const p = await browser.newPage({ viewport: { width: 1050, height: 700 } });
    const errors = [], requests = [];
    p.on("pageerror", e => errors.push(e.message));
    await p.route("**/api/v1/**", async r => {
      const url = r.request().url();
      if (!url.includes("/demo/apartment")) requests.push(url);
      await r.fulfill({ json: { success: true, data: plan } });
    });
    const click = text => p.getByRole("button", { name: text, exact: true }).first().click();
    const ready = async () => {
      await p.locator("canvas").first().waitFor();
      await p.locator(".renderLoading").waitFor({ state: "hidden", timeout: 90000 });
    };
    const shot = async id => {
      await ready();
      await p.waitForTimeout(id.endsWith("-walk") ? 4800 : 1800);
      await p.screenshot({ path: "design/stage10/" + name + "-" + id + ".jpg", quality: 91 });
      console.log(name, id);
    };
    await p.goto(process.env.HOMEVISION_URL || "http://localhost:5173/", { waitUntil: "networkidle" });
    await click("3D-макет");
    await ready();
    await click("Параметры");
    await p.getByLabel("Свет").selectOption("1");
    const style = p.getByLabel("Фасад", { exact: true });
    if (!plan.site) assert.equal(await style.count(), 0);
    await click("Параметры");
    const prefix = baseline ? "before" : "legacy";
    if (!check) await shot(prefix + "-cut");
    await click(plan.site ? "Весь дом" : "Крыша");
    await shot(prefix);
    if (check) {
      assert.deepEqual(errors, []);
      break;
    }
    if (!baseline && plan.site) {
      assert.equal(await p.getByLabel("Этаж", { exact: true }).inputValue(), "0");
      for (const id of ["modern", "brick", "modern", "legacy"]) {
        await click("Фасады");
        await style.selectOption(id, { timeout: 4000 });
        assert.equal(await style.inputValue(), id);
        await click("Свет");
        assert.equal(await p.getByLabel("Свет").inputValue(), "1");
        await click("Стиль");
        if (id === "modern") {
          await click("Другой вариант");
          await click("Другой вариант");
        }
        await click("Свернуть панель");
        await shot(id);
      }
    }
    await click("Прогулка");
    await shot(prefix + "-walk");
    if (!baseline) {
      await click("Параметры");
      if (plan.site) {
        await click("Параметры");
        await click("К макету");
        await click("Фасады");
        await style.selectOption("brick");
        await click("Прогуляться");
        await click("К макету");
        await click("Фасады");
        assert.equal(await style.inputValue(), "brick");
        await click("Свернуть панель");
        await click("В разрезе");
        await shot("brick-cut");
      } else {
        assert.equal(await style.count(), 0);
        await click("Параметры");
        await click("На улицу");
        await click("Параметры");
        assert.equal(await style.count(), 0);
      }
    }
    assert.deepEqual(errors, []);
    assert.deepEqual(requests, []);
    await p.close();
  }
} finally {
  await browser.close();
}
