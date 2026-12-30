/**
 * Копирует каталог оформления с сервера: сайт собирается отдельно, без папки backend.
 * Менять каталог нужно только там. Совпадение проверяет tests/savedAppearance.test.mjs.
 */
import { copyFileSync } from "node:fs";
const file = "catalog.v1.json";
copyFileSync(
  new URL("../../backend/src/HomeVision.Application/Appearance/" + file, import.meta.url),
  new URL("../src/" + file, import.meta.url),
);
console.log("Обновлён src/" + file);
