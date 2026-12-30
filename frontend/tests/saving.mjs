// Сохранение оформления через настоящий API. Создаёт пользователей и проекты, поэтому только для отдельной базы:
// HOMEVISION_URL=http://localhost:5211/ HOMEVISION_API=http://localhost:5210/api/v1/ node tests/saving.mjs --isolated
import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";
import { mkdirSync } from "node:fs";
import { chromium } from "playwright-core";
import catalog from "../src/catalog.v1.json" with { type: "json" };

if (!process.argv.includes("--isolated") || !process.env.HOMEVISION_API)
  throw Error("Только для отдельной базы: нужны --isolated и HOMEVISION_API");
const url = process.env.HOMEVISION_URL,
  base = process.env.HOMEVISION_API,
  out = "test-results/stage14/";
mkdirSync(out, { recursive: true });
const errors = [],
  addresses = [];

async function api(method, path, body, token) {
  const r = await fetch(base + path, {
    method,
    headers: { "Content-Type": "application/json", ...(token && { Authorization: "Bearer " + token }) },
    body: body && JSON.stringify(body),
  });
  const json = await r.json();
  assert.ok(r.ok, `${method} ${path}: ${r.status} ${JSON.stringify(json)}`);
  return json.data;
}
function look(styleId, index = 0) {
  const style = catalog.styles.find((s) => s.id === styleId);
  const { id, name, ...codes } = style.variants[index];
  return { schemaVersion: 1, catalogVersion: 1, styleId, variantId: id, appearanceSeed: 0, ...codes };
}
const brief = { mode: "house", site: { widthMm: 20000, lengthMm: 30000 }, house: { floors: 1, totalAreaM2: 100 }, seed: "1" };
const account = async () => {
  const user = { email: `hv-${randomUUID()}@example.test`, password: randomUUID() + "Z4", fullName: "Автор" };
  await api("POST", "auth/register", user);
  return { ...user, login: await api("POST", "auth/login", user) };
};
const browser = await chromium.launch({
  channel: "chrome",
  args: ["--use-angle=d3d11", "--enable-gpu", "--ignore-gpu-blocklist", "--enable-unsafe-swiftshader"],
});
/** Отдельный браузер: своё хранилище и свой вход. */
async function open(path, { login, dark, width = 1366, height = 850 } = {}) {
  const context = await browser.newContext({ viewport: { width, height }, hasTouch: width < 600, reducedMotion: "reduce" });
  await context.addInitScript(
    ([login, dark]) => {
      if (login && !sessionStorage.getItem("hv.login")) sessionStorage.setItem("hv.login", JSON.stringify(login));
      if (dark) localStorage.setItem("hv.dark", "true");
    },
    [login, dark],
  );
  const p = await context.newPage();
  p.setDefaultTimeout(20000);
  p.on("pageerror", (e) => errors.push(e.message));
  p.on("request", (r) => addresses.push(r.url()));
  p.on("framenavigated", (f) => addresses.push(f.url()));
  await p.goto(url + "#" + path);
  const btn = (name) => p.getByRole("button", { name, exact: true }).first();
  const click = (name) => btn(name).click();
  const field = (name) => p.getByLabel(name, { exact: true }).and(p.locator("select")).first();
  const text = (t) => p.getByText(t).first().waitFor();
  const edit = async () => {
    await click("3D-макет");
    await p.locator(".viewer canvas").first().waitFor({ timeout: 60000 });
    await p.locator(".renderLoading").waitFor({ state: "hidden", timeout: 60000 });
    await click("Фасады");
  };
  const fits = () => p.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1);
  return { p, btn, click, field, text, edit, fits, close: () => context.close() };
}
const project = (user, appearance = null) =>
  api("POST", "runs", brief).then((run) =>
    api("POST", "projects", { title: "Дом", runId: run.id, variantNumber: 1, appearance }, user.login.token));
const version = (user, id, number) => api("GET", `projects/${id}/versions/${number}`, null, user.login.token);
const step = (s) => console.log("✔ " + s);

/** Сохранение, другой браузер, старая версия, 409, обрыв сети. */
async function saving() {
  const user = await account(), { id } = await project(user);
  const a = await open("project/" + id, user);
  await a.edit();
  assert.equal(await a.btn("Сохранить оформление").isDisabled(), true);
  await a.field("Фасад").selectOption("modern");
  await a.text("Есть несохранённые изменения. Сохранение создаст новую версию, версия № 1 останется.");
  await a.p.screenshot({ path: out + "save.png" });
  await a.click("Сохранить оформление");
  await a.text("Оформление сохранено: версия № 2");
  await a.p.getByRole("button", { name: /^№ 2 .*Минимализм/ }).waitFor();
  await a.p.screenshot({ path: out + "versions.png" });
  step("сохранение создало версию № 2, название вида есть в списке");

  const b = await open("project/" + id, { ...user, dark: true });
  await b.edit();
  assert.equal(await b.field("Фасад").inputValue(), "modern");
  await b.click("Назад");
  await b.p.getByRole("button", { name: /^№ 1 / }).click();
  await b.edit();
  assert.equal(await b.field("Фасад").inputValue(), "legacy");
  await b.field("Фасад").selectOption("brick");
  await b.click("Сохранить оформление");
  await b.text("Оформление сохранено: версия № 3");
  assert.equal((await version(user, id, 1)).appearance, null);
  assert.equal((await version(user, id, 2)).appearance.styleId, "modern");
  assert.equal((await version(user, id, 3)).appearance.styleId, "brick");
  await b.close();
  step("другой браузер открыл версии 1 и 2, из первой получена № 3, прежние не изменились");

  // Страница первого браузера не знает о версии № 3
  await a.edit();
  await a.field("Фасад").selectOption("american");
  await a.click("Сохранить оформление");
  await a.text("Проект изменили в другой вкладке или на другом устройстве.");
  assert.equal(await a.field("Фасад").inputValue(), "american");
  await a.p.screenshot({ path: out + "conflict.png" });
  await a.click("Загрузить свежую версию");
  await a.text(/Свежая версия — № 3: Кирпичный.* ваш выбор сохранится как № 4/);
  assert.equal(await a.p.locator(".pinned li").count(), 2);
  assert.equal(await a.field("Фасад").inputValue(), "american");
  await a.click("Сравнить");
  await a.p.locator(".comparisons img").nth(1).waitFor({ timeout: 60000 });
  await a.p.screenshot({ path: out + "conflict-compare.png" });
  await a.p.locator(".comparisons button").filter({ hasText: "Выбрать" }).first().click();
  assert.equal(await a.field("Фасад").inputValue(), "american");
  await a.click("Сохранить оформление");
  await a.text("Оформление сохранено: версия № 4");
  assert.equal((await version(user, id, 3)).appearance.styleId, "brick");
  assert.equal((await version(user, id, 4)).appearance.styleId, "american");
  step("409: выбор остался, свежая версия в сравнении, повторное сохранение создало № 4");

  await a.edit();
  await a.field("Фасад").selectOption("barnhouse");
  await a.p.route("**/appearance-versions", (r) => r.abort());
  await a.click("Сохранить оформление");
  await a.text(/Нет связи с сервером/);
  assert.equal(await a.field("Фасад").inputValue(), "barnhouse");
  await a.p.screenshot({ path: out + "offline.png" });
  a.p.once("dialog", (d) => d.accept());
  await a.p.reload();
  await a.p.unroute("**/appearance-versions");
  await a.edit();
  assert.equal(await a.field("Фасад").inputValue(), "barnhouse");
  await a.click("Сохранить оформление");
  await a.text("Оформление сохранено: версия № 5");
  await a.close();
  step("обрыв сети и перезагрузка вкладки не сбросили выбор");
}

/** Версия каталога из будущего: план доступен, записать поверх нельзя. */
async function unknown() {
  const user = await account(), { id } = await project(user, look("modern"));
  const a = await open("projects", user);
  await a.p.route("**/api/v1/projects/**", async (route) => {
    const r = await route.fetch(), body = await r.json();
    if (body.data?.appearance) body.data.appearance.catalogVersion = 2;
    await route.fulfill({ response: r, json: body });
  });
  const writes = [];
  a.p.on("request", (r) => r.method() === "POST" && writes.push(r.url()));
  await a.p.goto(url + "#project/" + id);
  await a.text(/Оформление этого дома сделано в новой версии сайта/);
  await a.p.locator(".preview").waitFor();
  await a.p.screenshot({ path: out + "unknown.png" });
  await a.edit();
  assert.equal(await a.field("Фасад").isDisabled(), true);
  assert.equal(await a.btn("Сохранить оформление").count(), 0);
  assert.deepEqual(writes, []);
  await a.close();
  step("неизвестный каталог: предупреждение, план доступен, записи нет");
}

/** Гость: готовый пример → проект → аккаунт. Затем то же, но сервер построил другой план. */
async function guest() {
  const user = await account();
  const a = await open("ready/family", { width: 390, height: 844 });
  await a.edit();
  await a.field("Фасад").selectOption("classic");
  await a.click("Применить");
  await a.text("Оформление выбрано. Сохраните проект, чтобы его не потерять.");
  await a.click("Назад");
  await a.text(/^Оформление: Современная классика|^Оформление: /);
  assert.ok(await a.fits());
  await a.click("Сохранить в мои проекты");
  await a.p.waitForURL("**/#project/*");
  await a.text(/^№ 1 · /);
  const id = a.p.url().split("/").pop();
  const key = await a.p.evaluate((id) => JSON.parse(localStorage.getItem("hv.drafts"))[id].key, id);
  await a.p.evaluate((l) => {
    sessionStorage.setItem("hv.login", JSON.stringify(l));
    window.dispatchEvent(new Event("account"));
  }, user.login);
  await a.p.goto(url + "#projects");
  await a.click("Перенести в аккаунт");
  await a.text("Проект перенесён");
  assert.equal((await version(user, id, 1)).appearance.styleId, "classic");
  assert.equal(addresses.some((x) => x.includes(key)), false);
  await a.close();
  step("готовый пример с видом сохранён гостем и перенесён, ключа в адресах нет");

  const c = await open("ready/family");
  await c.p.route("**/api/v1/runs", async (route) => {
    if (route.request().method() !== "POST") return route.continue();
    const r = await route.fetch(), body = await r.json();
    for (const v of body.data.variants) v.plan.floors[0].rooms[0].name = "Другая комната";
    await route.fulfill({ response: r, json: body });
  });
  await c.edit();
  await c.field("Фасад").selectOption("classic");
  await c.click("Применить");
  await c.click("Назад");
  await c.click("Сохранить в мои проекты");
  await c.p.waitForURL("**/#result/*");
  await c.text("Сервер построил новые варианты. Выберите подходящий и оформите его заново.");
  assert.equal(await c.p.getByText("Сохранится вместе с проектом").count(), 0);
  // Срок запуска истёк, пока человек выбирал: выбор остаётся на странице
  await c.edit();
  await c.field("Фасад").selectOption("brick");
  await c.click("Применить");
  await c.click("Назад");
  await c.p.route("**/api/v1/projects", (r) =>
    r.fulfill({ status: 404, json: { success: false, message: "Запуск не найден", code: 404 } }));
  await c.click("Сохранить проект");
  await c.text("Запуск не найден");
  await c.text(/^Оформление: Кирпичный/);
  await c.close();
  step("другой план сервера не получил чужой вид, истёкший запуск не сбросил выбор");
}

/** Телефон, тёмная тема и широкий экран: кнопка и сообщение видны, ничего не шире экрана. */
async function screens() {
  const user = await account(), { id } = await project(user, look("brick"));
  for (const [width, height, dark] of [[360, 740, false], [390, 844, true], [1920, 1080, true]]) {
    const a = await open("project/" + id, { ...user, width, height, dark });
    await a.p.getByRole("button", { name: /^№ 1 .*Кирпичный/ }).waitFor();
    assert.ok(await a.fits(), "страница проекта " + width);
    await a.edit();
    await a.field("Фасад").selectOption("modern");
    await a.p.route("**/appearance-versions", (r) => r.abort());
    await a.click("Сохранить оформление");
    await a.text(/Нет связи с сервером/);
    const panel = a.p.locator(".appearance");
    assert.ok(await panel.evaluate((e) => e.scrollWidth <= e.clientWidth + 1), "панель " + width);
    await a.btn("Сохранить оформление").scrollIntoViewIfNeeded();
    const box = await a.btn("Сохранить оформление").boundingBox();
    assert.ok(box.height >= 40 && box.x >= 0 && box.x + box.width <= width && box.y + box.height <= height, JSON.stringify(box));
    await a.p.screenshot({ path: `${out}screen-${width}.png` });
    await a.close();
  }
  step("360, 390 и 1920 пикселей, тёмная тема");
}
const parts = { saving, unknown, guest, screens };
try {
  const only = process.argv.find((a) => parts[a]);
  for (const part of only ? [parts[only]] : Object.values(parts)) await part();
  assert.deepEqual(errors, []);
  console.log("Сохранение оформления: ошибок страницы нет");
} catch (e) {
  for (const c of browser.contexts())
    for (const p of c.pages()) {
      await p.screenshot({ path: out + "failed.png" });
      console.log((await p.locator("body").innerText()).slice(-900));
    }
  throw e;
} finally {
  await browser.close();
}
