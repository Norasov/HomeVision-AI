import assert from "node:assert/strict";
import { chromium } from "playwright-core";
import { demo } from "../src/geometry.ts";

const browser = await chromium.launch({ channel: "chrome" });
try {
  const page = await browser.newPage({
    viewport: { width: 1280, height: 850 },
  });
  page.setDefaultTimeout(4500);
  const projects = ["Лофт", "Лесной дом", "Студия", "У озера"].map(
    (title, i) => ({
      id: String(i),
      title,
      currentVersionNumber: 1,
      updatedAt: "2026-01-01",
      mode: "house",
    }),
  );
  const writes = [];
  await page.route("**/api/v1/**", async (route) => {
    const req = route.request();
    if (req.method() !== "GET") writes.push(req.method());
    const path = new URL(req.url()).pathname.split("v1/")[1];
    const data =
      path === "projects"
        ? projects
        : path.includes("versions")
          ? { plan: demo }
          : projects.find((p) => path === "projects/" + p.id);
    await route.fulfill({ json: { success: true, data } });
  });
  await page.goto("http://localhost:5173/#projects");
  await page.evaluate(() =>
    sessionStorage.setItem(
      "hv.login",
      JSON.stringify({ user: { id: "test-user" } }),
    ),
  );
  await page.reload();
  const picks = page.locator(".projectPick");
  await picks.first().waitFor();
  for (let i = 0; i < 4; i++) await picks.nth(i).click();
  await page.evaluate(() => window.scrollTo(0, 0));
  const first = page.locator(".projectTile").first();
  const box = await first.boundingBox();
  await page.mouse.move(box.x + 100, box.y + 80);
  await page.mouse.down();
  await page.mouse.move(580, 380, { steps: 6 });
  await page.locator(".projectTile.isLifted").first().waitFor();
  assert.equal(await page.locator(".projectTile.isLifted").count(), 4);
  await page.mouse.up();
  assert.equal(await page.locator(".projectTile.isPicked").count(), 4);
  assert.equal(await page.locator(".projectTile.isFavorite").count(), 0);
  await page.waitForTimeout(350);
  await page.mouse.move(box.x + 100, box.y + 80);
  await page.mouse.down();
  await page.mouse.move(580, 380, { steps: 6 });
  const target = await page.locator(".stackDrop").boundingBox();
  await page.mouse.move(
    target.x + target.width / 2,
    target.y + target.height / 2,
    { steps: 8 },
  );
  assert.equal(
    await page.locator(".stackDrop").getAttribute("data-over"),
    "true",
  );
  await page.mouse.up();
  await page.locator(".stackDrop").waitFor({ state: "hidden" });
  assert.equal(await page.locator(".projectTile.isFavorite").count(), 4);
  await page.reload();
  await page.locator(".projectTile.isFavorite").first().waitFor();
  await picks.first().press("Space");
  await page.keyboard.press("Escape");
  assert.equal(await page.locator(".stackDrop").count(), 0);
  await page.setViewportSize({ width: 375, height: 812 });
  await page.emulateMedia({ reducedMotion: "reduce" });
  await picks.first().click();
  await page.locator(".stackDrop").click();
  await page.locator(".stackDrop").waitFor({ state: "hidden" });
  assert.equal(await page.locator(".projectTile.isFavorite").count(), 3);
  assert.ok(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  );
  await page.evaluate(() => {
    sessionStorage.clear();
    localStorage.setItem(
      "hv.drafts",
      JSON.stringify({ 0: { title: "Лофт" }, 1: { title: "Лесной дом" } }),
    );
  });
  await page.reload();
  await picks.first().click();
  await picks.last().click();
  await page.locator(".stackDrop").click();
  await page.locator(".stackDrop").waitFor({ state: "hidden" });
  assert.equal(await page.locator(".projectTile.isFavorite").count(), 2);
  await first.locator("a").click();
  await page.waitForURL("**/#project/0");
  assert.deepEqual(writes, []);
  console.log(
    "Stacking, dropping, persistence, keyboard, drafts and mobile passed",
  );
} finally {
  await browser.close();
}
