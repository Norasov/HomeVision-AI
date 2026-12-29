import assert from "node:assert/strict";
import { chromium } from "playwright-core";
import { demo } from "../src/geometry.ts";

const browser = await chromium.launch({ channel: "chrome" });
try {
  const page = await browser.newPage({ viewport: { width: 390, height: 844 } });
  page.setDefaultTimeout(6000);
  const deletes = [];
  const projects = ["Лофт", "Студия"].map((title, i) => ({
    id: String(i),
    title,
    currentVersionNumber: 1,
    updatedAt: "2026-01-01",
    mode: "apartment",
  }));
  await page.route("**/api/v1/**", async (route) => {
    const req = route.request(),
      path = new URL(req.url()).pathname.split("v1/")[1];
    const id = path.split("/")[1];
    if (req.method() === "DELETE") {
      deletes.push(path);
      if (deletes.length === 2)
        return route.fulfill({
          status: 409,
          json: { success: false, message: "Конфликт" },
        });
      projects.splice(
        projects.findIndex((p) => p.id === id),
        1,
      );
      return route.fulfill({ json: { success: true, data: id } });
    }
    const data =
      path === "projects"
        ? projects
        : path.endsWith("/versions")
          ? [{ number: 1, createdAt: "2026-01-01" }]
          : path.includes("versions/")
            ? { plan: demo }
            : projects.find((p) => p.id === id);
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
  await picks.first().click();
  await picks.last().click();
  const trigger = page.locator(".deleteProjects");
  await trigger.click();
  const hold = page.locator(".deleteHold");
  await hold.waitFor();
  assert.match(await page.locator("dialog").innerText(), /Лофт/);
  assert.match(await page.locator("dialog").innerText(), /Студия/);
  assert.ok(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  );
  await hold.click({ delay: 240 });
  await hold.hover();
  await page.mouse.down();
  await page.mouse.move(3, 3);
  await page.waitForTimeout(1650);
  await page.mouse.up();
  assert.deepEqual(deletes, []);
  await page.keyboard.press("Escape");
  await hold.waitFor({ state: "hidden" });
  await trigger.click();
  await hold.hover();
  await page.mouse.down();
  await page.waitForTimeout(800);
  if (process.env.HOLD_PREVIEW)
    await page.screenshot({ path: process.env.HOLD_PREVIEW });
  await page.waitForTimeout(1000);
  await page.mouse.up();
  await hold.waitFor({ state: "hidden" });
  await page.locator(".projectTile").last().waitFor();
  assert.deepEqual(deletes, ["projects/0", "projects/1"]);
  assert.equal(await picks.count(), 1);
  await page.locator(".projectTile a").click();
  await page.emulateMedia({ reducedMotion: "reduce" });
  await trigger.click();
  await hold.focus();
  await page.keyboard.down("Space");
  await page.waitForTimeout(200);
  await page.keyboard.up("Space");
  assert.equal(deletes.length, 2);
  await page.keyboard.down("Enter");
  await page.waitForURL("**/#projects");
  await page.keyboard.up("Enter");
  assert.deepEqual(deletes, ["projects/0", "projects/1", "projects/1"]);
  projects.push({ id: "draft", title: "Черновик", currentVersionNumber: 1 });
  await page.evaluate(() => {
    sessionStorage.clear();
    localStorage.setItem(
      "hv.drafts",
      JSON.stringify({ draft: { key: "demo", title: "Черновик" } }),
    );
    localStorage.setItem("hv.favorites.drafts", JSON.stringify(["draft"]));
  });
  await page.reload();
  await picks.first().click();
  await trigger.click();
  await hold.click({ delay: 1750 });
  await picks.first().waitFor({ state: "detached" });
  assert.equal(deletes.at(-1), "projects/draft");
  assert.equal(
    await page.evaluate(() => localStorage.getItem("hv.drafts")),
    "{}",
  );
  assert.equal(
    await page.evaluate(() => localStorage.getItem("hv.favorites.drafts")),
    "[]",
  );
  console.log(
    "Early release, pointer exit, Escape, partial failure and keyboard passed",
  );
} finally {
  await browser.close();
}
