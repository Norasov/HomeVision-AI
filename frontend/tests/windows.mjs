// Вопрос о сторонах с окнами в анкете квартиры. API не нужен. Нужен npm run dev.
import { chromium } from "playwright-core";
import assert from "node:assert/strict";

const browser = await chromium.launch({ channel: "chrome" });
try {
  for (const [width, height, dark] of [
    [390, 844, false],
    [390, 844, true],
    [844, 390, false],
    [1366, 850, false],
    [1366, 850, true],
  ]) {
    const page = await browser.newPage({ viewport: { width, height }, reducedMotion: "reduce" });
    page.setDefaultTimeout(10000);
    let sent;
    await page.route("**/api/**", (r) => {
      if (r.request().url().endsWith("/runs")) sent = r.request().postDataJSON();
      return r.abort();
    });
    await page.goto("http://localhost:5173/#create");
    if (dark) await page.getByRole("button", { name: "Сменить тему" }).click();
    const group = page.getByRole("group", { name: "Где в квартире окна?" }),
      side = (name) => group.getByRole("button", { name }),
      chosen = async () => {
        const pressed = await group.locator('[aria-pressed="true"] strong').allInnerTexts();
        return pressed.join(" ");
      },
      shot = async (name) =>
        process.env.SHOTS && (await page.screenshot({ path: `${process.env.SHOTS}/w-${width}${dark ? "d" : ""}-${name}.png` }));

    // Вопрос виден на первом шаге без раскрытия.
    await group.scrollIntoViewIfNeeded();
    assert.equal(await chosen(), "Север Восток Запад");
    await side(/Север/).getByText("напротив входа").waitFor();
    for (const b of await group.getByRole("button").all()) {
      const box = await b.boundingBox();
      assert.ok(box.height >= 44 && box.x >= 0 && box.x + box.width <= width, "кнопка мала или не помещается");
      assert.ok(await b.evaluate((e) => e.scrollWidth <= e.clientWidth), "подпись не помещается в кнопку");
    }
    await shot("start");

    // Пока человек не выбирал, стороны следуют за входом.
    await page.locator("label", { hasText: /^\s*Вход/ }).locator("select").selectOption("north");
    assert.equal(await chosen(), "Восток Юг Запад");
    await page.locator("label", { hasText: /^\s*Вход/ }).locator("select").selectOption("south");

    // Без окон квартиру не отправить.
    for (const name of [/Север/, /Восток/, /Запад/]) await side(name).click();
    await group.getByText("Отметьте хотя бы одну сторону").waitFor();
    await shot("none");
    await page.getByRole("button", { name: "Пожелания", exact: true }).click();
    await page.getByRole("button", { name: "Создать планировку" }).click();
    await page.locator(".alert").getByText("Отметьте хотя бы одну сторону с окнами").waitFor();
    assert.equal(sent, undefined);

    // Выбор уходит на сервер.
    await side(/Восток/).click();
    await shot("one");
    await page.getByRole("button", { name: "Пожелания", exact: true }).click();
    await page.getByRole("button", { name: "Создать планировку" }).click();
    await page.waitForTimeout(300);
    assert.deepEqual(sent.apartment.windowSides, ["east"]);

    // У дома окна бывают на всех сторонах, поэтому вопроса нет.
    await page.getByRole("button", { name: "Пространство", exact: true }).click();
    await page.getByRole("button", { name: /^Дом/ }).click();
    assert.equal(await group.count(), 0);
    await page.close();
  }
  console.log("windows ok");
} finally {
  await browser.close();
}
