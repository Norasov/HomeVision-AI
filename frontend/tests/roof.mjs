import assert from "node:assert/strict";
import { chromium } from "playwright-core";

const browser = await chromium.launch({
  channel: "chrome",
  args: ["--use-angle=d3d11", "--enable-gpu", "--ignore-gpu-blocklist", "--enable-unsafe-swiftshader"],
});
try {
  const p = await browser.newPage({ viewport: { width: 1050, height: 700 }, reducedMotion: "reduce" });
  const errors = [];
  p.on("dialog", d=>d.accept());
  p.on("pageerror", e => errors.push(e.message));
  const click = name => p.getByRole("button", { name, exact: true }).first().click();
  const shot = async id => {
    await p.waitForTimeout(1600);
    await p.screenshot({ path: "design/stage11/" + id + ".jpg", quality: 92 });
    console.log(id);
  };
  await p.goto((process.env.HOMEVISION_URL || "http://localhost:5173/") + "#ready/family");
  await click("3D-макет");
  await p.locator("canvas").first().waitFor();
  await p.locator(".renderLoading").waitFor({ state: "hidden", timeout: 90000 });
  await click("Весь дом");
  await click("Параметры");
  await p.getByLabel("Свет").selectOption("1");
  await click("Параметры");
  await click("Фасады");
  await p.getByLabel("Фасад", { exact: true }).selectOption("modern");
  await click("Свернуть панель");
  await shot("flat");
  const selector = p.getByLabel("Тип крыши", { exact: true });
  for (const type of ["shed", "gable", "hip"]) {
    await click("Фасады");
    await click("Крыша");
    await selector.selectOption(type, { timeout: 5000 });
    await click("Свернуть панель");
    await shot(type);
  }
  await click("В разрезе");
  await shot("cut");
  await click("Весь дом");
  await click("Фасады");
  await click("Крыша");
  assert.equal(await selector.inputValue(), "hip");
  await selector.selectOption("gable");
  await p.getByLabel("Уклон крыши").selectOption("800");
  await click("Свернуть панель");
  await shot("steep");
  const download = p.waitForEvent("download", { timeout: 90000 });
  await click("Фото");
  const photo = await download;
  assert.equal(photo.suggestedFilename(), "HomeVision.png");
  await photo.saveAs("test-results/stage11/roof.png");
  await p.setViewportSize({ width: 390, height: 844 });
  await shot("mobile");
  await p.locator(".viewer .tabs").getByText("Прогулка").click();
  await click("На улицу");
  await p.setViewportSize({ width: 1050, height: 700 });
  await p.waitForTimeout(900);
  await p.keyboard.down("w");
  await p.waitForTimeout(1400);
  await p.keyboard.up("w");
  await p.mouse.move(200, 510);
  await p.mouse.down();
  await p.mouse.move(828, 300, { steps: 12 });
  await p.mouse.up();
  await shot("walk");
  await click("К макету");
  await click("Фасады");
  await click("Крыша");
  assert.equal(await selector.inputValue(), "gable");
  assert.equal(await p.getByLabel("Уклон крыши").inputValue(), "800");
  await p.getByLabel("Свес").selectOption("100");
  await click("Свернуть панель");
  await click("Фасады");
  await click("Крыша");
  assert.equal(await p.getByLabel("Свес").inputValue(), "100");
  if (process.argv.includes("--matrix")) {
    for (const id of ["family", "bungalow"]) {
      await p.goto((process.env.HOMEVISION_URL || "http://localhost:5173/") + "#ready/" + id);
      await p.reload();
      await click("3D-макет");
      await p.locator("canvas").first().waitFor();
      await p.locator(".renderLoading").waitFor({ state: "hidden", timeout: 90000 });
      await click("Весь дом");
      for (const type of ["flat", "shed", "gable", "hip"]) {
        await click("Параметры");
        await p.getByLabel("Свет").selectOption("1");
        await click("Параметры");
        await click("Фасады");
        await click("Крыша");
        await selector.selectOption(type);
        await click("Свернуть панель");
        for (let angle = 0; angle < 4; angle++) {
          // OrbitControls поворачивает камеру с коэффициентом 0,6.
          if (angle) {
            await p.mouse.move(350, 350);
            await p.mouse.down();
            await p.mouse.move(642, 350, { steps: 6 });
            await p.mouse.up();
          }
          await p.waitForTimeout(1100);
          await p.screenshot({ path: "test-results/stage11/" + [id,type,angle].join("-") + ".jpg" });
        }
        console.log(id, type, "4 views");
      }
    }
  }
  assert.deepEqual(errors, []);
} finally {
  await browser.close();
}
