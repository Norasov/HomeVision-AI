import assert from "node:assert/strict";
import { chromium } from "playwright-core";
import { demo } from "../src/geometry.ts";

const browser = await chromium.launch({ channel: "chrome" });
try {
  const page = await browser.newPage({
    viewport: { width: 1280, height: 820 },
  });
  page.setDefaultTimeout(5000);
  const list = Promise.withResolvers();
  const drawing = Promise.withResolvers();
  await page.route("**/api/v1/**", async (route) => {
    const url = new URL(route.request().url());
    let data = [];
    if (url.pathname.endsWith("/listings")) {
      await list.promise;
      data = ["first", "second"].map((id) => ({
        id,
        title: id,
        mode: "apartment",
        totalAreaM2: 65,
        floors: 1,
        price: 0,
      }));
    } else if (url.pathname.endsWith("/first")) {
      await drawing.promise;
      data = { plan: demo };
    } else if (url.pathname.endsWith("/second")) {
      data = { plan: null };
    }
    await route.fulfill({ json: { success: true, data } });
  });
  await page.goto("http://localhost:5173/#market");
  const loading = page.locator(".marketSkeleton");
  await loading.waitFor();
  assert.equal(await loading.locator(".thumb:visible").count(), 6);
  assert.equal(await loading.locator("a,button").count(), 0);
  assert.ok(
    await loading.evaluate(
      (el) => el.getAnimations({ subtree: true }).length > 0,
    ),
  );
  await page.setViewportSize({ width: 390, height: 844 });
  assert.equal(await loading.locator(".thumb:visible").count(), 2);
  await page.emulateMedia({ reducedMotion: "reduce" });
  await page.getByRole("button", { name: "Сменить тему" }).click();
  assert.equal(
    await loading.evaluate((el) => el.getAnimations({ subtree: true }).length),
    0,
  );
  assert.ok(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  );
  list.resolve();
  await loading.waitFor({ state: "detached" });
  const first = page.locator('a[href="#listing/first"]');
  await first.locator(".thumb.waiting").waitFor();
  assert.equal(await first.locator("h2").innerText(), "first");
  await page.getByText("План недоступен", { exact: true }).waitFor();
  drawing.resolve();
  await first.locator(".thumb .map").waitFor();
  assert.equal(await page.locator(".thumb.waiting").count(), 0);
  console.log(
    "Market list, delayed plan, unavailable plan and reduced motion passed",
  );
} finally {
  await browser.close();
}
