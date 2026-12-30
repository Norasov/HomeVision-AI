import { chromium } from "playwright-core";
import assert from "node:assert/strict";
const browser = await chromium.launch({
  channel: "chrome",
  args: [
    "--use-angle=d3d11",
    "--enable-gpu",
    "--ignore-gpu-blocklist",
    "--enable-unsafe-swiftshader",
  ],
});
const p = await browser.newPage({ viewport: { width: 1280, height: 800 } });
const base = process.env.HOMEVISION_URL || "http://localhost:5173/";
if (process.env.HOMEVISION_API) await p.route("**/api/v1/**", route => route.continue({
  url: route.request().url().replace(/^https?:\/\/[^/]+/, process.env.HOMEVISION_API)
}));
const errors = [];
p.on("pageerror", (e) => {
  errors.push(e.message);
  console.log(e.message);
});
p.on("console", (m) => {
  if (m.type() === "error") console.log(m.text().slice(-180));
});
p.setDefaultTimeout(20000);
const shot = async (name) => {
  await p.waitForTimeout(1450);
  await p.screenshot({ path: (process.env.SHOT_DIR || "design/") + "tour-" + name + ".jpg", quality: 91 });
  console.log(name);
};
const click = (s) => p.getByText(s, { exact: true }).first().click();
const ready = async () => {
  await p.locator("canvas").waitFor();
  await p.locator(".renderLoading").waitFor({ state: "hidden" });
};
try {
  await p.goto(base);
  await click("3D-макет");
  await ready();
  await shot("model");
  await p.locator(".roomTag").filter({ hasText: "Спальня" }).click();
  await p.locator(".roomname").waitFor();
  await shot("sleep");
  await p.keyboard.press("v");
  await p.keyboard.down("w");
  await p.waitForTimeout(1250);
  await p.keyboard.up("w");
  await shot("figure");
  await p.keyboard.press("v");
  await p.locator('.mini [aria-label="Кухня-гостиная"]').press("Enter");
  await shot("kitchen");
  await p.keyboard.press("e");
  await p.waitForTimeout(500);
  await p.keyboard.press("e");
  await p.keyboard.press("v");
  await p.keyboard.down("w");
  await p.waitForTimeout(1100);
  await p.keyboard.up("w");
  await shot("figure2");
  await click("Назад");
  await p.goto(base + "#create");
  await click("Дом");
  await click("Продолжить");
  await click("Продолжить");
  await click("Бассейн");
  await click("Гараж");
  await click("Создать планировку");
  await p.locator(".preview").waitFor();
  await click("3D-макет");
  await ready();
  await shot("ground");
  await click("Весь дом");
  await click("Фасады");
  await click("Крыша");
  await p.getByLabel("Тип крыши", { exact: true }).selectOption("hip");
  await click("Свернуть");
  await shot("complete");
  await click("В разрезе");
  await p.locator(".tools select").selectOption("1");
  await shot("upstairs");
  await p.setViewportSize({ width: 390, height: 844 });
  await shot("mobile");
  await p.locator(".tools select").selectOption("0");
  await click("Весь дом");
  await shot("mobile-home");
  assert.deepEqual(errors, []);
} finally {
  await browser.close();
}
