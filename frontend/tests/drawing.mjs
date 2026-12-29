import { chromium } from "playwright-core";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";

// Самый широкий готовый дом: на нём подписи мельче всего.
const list = JSON.parse(readFileSync("src/ready.json", "utf8"));
const width = (v) => Math.max(...v.plan.floors[0].nodes.map((n) => n.x));
const house = list.reduce((a, b) => (width(b) > width(a) ? b : a));

/** Видимые подписи комнат: размер букв в пикселях и выход за стены комнаты. */
const labels = (page) =>
  page.evaluate(() => {
    const map = [...document.querySelectorAll("svg.map")].pop(),
      rooms = [...map.querySelectorAll("polygon")].map((p) => p.getBoundingClientRect());
    return [...map.querySelectorAll(".roomLabel")]
      .filter((t) => t.getClientRects().length)
      .map((t) => {
        const parts = [t, ...t.querySelectorAll("tspan")],
          b = t.getBoundingClientRect();
        return {
          text: t.textContent,
          px: Math.min(
            ...parts.map((x) => parseFloat(getComputedStyle(x).fontSize) * map.getScreenCTM().a),
          ),
          fits: rooms.some(
            (r) => b.left > r.left - 3 && b.right < r.right + 3 && b.top > r.top - 3 && b.bottom < r.bottom + 3,
          ),
        };
      });
  });

const browser = await chromium.launch({ channel: "chrome" });
try {
  for (const [width, height] of [
    [390, 844],
    [844, 390],
    [1366, 850],
  ]) {
    const mobile = width < 1000;
    const page = await browser.newPage({
      viewport: { width, height },
      hasTouch: mobile,
    });
    const check = async (where, min) => {
      where = `${width} × ${height}, ${where}`;
      const all = await labels(page);
      assert.equal(all.length, house.plan.floors[0].rooms.length, where);
      for (const l of all) {
        assert.ok(l.fits, `${where}: «${l.text}» вышла за комнату`);
        assert.ok(l.px >= min, `${where}: «${l.text}» ${l.px.toFixed(1)} px`);
      }
    };
    await page.goto("http://localhost:5173/#ready/" + house.id, { waitUntil: "networkidle" });
    await page.locator(".preview .north").waitFor();
    // Размеры всегда можно прочитать в списке комнат.
    assert.match(await page.locator(".rooms .line").first().innerText(), /\d × \d/);
    await check("карточка", mobile ? 6 : 8);
    await page.getByText("2D-план").first().click();
    await page.locator(".viewer .north").waitFor();
    await check("полный экран", 10);
    if (mobile) {
      const box = page.locator(".planScroll");
      await box.evaluate((e) => e.scrollTo(e.scrollWidth, e.scrollHeight));
      assert.ok(await box.evaluate((e) => e.scrollLeft + e.scrollTop > 0), "план листается");
      const wall = await page.locator(".viewer .map").boundingBox();
      assert.ok(wall.x + wall.width <= width + 1, "виден правый край плана");
    }
    await page.close();
  }
} finally {
  await browser.close();
}
