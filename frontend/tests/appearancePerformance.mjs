import { chromium } from "playwright-core";
import { writeFileSync, mkdirSync } from "node:fs";
import assert from "node:assert/strict";

const browser = await chromium.launch({
  channel: "chrome",
  args: ["--use-angle=d3d11", "--enable-gpu", "--ignore-gpu-blocklist", "--enable-unsafe-swiftshader"],
});
const mobile = process.argv.includes("--mobile");
const size = mobile ? { width: 390, height: 844 } : { width: 1366, height: 850 };
const root = "test-results/stage13/";
mkdirSync(root, { recursive: true });
try {
  const p = await browser.newPage({ viewport: size, hasTouch: mobile, reducedMotion: "reduce" });
  const errors = [],
    writes = [];
  p.on("pageerror", (e) => errors.push(e.message));
  p.on("request", (r) => {
    if (!["GET", "OPTIONS", "HEAD"].includes(r.method())) writes.push(r.url());
  });
  const cdp = await p.context().newCDPSession(p);
  await cdp.send("Performance.enable");
  await p.goto((process.env.HOMEVISION_URL || "http://127.0.0.1:5196/") + "#ready/family");
  const click = (name) => p.getByRole("button", { name, exact: true }).first().click();
  await click("3D-макет");
  await p.locator("canvas").first().waitFor();
  await p.locator(".renderLoading").waitFor({ state: "hidden", timeout: 90000 });
  await click("Весь дом");
  await click("Фасады");
  const meta = await p.evaluate(() => {
    const gl = document.querySelector(".viewer canvas").getContext("webgl2");
    const ext = gl.getExtension("WEBGL_debug_renderer_info");
    return {
      gpu: ext ? gl.getParameter(ext.UNMASKED_RENDERER_WEBGL) : "unknown",
      cpu: navigator.hardwareConcurrency,
    };
  });
  const report = { size, chrome: browser.version(), ...meta };
  const orbit = async () => {
    const r = await p.locator(".viewer canvas").boundingBox();
    const x = r.x + r.width * 0.18,
      y = r.y + r.height * 0.5;
    await p.mouse.move(x, y);
    await p.mouse.down();
    await p.evaluate(() => {
      window.ticks = [];
      function tick(t) {
        window.ticks.push(t);
        if (t - window.ticks[0] < 30000) requestAnimationFrame(tick);
      }
      requestAnimationFrame(tick);
    });
    const start = Date.now();
    while (Date.now() - start < 30000) {
      const t = (Date.now() - start) / 30000;
      await p.mouse.move(x + (r.width * 0.62 * (1 - Math.cos(4 * Math.PI * t))) / 2, y);
      await p.waitForTimeout(22);
    }
    await p.mouse.up();
    return p.evaluate(() => {
      const deltas = window.ticks
        .slice(1)
        .map((v, i) => v - window.ticks[i])
        .sort((a, b) => a - b);
      return {
        medianFPS: +(1000 / deltas[Math.floor(deltas.length / 2)]).toFixed(1),
        frames: deltas.length,
        quality: document.querySelector(".viewer canvas").dataset.quality,
      };
    });
  };
  const change = async (n) =>
    p.evaluate(async (n) => {
      const canvas = document.querySelector(".viewer canvas"),
        sel = document.querySelector('select[aria-label="Фасад"]');
      const frame = () => new Promise(requestAnimationFrame);
      const times = [];
      for (let i = 0; i < n; i++) {
        const before = canvas.dataset.variant,
          t = performance.now();
        sel.value = ["modern", "brick", "classic", "scandinavian", "american", "barnhouse"][i % 6];
        sel.dispatchEvent(new Event("change", { bubbles: true }));
        await frame();
        const response = performance.now() - t;
        while (canvas.dataset.variant === before || canvas.dataset.loaded !== "true") {
          if (performance.now() - t > 20000) throw Error("Нет нового кадра " + before);
          await frame();
        }
        await frame();
        times.push([Math.round(response), Math.round(performance.now() - t)]);
      }
      return times;
    }, n);
  const metrics = async () => {
    await cdp.send("HeapProfiler.collectGarbage");
    const { metrics } = await cdp.send("Performance.getMetrics");
    return {
      ...(await p
        .locator(".viewer canvas")
        .evaluate((c) => ({
          textures: +c.dataset.textures,
          geometries: +c.dataset.geometries,
          quality: +c.dataset.quality,
        }))),
      listeners: metrics.find((m) => m.name === "JSEventListeners").value,
    };
  };
  await p.waitForTimeout(1800);
  report.legacy = await orbit();
  console.log("legacy", report.legacy);
  await click("Вернуть ракурс");
  await change(6);
  report.maps = await p.evaluate(() => {
    const list = performance.getEntriesByType("resource").filter((r) => r.name.includes("/textures/facade/"));
    return {
      count: list.length,
      maxMs: Math.round(Math.max(...list.map((r) => r.duration))),
      sumBytes: list.reduce((v, r) => v + r.transferSize, 0),
    };
  });
  report.styled = await orbit();
  console.log("styled", report.styled);
  await click("Вернуть ракурс");
  report.times = await change(100);
  report.p95 = [0, 1].map((i) => report.times.map((t) => t[i]).sort((a, b) => a - b)[94]);
  console.log("p95", report.p95);
  if (!mobile) {
    await click("В сравнение");
    await change(3);
    await click("В сравнение");
    const compare = async () => {
      await click("Сравнить");
      await p.locator(".comparisons img").nth(1).waitFor({ timeout: 60000 });
      await click("К редактору");
    };
    await compare();
    report.series = [];
    for (let i = 0; i < 3; i++) {
      await change(20);
      await compare();
      await p.waitForTimeout(800);
      report.series.push(await metrics());
      console.log(report.series.at(-1));
    }
  }
  assert.deepEqual(errors, []);
  assert.deepEqual(writes, []);
  writeFileSync(root + (mobile ? "mobile" : "desktop") + ".json", JSON.stringify(report, null, 2));
} finally {
  await browser.close();
}
