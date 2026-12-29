import assert from "node:assert/strict";
import { chromium } from "playwright-core";

const browser = await chromium.launch({ channel: "chrome" });
try {
  const page = await browser.newPage();
  await page.goto("http://localhost:5173/#create");
  const toggle = page.getByRole("button", { name: "Сменить тему" });
  await toggle.waitFor();
  assert.equal(await toggle.getAttribute("aria-pressed"), "false");

  for (const dark of [true, false]) {
    await toggle.click();
    await page.waitForFunction(
      () =>
        document
          .getAnimations()
          .some((a) => a.animationName === "theme-reveal"),
      null,
      { timeout: 3000 },
    );
    await page.waitForFunction(
      () => !document.documentElement.hasAttribute("data-theme-wave"),
    );
    assert.equal(await toggle.getAttribute("aria-pressed"), String(dark));
    assert.equal(await page.locator(".app.dark").count(), Number(dark));
  }
  await page.emulateMedia({ reducedMotion: "reduce" });
  await toggle.press("Space");
  assert.equal(await toggle.getAttribute("aria-pressed"), "true");
  assert.equal(
    await page.evaluate(() =>
      document.documentElement.hasAttribute("data-theme-wave"),
    ),
    false,
  );
  await page.reload();
  assert.equal(await toggle.getAttribute("aria-pressed"), "true");
  for (const width of [320, 390, 768, 1280]) {
    await page.setViewportSize({ width, height: 800 });
    assert.ok(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
      String(width),
    );
  }
  console.log("Theme switching, reduced motion, persistence and widths passed");
} finally {
  await browser.close();
}
