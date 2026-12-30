/**
 * Строит карты наружной отделки: цвет, нормали и шероховатость.
 * Каждый материал — функция: точка (метры от левого нижнего угла) → высота в мм, цвет 0–1 и шероховатость 0–1.
 * Нормали считаются из высоты. Все узоры периодические, поэтому края карты сходятся.
 * Запуск из папки frontend: node tools/facade-textures.mjs [имя материала]
 */
import { mkdirSync, writeFileSync } from "node:fs";
import { chromium } from "playwright-core";

const N = 1024;
const clamp = (v, a = 0, b = 1) => Math.min(b, Math.max(a, v));
const mix = (a, b, t) => a + (b - a) * t;
const step = (a, b, v) => { const t = clamp((v - a) / (b - a)); return t * t * (3 - 2 * t); };
const mod = (a, n) => ((a % n) + n) % n;
/** Случайное число 0–1, которое зависит только от номера ячейки. */
function hash(x, y, seed) {
  let h = Math.imul(x, 374761393) + Math.imul(y, 668265263) + Math.imul(seed, 2147483647);
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
}
/** Гладкий шум: nx × ny ячеек на карту. */
function noise(u, v, nx, ny, seed) {
  const x = u * nx, y = v * ny, i = Math.floor(x), j = Math.floor(y);
  const f = step(0, 1, x - i), g = step(0, 1, y - j);
  const at = (a, b) => hash(mod(i + a, nx), mod(j + b, ny), seed);
  return mix(mix(at(0, 0), at(1, 0), f), mix(at(0, 1), at(1, 1), f), g);
}
/** Несколько слоёв шума: крупные пятна и мелкие детали. Среднее 0,5. */
function cloud(u, v, nx, ny, seed, layers = 4) {
  let sum = 0, weight = 0;
  for (let k = 0, a = 1; k < layers; k++, a /= 2) {
    sum += a * noise(u, v, nx << k, ny << k, seed + k);
    weight += a;
  }
  return sum / weight;
}
const grey = (v) => [v, v, v];
const tint = (c, k) => c.map((v) => v * k);
const blend = (a, b, t) => a.map((v, i) => mix(v, b[i], t));
const rgb = (hex) => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255);

/** Кладка 250 × 77 мм со швом 10 мм и перевязкой в полкирпича. */
function brick(tones, joint) {
  const cols = 8, rows = 26, size = 2;
  const palette = tones.map(rgb), mortar = rgb(joint);
  return { size, at(x, y) {
    const u = x / size, v = y / size;
    // Кромка кирпича чуть неровная.
    const wx = x + (cloud(u, v, 64, 64, 5, 2) - 0.5) * 0.005;
    const wy = y + (cloud(u, v, 64, 64, 9, 2) - 0.5) * 0.004;
    const w = size / cols, h = size / rows;
    const row = Math.floor(wy / h), shift = mod(row, 2) * w / 2;
    const col = Math.floor((wx - shift) / w);
    const px = wx - shift - col * w, py = wy - row * h;
    const edge = Math.min(px, w - px, py, h - py) * 1000;
    const body = step(3.5, 7, edge);
    const id = [mod(col, cols), mod(row, rows)];
    const pick = hash(...id, 1), tone = palette[Math.floor(pick * palette.length)];
    const grain = cloud(u, v, 128, 128, 21, 3);
    const colour = tint(tone, mix(0.86, 1.1, hash(...id, 2)) * mix(0.86, 1.12, grain));
    const sand = tint(mortar, mix(0.85, 1.08, cloud(u, v, 256, 256, 33, 2)));
    return {
      h: body * (7 + 1.4 * hash(...id, 3)) + grain * 1.6,
      c: blend(sand, colour, body), r: mix(1, 0.86, body),
    };
  } };
}

/** Рисунок древесины: волокна идут вдоль доски. id — номер доски. */
function wood(along, across, id, seed) {
  const shift = hash(id, 0, seed) * 7;
  const bend = noise(along, across + shift, 3, 40, seed) * 0.02;
  const fibre = noise(along + shift, across + bend, 6, 512, seed + 1);
  const rings = noise(along + shift, across + bend, 2, 160, seed + 2);
  return 0.55 * rings + 0.45 * fibre;
}

const materials = {
  brick_red: brick(["#a4503a", "#94442f", "#b25f45", "#7d3a2b", "#a85540"], "#a59c90"),
  brick_gold: brick(["#cf9f5c", "#c08f4e", "#d9ad6c", "#b88347", "#d3a563"], "#cfc6b6"),
  brick_brown: brick(["#6b4a3c", "#5a3d32", "#7a5646", "#4c342c", "#6f5042"], "#8d857b"),

  /** Горизонтальный сайдинг: видимая часть доски 150 мм, нижняя кромка выступает. */
  siding: { size: 2.4, at(x, y) {
    const rows = 16, u = x / 2.4, v = y / 2.4, t = v * rows, row = Math.floor(t), f = t - row;
    const id = mod(row, rows), joint = Math.abs(mod(u - hash(id, 1, 3) + 0.5, 1) - 0.5) * 2400;
    const seam = 1 - step(0.8, 2.6, joint);
    const grain = wood(u, v, id, 40);
    const lip = step(0, 0.035, f);
    const shade = 1 - 0.42 * step(0.9, 0.99, f) - 0.25 * (1 - lip);
    return {
      h: 15 * (1 - f) * lip + grain * 0.7 - seam * 3,
      c: grey((0.9 + 0.05 * hash(id, 4, 3) + 0.06 * (grain - 0.5)) * shade * (1 - 0.3 * seam)),
      r: 0.62 + 0.12 * grain,
    };
  } },

  /** Вертикальная доска 133 мм в шпунт: узкая тень между досками, заметная текстура дерева. */
  boards: { size: 2.4, at(x, y) {
    const cols = 18, u = x / 2.4, v = y / 2.4, t = u * cols, col = Math.floor(t);
    const edge = Math.min(t - col, col + 1 - t) * (2400 / cols), id = mod(col, cols);
    const face = step(1.6, 4.5, edge), grain = wood(v, u, id, 60);
    // Редкие сучки.
    const ky = hash(id, 8, 6), kx = (id + 0.3 + 0.4 * hash(id, 9, 6)) / cols;
    const far = Math.hypot((u - kx) * 2400, (Math.abs(mod(v - ky + 0.5, 1) - 0.5)) * 1500);
    const knot = hash(id, 7, 6) > 0.45 ? 1 - step(5, 17, far) : 0;
    const c = (0.74 + 0.2 * hash(id, 2, 6)) * (0.72 + 0.5 * grain) * (1 - 0.45 * knot);
    return { h: 7 * face + grain * 1.1, c: grey(c * mix(0.32, 1, face)), r: 0.74 + 0.14 * (1 - grain) };
  } },

  /** Скандинавская обшивка: широкие доски, стыки закрыты нащельником 55 мм. */
  battens: { size: 2.4, at(x, y) {
    const cols = 10, u = x / 2.4, v = y / 2.4, t = u * cols, col = Math.floor(t), id = mod(col, cols);
    const off = Math.abs(t - col - 0.5) * 240, batten = 1 - step(26.5, 28.5, off);
    const grain = wood(v, u, id + batten * 20 > 15 ? id + 20 : id, 80);
    const shade = 1 - 0.4 * step(27, 30, off) * (1 - step(30, 44, off));
    return {
      h: 22 * batten + grain * 1.1,
      c: grey((0.84 + 0.07 * hash(id, batten > 0.5 ? 5 : 6, 8) + 0.2 * (grain - 0.5)) * shade),
      r: 0.8,
    };
  } },

  /** Камень рядами разной высоты. Оттенок у каждого камня немного свой. */
  stone: (() => {
    const rows = [0, 0.09, 0.22, 0.35, 0.44, 0.56, 0.7, 0.79, 0.91, 1];
    const cuts = rows.slice(1).map((_, r) => {
      const n = 6, out = [];
      for (let i = 0; i < n; i++) out.push((i + 0.62 * hash(i, r, 11)) / n);
      return out.sort((a, b) => a - b);
    });
    return { size: 2.4, at(x, y) {
      const u0 = x / 2.4, v0 = y / 2.4;
      const u = mod(u0 + (cloud(u0, v0, 24, 24, 13, 2) - 0.5) * 0.008, 1);
      const v = mod(v0 + (cloud(u0, v0, 24, 24, 17, 2) - 0.5) * 0.008, 1);
      const row = Math.max(0, rows.findIndex((r) => r > v) - 1), line = cuts[row];
      let i = line.findIndex((c) => c > u);
      if (i < 0) i = line.length;
      const left = i ? line[i - 1] : line.at(-1) - 1, right = i < line.length ? line[i] : line[0] + 1;
      const edge = Math.min(u - left, right - u, v - rows[row], rows[row + 1] - v) * 2400;
      const id = i % line.length, body = step(4, 14, edge);
      const face = cloud(u0, v0, 20, 20, 19, 5), grain = cloud(u0, v0, 200, 200, 23, 2);
      const warm = hash(id, row, 4), tone = blend([0.93, 0.87, 0.78], [0.8, 0.82, 0.84], warm);
      const c = tint(tone, mix(0.68, 1.02, hash(id, row, 5)) * mix(0.8, 1.14, face) * mix(0.93, 1.05, grain));
      return { h: body * (13 + 9 * hash(id, row, 6)) + face * 13 + grain, c: blend([0.5, 0.48, 0.45], c, body), r: 0.93 };
    } };
  })(),

  /** Бетонные панели 1,2 × 1,2 м со следами опалубки. */
  concrete: { size: 2.4, at(x, y) {
    const u = x / 2.4, v = y / 2.4, px = mod(x, 1.2), py = mod(y, 1.2);
    const edge = Math.min(px, 1.2 - px, py, 1.2 - py) * 1000, face = step(3, 6, edge);
    const hole = Math.hypot(Math.abs(px - 0.6) - 0.38, Math.abs(py - 0.6) - 0.38) * 1000;
    const tie = 1 - step(11, 15, hole), panel = hash(Math.floor(x / 1.2), Math.floor(y / 1.2), 7);
    const spots = cloud(u, v, 5, 5, 31, 5), pores = noise(u, v, 300, 300, 37) > 0.93 ? 1 : 0;
    const c = (0.74 + 0.07 * panel + 0.24 * (spots - 0.5)) * (1 - 0.1 * pores) * mix(0.5, 1, face) * (1 - 0.45 * tie);
    return { h: 6 * face - 8 * tie - pores * 0.8 + spots * 1.5, c: grey(c), r: 0.86 };
  } },

  /** Волнистая черепица 300 × 360 мм: нижняя кромка каждого ряда приподнята. */
  tiles: { size: 1.8, at(x, y) {
    const cols = 6, rows = 5, u = x / 1.8, v = y / 1.8, a = u * cols, b = v * rows;
    const id = [mod(Math.floor(a), cols), mod(Math.floor(b), rows)], f = b - Math.floor(b), p = a - Math.floor(a);
    const wave = p < 0.62 ? Math.sin((p / 0.62) * Math.PI) : 0.1 * Math.sin(((p - 0.62) / 0.38) * Math.PI);
    const lip = step(0, 0.03, f), grain = cloud(u, v, 48, 48, 41, 4);
    const shade = (1 - 0.5 * step(0.9, 1, f)) * (1 - 0.35 * (1 - lip)) * mix(0.72, 1, step(0, 0.35, wave));
    return {
      h: 38 * wave + 20 * (1 - f) * lip + grain * 1.5,
      c: grey((0.7 + 0.22 * hash(...id, 3)) * mix(0.86, 1.1, grain) * shade), r: 0.86,
    };
  } },

  /** Мягкая черепица: ряды 143 мм из лепестков разной ширины и оттенка. */
  shingle: { size: 2, at(x, y) {
    const rows = 14, u = x / 2, v = y / 2, b = v * rows, row = mod(Math.floor(b), rows), f = b - Math.floor(b);
    const n = 9, a = mod(u + hash(row, 0, 5), 1) * n, i = Math.floor(a);
    const cut = 0.25 + 0.5 * hash(i, row, 6), part = a - i < cut ? 0 : 1;
    const edge = Math.min(Math.abs(a - i - cut), a - i, 1 - a + i) * (2000 / n);
    const sand = noise(u, v, 512, 512, 51), lip = step(0, 0.05, f), gap = 1 - step(1, 3, edge);
    const c = (0.7 + 0.16 * hash(i * 2 + part, row, 7)) * mix(0.8, 1.15, sand);
    return {
      h: (6 * (1 - f) + 3 * part) * lip + sand * 0.8,
      c: grey(c * (1 - 0.4 * step(0.88, 1, f)) * (1 - 0.3 * (1 - lip)) * (1 - 0.25 * gap)), r: 0.96,
    };
  } },

  /** Фальцевая кровля: рёбра высотой 25 мм через полметра. */
  seam: { size: 2, at(x, y) {
    const u = x / 2, v = y / 2, p = mod(x, 0.5) * 1000, off = Math.abs(p - 250);
    const rib = 1 - step(7, 12, off), wave = cloud(u, v, 4, 3, 61, 3);
    const shade = 1 - 0.3 * step(10, 16, off) * (1 - step(16, 34, off));
    return { h: 25 * rib + wave * 2.2, c: grey((0.86 + 0.07 * (wave - 0.5) + 0.08 * rib) * shade), r: 0.62 + 0.1 * wave };
  } },
};

/** Общие для трёх кирпичей карты рельефа записываются один раз. */
const fileOf = (name) => name.replace(/^brick_.+/, "brick");
function render({ size, at }) {
  const height = new Float32Array(N * N);
  const maps = { color: [], normal: [], rough: [] };
  for (const k in maps) maps[k] = new Uint8ClampedArray(N * N * 4).fill(255);
  for (let j = 0; j < N; j++)
    for (let i = 0; i < N; i++) {
      // Первая строка картинки — верх карты.
      const s = at(((i + 0.5) / N) * size, ((N - 1 - j + 0.5) / N) * size), k = j * N + i;
      height[k] = s.h;
      for (let c = 0; c < 3; c++) {
        maps.color[k * 4 + c] = s.c[c] * 255;
        maps.rough[k * 4 + c] = s.r * 255;
      }
    }
  const pixel = (size * 1000) / N;
  for (let j = 0; j < N; j++)
    for (let i = 0; i < N; i++) {
      const h = (x, y) => height[mod(y, N) * N + mod(x, N)];
      const dx = (h(i + 1, j) - h(i - 1, j)) / (2 * pixel), dy = (h(i, j - 1) - h(i, j + 1)) / (2 * pixel);
      const l = Math.hypot(dx, dy, 1), k = (j * N + i) * 4;
      [-dx / l, -dy / l, 1 / l].forEach((n, c) => { maps.normal[k + c] = (n * 0.5 + 0.5) * 255; });
    }
  return maps;
}

const only = process.argv[2];
const folder = new URL("../public/textures/facade/", import.meta.url);
mkdirSync(new URL("lite/", folder), { recursive: true });
const browser = await chromium.launch({ channel: "chrome" });
try {
  const page = await browser.newPage();
  for (const [name, material] of Object.entries(materials)) {
    if (only && name !== only) continue;
    const maps = render(material);
    for (const [kind, data] of Object.entries(maps)) {
      if (kind !== "color" && name !== fileOf(name) && name !== "brick_red") continue;
      const file = (kind === "color" ? name : fileOf(name)) + "_" + kind + ".webp";
      const out = await page.evaluate(async ({ raw, N, sizes, quality }) => {
        const bytes = Uint8ClampedArray.from(atob(raw), (c) => c.charCodeAt(0));
        const full = new OffscreenCanvas(N, N);
        full.getContext("2d").putImageData(new ImageData(bytes, N, N), 0, 0);
        return Promise.all(sizes.map(async (n) => {
          const canvas = new OffscreenCanvas(n, n), ctx = canvas.getContext("2d");
          ctx.imageSmoothingQuality = "high";
          ctx.drawImage(full, 0, 0, n, n);
          const blob = await canvas.convertToBlob({ type: "image/webp", quality });
          return btoa(Array.from(new Uint8Array(await blob.arrayBuffer()), (b) => String.fromCharCode(b)).join(""));
        }));
      }, {
        raw: Buffer.from(data.buffer).toString("base64"), N, quality: kind === "color" ? 0.82 : 0.86,
        sizes: kind === "rough" ? [512, 256] : [1024, 512],
      });
      [new URL(file, folder), new URL("lite/" + file, folder)].forEach((url, i) => writeFileSync(url, Buffer.from(out[i], "base64")));
    }
    // Резервный цвет — среднее по карте.
    const mean = [0, 1, 2].map((c) => {
      let sum = 0;
      for (let k = c; k < maps.color.length; k += 4) sum += maps.color[k];
      return Math.round(sum / (N * N)).toString(16).padStart(2, "0");
    });
    console.log(name, "повтор", material.size, "м, средний цвет #" + mean.join(""));
  }
} finally {
  await browser.close();
}
