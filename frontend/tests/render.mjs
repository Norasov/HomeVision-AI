import { chromium } from "playwright-core";
const browser = await chromium.launch({
  channel: "chrome",
  args: [
    "--use-angle=d3d11",
    "--enable-gpu",
    "--ignore-gpu-blocklist",
    "--enable-unsafe-swiftshader",
  ],
});
try {
  const p = await browser.newPage({ viewport: { width: 1280, height: 780 } });
  p.on("pageerror", (e) => console.log(e.message));
  p.on("console", (m) => {
    if (m.type() === "error") console.log(m.text().slice(-550));
  });
  await p.goto("http://localhost:5173/");
  await p.locator(".spot").click();
  await p.locator(".roomname").waitFor();
  await p.locator("canvas").waitFor();
  await p.locator(".renderLoading").waitFor({ state: "hidden" });
  await p.waitForTimeout(3600);
  await p.screenshot({ path: "design/after.jpg", quality: 92 });
  await p.getByText("3D-макет", { exact: true }).click();
  await p.waitForTimeout(2000);
  await p.screenshot({ path: "design/apartment-model.jpg", quality: 90 });
} finally {
  await browser.close();
}
