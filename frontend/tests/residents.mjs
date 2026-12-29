// Совет о втором санузле для семьи от четырёх человек, туалет и котельная в анкете. API не нужен. Нужен npm run dev.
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
    await page.route("**/api/**", (r) => r.abort());
    await page.goto("http://localhost:5173/#create");
    if (dark) await page.getByRole("button", { name: "Сменить тему" }).click();
    const shot = async (name) =>
      process.env.SHOTS &&
      (await page.screenshot({ path: `${process.env.SHOTS}/${width}${dark ? "d" : ""}-${name}.png` }));
    const step = (name) => page.getByRole("button", { name, exact: true }).click();
    const add = (name) => page.getByRole("button", { name: "Добавить: " + name, exact: true }).click();
    const count = (name) =>
      page.locator(".stepper", { has: page.getByRole("button", { name: "Добавить: " + name, exact: true }) }).locator("output").innerText();
    const advice = page.locator(".advice"),
      residents = (n) => page.getByLabel("Жильцы").fill(String(n));

    // Квартира: пустой список сервер заполнит сам, дальше совет ждёт второго санузла.
    await residents(4);
    await step("Комнаты");
    await page.getByText("Для 4 жильцов добавим и второй санузел").waitFor();
    assert.equal(await advice.count(), 0);
    await shot("empty");
    await add("Санузел");
    await advice.waitFor();
    // Совет стоит под списком, иначе кнопки «+» сдвигались бы под пальцем.
    const list = await page.locator(".picker").boundingBox();
    assert.ok((await advice.boundingBox()).y >= list.y + list.height, "совет сдвигает список");
    await advice.scrollIntoViewIfNeeded();
    await shot("advice");
    const box = await advice.boundingBox(),
      button = await advice.getByRole("button").boundingBox();
    assert.ok(box.x >= 0 && box.x + box.width <= width, "совет шире экрана");
    assert.ok(button.height >= 40, "кнопка мала для пальца");
    await advice.getByRole("button").click();
    assert.equal(await count("Санузел"), "2");
    assert.equal(await advice.count(), 0);

    // Троим совет не нужен.
    await step("Пространство");
    await residents(3);
    await step("Комнаты");
    await page.getByRole("button", { name: "Убрать: Санузел", exact: true }).click();
    assert.equal(await advice.count(), 0);

    // Двухэтажный дом: санузел добавляется на тот этаж, где его нет.
    await page.getByRole("button", { name: "Очистить и подобрать автоматически" }).click();
    await step("Пространство");
    await page.getByRole("button", { name: /^Дом/ }).click();
    await residents(5);
    await step("Комнаты");
    await add("Санузел, 1 этаж");
    await advice.waitFor();
    await advice.scrollIntoViewIfNeeded();
    await shot("house");
    await advice.getByRole("button").click();
    assert.deepEqual([await count("Санузел, 1 этаж"), await count("Санузел, 2 этаж")], ["1", "1"]);
    assert.equal(await advice.count(), 0);

    // Туалет заменяет второй санузел. Котельная — одна, на первом этаже и только в доме.
    const plus = (name) => page.getByRole("button", { name: "Добавить: " + name, exact: true });
    await page.getByRole("button", { name: "Убрать: Санузел, 2 этаж", exact: true }).click();
    await advice.waitFor();
    await add("Туалет, 1 этаж");
    assert.equal(await advice.count(), 0);
    assert.equal(await plus("Котельная, 2 этаж").count(), 0);
    await add("Котельная, 1 этаж");
    assert.ok(await plus("Котельная, 1 этаж").isDisabled(), "вторую котельную добавить можно");
    await plus("Котельная, 1 этаж").scrollIntoViewIfNeeded();
    await shot("boiler");
    const wide = await page.evaluate(() => document.documentElement.scrollWidth - innerWidth);
    assert.ok(wide <= 0, "анкета шире экрана");
    await step("Пространство");
    await page.getByRole("button", { name: /^Квартира/ }).click();
    await step("Комнаты");
    assert.equal(await plus("Туалет").count(), 1);
    // Выбранная котельная остаётся в списке, пока её не уберут, потом её в квартире нет.
    await page.getByRole("button", { name: "Убрать: Котельная", exact: true }).click();
    assert.equal(await page.locator(".picker").getByText("Котельная").count(), 0);
    await page.close();
  }
} finally {
  await browser.close();
}
console.log("residents ok");
