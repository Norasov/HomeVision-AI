import assert from "node:assert/strict";
import { chromium } from "playwright-core";

const browser = await chromium.launch({ channel: "chrome" });
try {
  const page = await browser.newPage({ viewport: { width: 375, height: 812 } });
  page.setDefaultTimeout(5000);
  const posts = [];
  await page.route("**/api/v1/**", async (route) => {
    const req = route.request();
    if (req.method() === "POST")
      posts.push(new URL(req.url()).pathname.split("/").pop());
    await route.fulfill({
      status: 400,
      json: { success: false, message: "Проверьте данные" },
    });
  });
  await page.goto("http://localhost:5173/#register");
  const button = page.locator(".account form .primary");
  const email = page.locator("input[name=email]");
  const password = page.locator("input[name=password]");
  const name = page.locator("input[name=fullName]");
  assert.ok(await button.isDisabled());
  await name.fill("   ");
  await name.blur();
  assert.equal(await name.getAttribute("aria-invalid"), "true");
  await name.fill("Анна");
  await email.fill("anna@");
  await page.locator(".feedbackProgress").waitFor();
  assert.equal(await email.getAttribute("aria-invalid"), "false");
  await email.blur();
  assert.equal(await email.getAttribute("aria-invalid"), "true");
  await email.fill("anna@example.com");
  for (const value of ["тест2", "12345678", "безцифры"]) {
    await password.fill(value);
    assert.ok(await button.isDisabled());
  }
  await password.fill("Квартира7");
  assert.ok(await button.isEnabled());
  assert.equal(await page.locator(".feedbackCheck").count(), 3);
  await email.clear();
  assert.ok(await button.isDisabled());
  await email.fill("anna@example.com");
  assert.deepEqual(posts, []);
  await button.click();
  await page.locator('[role="alert"]').waitFor();
  assert.deepEqual(posts, ["register"]);
  await page.goto("http://localhost:5173/#login");
  await page.getByRole("heading", { name: "Вход" }).waitFor();
  await page.emulateMedia({ reducedMotion: "reduce" });
  await email.fill("anna@example.com");
  await password.fill("x");
  assert.ok(await button.isEnabled());
  assert.equal(await page.locator(".feedbackCheck").count(), 2);
  assert.ok(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  );
  await password.press("Enter");
  await page.locator('[role="alert"]').waitFor();
  assert.deepEqual(posts, ["register", "login"]);
  await password.fill("y");
  assert.equal(await page.locator('[role="alert"]').count(), 0);
  console.log("Registration, login and feedback passed");
} finally {
  await browser.close();
}
