// Голосовой ввод с поддельным распознаванием: без микрофона, интернета и Gemini. Нужен npm run dev.
import { chromium } from "playwright-core";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
const { plan } = JSON.parse(
  readFileSync(new URL("../src/ready.json", import.meta.url), "utf8"),
)[0];
/** Анкета, которую помощник составил бы по словам о доме с гаражом и бассейном. */
const brief = {
  mode: "house",
  house: { totalAreaM2: 200, floors: 2 },
  site: { widthMm: 20000, lengthMm: 30000 },
  outdoor: {
    garageSpaces: { value: 1, required: true },
    pool: { required: true },
  },
  residents: 4,
  rooms: [
    { type: "living", count: 1, required: true, floor: 1 },
    { type: "bedroom", count: 2, required: true, floor: 2 },
  ],
};
const browser = await chromium.launch({ channel: "chrome" });
/** Подделка пишет вызовы в window.calls, а тест сам присылает слова и ошибки через window.speech. */
const fake = () => {
  window.calls = [];
  window.SpeechRecognition = window.webkitSpeechRecognition = class {
    constructor() {
      window.speech = this;
    }
    start() {
      window.calls.push("start " + this.lang);
    }
    stop() {
      window.calls.push("stop");
      this.onend();
    }
    abort() {
      window.calls.push("abort");
      this.fail("aborted");
    }
    say(...parts) {
      this.onresult({ results: parts.map((transcript) => [{ transcript }]) });
    }
    fail(error) {
      this.onerror({ error });
      this.onend();
    }
  };
};
const none = () => {
  delete window.SpeechRecognition;
  delete window.webkitSpeechRecognition;
};
async function open(script, viewport = { width: 1280, height: 900 }) {
  const context = await browser.newContext({ viewport });
  await context.addInitScript(script);
  const p = await context.newPage();
  p.setDefaultTimeout(15000);
  p.sent = [];
  p.runs = [];
  p.answers = { "assistant/messages": { question: "Ещё?" } };
  p.on("pageerror", (e) => {
    throw e;
  });
  await p.route("**/api/v1/**", async (r) => {
    const path = r.request().url().split("v1/")[1];
    if (path === "assistant/messages") p.sent.push(r.request().postDataJSON());
    if (path === "runs") p.runs.push(r.request().postDataJSON());
    await r.fulfill({
      json: {
        success: true,
        data: p.answers[path] || [],
      },
    });
  });
  await p.goto("http://localhost:5173/#create");
  await p.getByText("ИИ-помощник", { exact: true }).click();
  const panel = p.locator(".assistant");
  return {
    p,
    field: panel.locator("textarea"),
    mic: p.locator(".voice button"),
    status: p.locator(".voice [role=status]"),
    send: panel.getByText("Заполнить анкету", { exact: true }),
    build: panel.getByText("Построить план", { exact: true }),
    agree: panel.locator("input[type=checkbox]"),
    calls: () => p.evaluate(() => window.calls),
    say: (...parts) => p.evaluate((x) => window.speech.say(...x), parts),
    fail: (code) => p.evaluate((x) => window.speech.fail(x), code),
  };
}
const cases = {
  "ПТ-42: без распознавания остаётся клавиатура": async () => {
    const { p, field, mic, send, agree } = await open(none);
    assert.equal(await mic.count(), 0);
    await p.getByText("Голосовой ввод работает в Chrome").waitFor();
    await field.fill("Квартира 60 м²");
    await agree.check();
    await send.click();
    await p.getByText("Ещё?").waitFor();
    assert.equal(p.sent[0].message, "Квартира 60 м²");
  },
  "ПТ-40, 43, 46, 47: слова видны сразу, но сами не отправляются": async () => {
    const { p, field, mic, status, send, agree, calls, say } = await open(fake);
    assert.deepEqual(await calls(), []);
    await field.fill("Дом 200 м²");
    await mic.click();
    assert.deepEqual(await calls(), ["start ru-RU"]);
    assert.equal(await status.innerText(), "Слушаю…");
    await say("дом на");
    await say("дом на участке", "с садом");
    const text = "Дом 200 м² дом на участке с садом";
    assert.equal(await field.inputValue(), text);
    assert.equal(await field.getAttribute("readonly"), "");
    await agree.check();
    assert.ok(await send.isDisabled());
    await mic.click();
    assert.ok(await send.isEnabled());
    await agree.uncheck();
    assert.ok(await send.isDisabled());
    assert.equal(p.sent.length, 0);
    // Вторая запись продолжает текст, а черновик переживает обновление страницы.
    await mic.click();
    await say("и гаражом");
    await mic.click();
    await p.reload();
    await p.getByText("ИИ-помощник", { exact: true }).click();
    assert.equal(await field.inputValue(), text + " и гаражом");
  },
  "ПТ-53: сказал, нажал одну кнопку — план открыт": async () => {
    const { p, mic, agree, build, say } = await open(fake);
    p.answers = {
      "assistant/messages": { brief, question: "Нужна терраса?" },
      runs: { id: "r1", variants: [{ number: 1, plan }] },
    };
    await mic.click();
    await say("дом двести метров с гаражом и бассейном");
    await agree.check();
    assert.ok(await build.isDisabled());
    await mic.click();
    assert.equal(p.runs.length, 0);
    await build.click();
    await p.getByText("Ваша планировка").waitFor();
    // План строится по словам, а не по квартире, которая была в форме.
    assert.equal(p.runs.length, 1);
    assert.equal(p.runs[0].mode, "house");
    assert.equal(p.runs[0].house.totalAreaM2, 200);
    assert.deepEqual(p.runs[0].outdoor, brief.outdoor);
    assert.deepEqual(
      p.runs[0].rooms.map((r) => r.type),
      ["living", "bedroom"],
    );
  },
  "ПТ-54: плана нет — причина видна у помощника": async () => {
    const { p, field, agree, build } = await open(fake);
    p.answers = {
      "assistant/messages": { brief },
      runs: { variants: [], conflicts: [{ message: "Дом не помещается." }] },
    };
    await field.fill("Дом");
    await agree.check();
    await build.click();
    await p.locator(".assistant .alert").getByText("Дом не помещается.").waitFor();
    // Помощник не понял слова: старая анкета вместо ответа не годится.
    p.answers = { "assistant/messages": { question: "Дом или квартира?" } };
    await field.fill("Ну это");
    await build.click();
    await p.getByText("Дом или квартира?").waitFor();
    assert.equal(p.runs.filter((r) => r.outdoor?.pool?.required).length, 1);
  },
  "ПТ-41: на 2000 символах запись останавливается": async () => {
    const { field, mic, calls, say } = await open(fake);
    await field.fill("а".repeat(1990));
    await mic.click();
    await say("б".repeat(50));
    assert.equal((await field.inputValue()).length, 2000);
    assert.deepEqual(await calls(), ["start ru-RU", "stop"]);
  },
  "ПТ-44: ошибка объяснена, текст цел": async () => {
    const { field, mic, status, fail } = await open(fake);
    await field.fill("Дом");
    await mic.click();
    await fail("not-allowed");
    assert.match(await status.innerText(), /Нет доступа к микрофону/);
    assert.equal(await field.inputValue(), "Дом");
    assert.equal(await field.getAttribute("readonly"), null);
    await mic.click();
    assert.equal(await status.innerText(), "Слушаю…");
  },
  "ПТ-45: уход выключает микрофон": async () => {
    const { p, field, mic, calls } = await open(fake);
    await mic.click();
    await p.getByText("Вручную", { exact: true }).click();
    assert.deepEqual(await calls(), ["start ru-RU", "abort"]);
    await p.getByText("ИИ-помощник", { exact: true }).click();
    assert.equal(await field.getAttribute("readonly"), null);
    await mic.click();
    await p.evaluate(() => {
      Object.defineProperty(document, "hidden", { value: true });
      document.dispatchEvent(new Event("visibilitychange"));
    });
    assert.equal((await calls()).at(-1), "abort");
  },
  "ГВ-08: через минуту запись заканчивается": async () => {
    const { p, mic, calls } = await open(fake);
    await p.clock.install();
    await mic.click();
    await p.clock.fastForward(59_000);
    assert.equal((await calls()).length, 1);
    await p.clock.fastForward(2_000);
    assert.deepEqual(await calls(), ["start ru-RU", "stop"]);
  },
  "ПТ-48: хватает клавиатуры, на телефоне нет прокрутки вбок": async () => {
    const { p, field, mic, calls } = await open(fake, {
      width: 390,
      height: 844,
    });
    await field.focus();
    await p.keyboard.press("Tab");
    assert.ok(await mic.evaluate((e) => e === document.activeElement));
    await p.keyboard.press("Enter");
    await p.keyboard.press("Space");
    assert.deepEqual(await calls(), ["start ru-RU", "stop"]);
    assert.ok(await mic.evaluate((e) => e.matches(":focus-visible")));
    assert.ok((await mic.boundingBox()).height >= 44);
    assert.ok(
      await p.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    );
  },
};
let failed = 0;
await Promise.all(
  Object.entries(cases).map(async ([name, run]) => {
    try {
      await run();
      console.log("ok   " + name);
    } catch (e) {
      failed++;
      console.log("FAIL " + name + "\n" + e.message);
    }
  }),
);
await browser.close();
process.exitCode = failed ? 1 : 0;
