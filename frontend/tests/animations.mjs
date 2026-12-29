import { chromium } from "playwright-core";
import assert from "node:assert/strict";
import { demo } from "../src/geometry.ts";

const browser = await chromium.launch({ channel: "chrome" });
try {
  for (const mobile of [false, true]) {
    const page = await browser.newPage({
      viewport: mobile
        ? { width: 390, height: 844 }
        : { width: 1366, height: 850 },
      hasTouch: mobile,
      isMobile: mobile,
    });
    const device = mobile ? "phone" : "desktop";
    const errors = [];
    page.on("pageerror", (e) => errors.push(e.message));
    page.setDefaultTimeout(6000);
    const client = await page.context().newCDPSession(page);
    const tap = (locator) => (mobile ? locator.tap() : locator.click());
    async function pointer(type, x, y) {
      if (mobile)
        return client.send("Input.dispatchTouchEvent", {
          type: "touch" + type,
          touchPoints:
            type === "End" || type === "Cancel" ? [] : [{ x, y, id: 1 }],
        });
      if (type === "End") return page.mouse.up();
      await page.mouse.move(x, y);
      if (type === "Start") await page.mouse.down();
    }
    const center = async (locator) => {
      const b = await locator.boundingBox();
      return [b.x + b.width / 2, b.y + b.height / 2];
    };
    const url = "http://localhost:5173/#";
    const list = Promise.withResolvers(),
      plan = Promise.withResolvers();
    const writes = [];
    const projects = ["Лофт", "Студия", "Дом"].map((title, i) => ({
      title,
      id: String(i),
      mode: "apartment",
      totalAreaM2: 65,
      floors: 1,
      price: 0,
      currentVersionNumber: 1,
      updatedAt: "2026-01-01",
    }));
    await page.route("**/api/v1/**", async (route) => {
      const req = route.request();
      const path = new URL(req.url()).pathname.split("v1/")[1];
      if (req.method() !== "GET") writes.push(req.method() + " " + path);
      let data = [];
      if (path === "listings") {
        await list.promise;
        data = projects;
      }
      if (path.startsWith("listings/")) {
        await plan.promise;
        data = { plan: demo };
      }
      if (path === "projects") data = projects;
      if (path.includes("/versions/")) data = { plan: demo };
      if (req.method() === "DELETE") {
        const index = projects.findIndex((p) => path === "projects/" + p.id);
        assert.ok(index >= 0);
        data = projects.splice(index, 1)[0].id;
      }
      await route.fulfill({ json: { success: true, data } });
    });
    const animation = (name) =>
      page.waitForFunction(
        (n) => document.getAnimations().some((a) => a.animationName === n),
        name,
      );
    const check = async (name) => {
      assert.deepEqual(errors, []);
      assert.ok(
        await page.evaluate(
          () => document.documentElement.scrollWidth <= innerWidth + 1,
        ),
        name + " overflow",
      );
      console.log(device, name);
    };
    await page.goto(url + "login");
    const theme = page.locator(".themeSwitch");
    for (const dark of [true, false]) {
      await tap(theme);
      await animation("theme-reveal");
      await page.waitForFunction(
        () => !document.documentElement.hasAttribute("data-theme-wave"),
      );
      assert.equal(await theme.getAttribute("aria-pressed"), String(dark));
    }
    await check("theme");
    for (const route of ["login", "register"]) {
      await page.goto(url + route);
      const email = page.locator("input[name=email]");
      if (route === "register")
        await page.locator("input[name=fullName]").fill("Анна");
      await tap(email);
      await email.fill("anna@");
      await page.locator(".feedbackProgress").waitFor();
      await email.fill("anna@example.com");
      await animation("feedback-appear");
      await page.locator("input[name=password]").fill("Дом12345");
      assert.ok(await page.locator(".account .primary").isEnabled());
      await check(route);
    }
    await page.goto(url + "market");
    await animation("market-shimmer");
    assert.equal(
      await page.locator(".marketSkeleton .thumb:visible").count(),
      mobile ? 2 : 6,
    );
    list.resolve();
    await page.locator(".marketOffers .thumb.waiting").first().waitFor();
    await animation("market-shimmer");
    plan.resolve();
    await page.locator(".marketOffers .map").first().waitFor();
    await animation("market-reveal");
    await check("skeleton");
    await page.evaluate(() =>
      sessionStorage.setItem(
        "hv.login",
        JSON.stringify({ user: { id: "mock" } }),
      ),
    );
    await page.goto(url + "projects");
    await page.reload();
    const picks = page.locator(".projectPick");
    for (let i = 0; i < 2; i++) await tap(picks.nth(i));
    await page.evaluate(() => window.scrollTo(0, 0));
    const card = page.locator(".projectTile .thumb").first();
    const [x, y] = await center(card);
    const drop = page.locator(".stackDrop");
    await pointer("Start", x, y);
    await pointer("Move", x + 10, y + 45);
    await animation("gather");
    assert.equal(await page.locator(".isLifted").count(), 2);
    await pointer("Move", ...(await center(drop)));
    await pointer("End");
    await animation("file-projects");
    await drop.waitFor({ state: "hidden" });
    assert.equal(await page.locator(".isFavorite").count(), 2);
    await check("stack");
    await tap(picks.first());
    if (mobile) await page.setViewportSize({ width: 320, height: 680 });
    const bar = await page.locator(".stackBar").boundingBox();
    assert.ok(
      bar.x >= 0 && bar.x + bar.width <= page.viewportSize().width,
      JSON.stringify(bar),
    );
    const toast = await page.locator(".toast").boundingBox();
    assert.ok(
      !toast || toast.y + toast.height <= bar.y,
      "Toast covers project actions",
    );
    await tap(page.locator(".deleteProjects"));
    const hold = page.locator(".deleteHold");
    await hold.waitFor();
    assert.ok(
      await hold.evaluate((el) => el.scrollWidth <= el.clientWidth),
      "Hold label clipped",
    );
    const start = async () => {
      await pointer("Start", ...(await center(hold)));
      await page.waitForFunction(
        () =>
          Number(
            document
              .querySelector(".deleteHold")
              ?.style.getPropertyValue("--held"),
          ) > 0.15,
      );
    };
    await start();
    await pointer(mobile ? "Cancel" : "End");
    await page.waitForTimeout(1550);
    assert.deepEqual(writes, []);
    await start();
    await hold.waitFor({ state: "hidden" });
    await pointer("End");
    assert.deepEqual(writes, ["DELETE projects/0"]);
    await check("hold");
    await page.close();
  }
} finally {
  await browser.close();
}
