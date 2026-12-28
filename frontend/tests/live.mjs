import { chromium } from "playwright-core";
import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";
if (!process.argv.includes("--isolated"))
  throw Error("Run only against isolated local database");
const browser = await chromium.launch({
  channel: "chrome",
  args: [
    "--use-angle=d3d11",
    "--enable-gpu",
    "--ignore-gpu-blocklist",
    "--enable-unsafe-swiftshader",
  ],
});
const p = await browser.newPage({ viewport: { width: 1360, height: 820 } });
const errors = [];
p.setDefaultTimeout(16500);
p.on("pageerror", (e) => {
  errors.push(e.message);
  console.log(e.message);
});
p.on("response", (r) => {
  if (r.url().includes("/api/v1/"))
    console.log(
      r.request().method(),
      r.url().split("v1/")[1].split("?")[0],
      r.status(),
    );
});
const click = async (s) => p.getByText(s, { exact: true }).first().click();
const ready = async (s) => p.locator(s).first().waitFor();
const shot = async (s) =>
  p.screenshot({ path: "design/live-" + s + ".jpg", quality: 90 });
async function create(house) {
  await p.goto("http://localhost:5173/#create");
  await ready(".assistant");
  if (house) {
    await click("Дом");
  }
  await click("Продолжить");
  await click("Продолжить");
  if (house) {
    await click("Бассейн");
    await click("Гараж");
  }
  await click("Создать планировку");
  await ready(".preview");
  await shot(house ? "house" : "apartment");
}
try {
  await create(false);
  await click("Сохранить проект");
  await ready('aside details,aside a[href*="login/project"]');
  await p.locator('aside a[href*="login/project"]').click();
  await click("Регистрация");
  await p.fill("input[name=fullName]", "Тестовый архитектор");
  await p.fill("input[name=email]", "hv-" + randomUUID() + "@example.com");
  await p.fill("input[name=password]", randomUUID() + "Z4");
  await click("Создать аккаунт");
  await ready("aside details");
  await p.locator("aside summary").click();
  await click("Опубликовать бесплатно");
  await p.waitForURL("**/#listing/*");
  await ready(".preview");
  await click("Маркетплейс");
  await ready("main > .cards .listing .map");
  await shot("market");
  await p.locator("main > .cards .listing a").first().click();
  await click("Скопировать в проекты");
  await p.waitForURL("**/#project/*");
  await ready(".preview");
  await click("＋ Новая версия");
  await ready(".assistant");
  await click("Продолжить");
  await click("Продолжить");
  await click("Создать планировку");
  await click("Добавить версию");
  await p.getByText(/№ 2/).first().waitFor();
  await click("Мои проекты");
  await ready(".listing .map");
  await shot("projects");
  await create(true);
  await click("3D-макет");
  await ready("canvas");
  await p.locator(".renderLoading").waitFor({ state: "hidden" });
  await p.waitForTimeout(1700);
  await shot("model");
  await p.locator(".tools select").selectOption("1");
  await p.waitForTimeout(1500);
  await shot("upper");
  await click("Назад");
  await click("HomeVision AI");
  await p.locator(".spot").click();
  await ready(".roomname");
  await p.locator(".renderLoading").waitFor({ state: "hidden" });
  await p.waitForTimeout(1600);
  await shot("walk");
  await p.setViewportSize({ width: 390, height: 844 });
  await p.waitForTimeout(1300);
  await shot("mobile-walk");
  assert.deepEqual(errors, []);
  console.log("LIVE PASS");
} catch (e) {
  console.log((await p.locator("body").innerText()).slice(-420));
  throw e;
} finally {
  await browser.close();
}
