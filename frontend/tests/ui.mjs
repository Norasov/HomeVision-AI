import { chromium } from "playwright-core";
import { demo } from "../src/geometry.ts";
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
try {
  const p = await browser.newPage({ viewport: { width: 1440, height: 810 } });
  const errors = [];
  p.on("pageerror", (e) => {
    console.log(e.message);
    errors.push(e.message);
  });
  p.on("console", (m) => {
    if (m.type() === "error") console.log(m.text().slice(0, 150));
  });
  p.setDefaultTimeout(30000);
  const house = structuredClone(demo);
  house.mode = "house";
  house.site = {
    widthMm: 23000,
    lengthMm: 25000,
    houseOffset: { x: 5000, y: 5500 },
    objects: [
      { x: 16000, y: 2500, widthMm: 4000, lengthMm: 7000, type: "pool" },
      { x: 2200, y: 14500, widthMm: 5000, lengthMm: 5400, type: "garage" },
    ],
  };
  house.floors[0].stairs = [{ x: 300, y: 1500, widthMm: 900, lengthMm: 3600 }];
  house.floors.push({ ...house.floors[0], number: 2, elevationMm: 2800 });
  await p.route("**/api/v1/**", async (r) => {
    const path = r.request().url().split("v1/")[1].split("?")[0];
    const data = {
      "demo/apartment": demo,
      "assistant/messages": {
        brief: { mode: "apartment", apartment: { totalAreaM2: 82 } },
        question: "Сколько человек будет жить в квартире?",
      },
      runs: {
        id: "sample",
        variants: [
          { number: 1, plan: demo },
          { number: 2, plan: house },
        ],
      },
      "room-types": [],
      projects: { id: "one", draftKey: "sample-key" },
      "projects/one": {
        title: "Моя планировка",
        id: "one",
        currentVersionNumber: 1,
      },
      "projects/one/versions": [{ number: 1, createdAt: "2026-01-01" }],
      "projects/one/versions/1": { plan: demo },
      listings: [
        {
          title: "Пример",
          mode: "house",
          price: 0,
          id: "one",
          tags: [],
          totalAreaM2: 140,
          floors: 2,
          bedrooms: 3,
        },
      ],
      "listings/one": {
        title: "Пример",
        mode: "house",
        price: 0,
        id: "one",
        tags: [],
        plan: house,
      },
    }[path];
    if (path.startsWith("projects/"))
      assert.equal(r.request().headers()["x-draft-key"], "sample-key");
    await r.fulfill({ json: { success: true, data } });
  });
  const shot = async (name) => {
    await p.evaluate(() => document.fonts.ready);
    await p.screenshot({ path: "design/" + name + ".jpg", quality: 86 });
    console.log(name);
  };
  const click = async (name) =>
    p.getByText(name, { exact: true }).first().click();
  const ready = async () => {
    await p.locator("canvas").waitFor();
    await p.locator(".renderLoading").waitFor({ state: "hidden" });
  };
  await p.goto("http://localhost:5173/", { waitUntil: "networkidle" });
  await p.locator(".hero").waitFor();
  await shot("desktop");
  await p.setViewportSize({ width: 390, height: 844 });
  await shot("mobile");
  await click("Создать планировку");
  await click("ИИ-помощник");
  await p.locator(".assistant").waitFor();
  await p.locator(".assistant textarea").fill("Квартира 82 м²");
  assert.ok(await p.getByText("Заполнить анкету").isDisabled());
  await p.locator(".assistant input").check();
  await click("Заполнить анкету");
  await click("Проверить анкету");
  assert.equal(await p.locator(".sketchToggle b").innerText(), "82 м²");
  await p.locator(".sketchToggle").click();
  await p.locator(".zone").first().waitFor();
  assert.equal(await p.locator(".zone").count(), 6);
  await p.locator(".sketchToggle").click();
  await p.getByLabel("Общая площадь, м²").fill("65");
  assert.equal(await p.locator(".zone").count(), 5);
  await shot("brief");
  await click("Продолжить");
  await click("Продолжить");
  await click("Создать планировку");
  await p.locator(".preview").waitFor();
  await p.locator(".preview .north").waitFor();
  assert.match(await p.locator(".preview svg.map").innerHTML(), /\d × \d/);
  await p.setViewportSize({ width: 1280, height: 800 });
  await shot("result");
  await click("Вариант 2");
  await click("3D-макет");
  await p.locator("canvas").waitFor();
  await ready();
  await p.waitForTimeout(2300);
  await shot("model");
  await p.getByRole("button", { name: "Вернуть ракурс" }).click();
  await p.locator(".tools select").selectOption("1");
  await ready();
  await p.waitForTimeout(1500);
  await shot("upper");
  await p.locator(".tools select").selectOption("0");
  await p.locator(".viewer .tabs").getByText("Прогулка").click();
  await ready();
  await p.waitForTimeout(3000);
  await shot("walk");
  await p.keyboard.press("v");
  await click("Назад");
  await click("Сохранить проект");
  await p.getByText("Версии", { exact: true }).waitFor();
  await shot("project");
  await click("Маркетплейс");
  await p.locator("main > .cards .listing a").click();
  await p.locator(".preview").waitFor();
  await shot("listing");
  await click("HomeVision AI");
  await p.locator(".spot").click();
  await p.locator(".roomname").waitFor();
  await ready();
  await p.waitForTimeout(1300);
  await shot("living");
  await click("Назад");
  await click("Войти");
  await p.locator("input[name=email]").waitFor();
  await shot("login");
  await p.setViewportSize({ width: 375, height: 812 });
  for (const route of [
    "#home",
    "#create",
    "#projects",
    "#market",
    "#forgot",
    "#register",
    "#demo",
  ]) {
    await p.goto("http://localhost:5173/" + route);
    await p.waitForTimeout(300);
    assert.ok(
      await p.evaluate(
        () => document.documentElement.scrollWidth <= window.innerWidth + 1,
      ),
      route + " scroll",
    );
  }
  assert.deepEqual(errors, []);
} finally {
  await browser.close();
}
