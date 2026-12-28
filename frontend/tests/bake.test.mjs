import test from "node:test";
import assert from "node:assert/strict";
import { bake } from "../src/bake.ts";
const white = [0.8, 0.8, 0.8];
const room = (v = {}) => ({
  contour: [
    [0, 0],
    [4, 0],
    [4, 5],
    [0, 5],
  ],
  height: 2.8,
  holes: [{ ax: 0, az: 1.5, bx: 0, bz: 3.5, low: 0.9, high: 2.4, to: -1 }],
  boxes: [],
  lamps: [],
  floor: [0.4, 0.3, 0.2],
  walls: white,
  ...v,
});
const sky = {
  zenith: [1, 1, 1],
  horizon: [1, 1, 1],
  sun: [0, 0, 0],
  sunDir: [-0.8, 0.6, 0],
};
function run(rooms, v = {}) {
  let last;
  for (const step of bake({
    rooms,
    sky,
    open: false,
    cell: 0.2,
    rays: 24,
    passes: 3,
    ...v,
  }))
    last = step;
  return last;
}
/** Освещённость пола в метрах. */
function floor(light, x, z, w = 4, d = 5) {
  const p = light.patches[0];
  const i = p.x + Math.floor((x / w) * p.w),
    j = p.y + Math.floor((z / d) * p.h);
  return light.data[(j * light.width + i) * 4];
}
test("floor is brighter near the window than in the far corner", () => {
  const r = run([room()]).rooms[0];
  assert.ok(floor(r, 0.9, 2.5) > floor(r, 3.8, 0.2) * 2);
  assert.ok(r.data.every((v) => Number.isFinite(v) && v >= 0));
});
test("furniture casts a soft shadow", () => {
  const box = { x: 1, y: 0, z: 2.5, w: 0.4, h: 1.5, d: 2, albedo: white };
  const free = run([room()]).rooms[0],
    dark = run([room({ boxes: [box] })]).rooms[0];
  assert.ok(floor(dark, 1.6, 2.5) < floor(free, 1.6, 2.5) * 0.7);
});
test("sun is excluded from the map but its reflection lights the ceiling", () => {
  const lit = run([room()], { sky: { ...sky, sun: [10, 10, 10] } }).rooms[0],
    plain = run([room()]).rooms[0];
  const p = lit.patches[1],
    k = ((p.y + (p.h >> 1)) * lit.width + p.x + (p.w >> 1)) * 4;
  assert.ok(lit.data[k] > plain.data[k] * 1.3);
});
test("light passes through a door into a windowless room", () => {
  const door = { ax: 4, az: 2, bx: 4, bz: 3, low: 0, high: 2.1 };
  const dark = {
    ...room(),
    contour: [
      [4.1, 0],
      [7, 0],
      [7, 5],
      [4.1, 5],
    ],
    holes: [{ ...door, ax: 4.1, bx: 4.1, to: 0 }],
  };
  const r = run([
    room({ holes: [...room().holes, { ...door, to: 1 }] }),
    dark,
  ]).rooms[1];
  assert.ok(r.data.some((v, i) => i % 4 === 0 && v > 0.01));
});
test("probe under a lamp receives light from above", () => {
  const lamp = { x: 2, y: 2.4, z: 2.5, radius: 0.1, power: [3, 3, 3] };
  const g = run([room({ holes: [], lamps: [lamp] })]).probes;
  const ix = Math.floor(((2 - g.min[0]) / (g.max[0] - g.min[0])) * g.size[0]),
    iz = Math.floor(((2.5 - g.min[2]) / (g.max[2] - g.min[2])) * g.size[2]);
  const at = (ix + (1 + iz * g.size[1]) * g.size[0]) * 27;
  assert.ok(g.data[at] > 0);
  assert.ok(g.data[at + 3] > 0, "vertical harmonic points to the lamp");
});
