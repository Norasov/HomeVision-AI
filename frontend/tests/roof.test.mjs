import test from "node:test";
import assert from "node:assert/strict";
import family from "./family.json" with { type: "json" };
import * as roof from "../src/roof.ts";
import ready from "../src/ready.json" with { type: "json" };
import { entrance, frontDoor } from "../src/world/site.ts";
import { facadeSides } from "../src/facade.ts";

const rectangle = { west: 0, east: 12000, north: 0, south: 8000 };
const square = { ...rectangle, east: 8000 };
const base = { walls: rectangle, top: 2800, entrance: "south" };

test("GarageRoof_ГаражУГраницы_ВсеСкатыВнутриУчастка", () => {
  let count = 0;
  for (const { plan: { site } } of ready) for (const g of site?.objects ?? []) {
    if (!/garage/i.test(g.type)) continue;
    count++;
    for (const type of Object.keys(roof.roofNames)) {
      const { faces } = roof.garageRoof(g, site, type, 500, "east");
      for (const [x, , z] of faces.flatMap(f => f.points)) {
        const u = x + g.x + g.widthMm / 2, v = z + g.y + g.lengthMm / 2;
        assert.ok(u >= 0 && u <= site.widthMm && v >= 0 && v <= site.lengthMm, type);
      }
    }
  }
  assert.ok(count >= 2);
});

test("RoofInput_ДваЭтажа_ГраниИОтметкаБезДвойногоСдвига", () => {
  const source = structuredClone(family);
  const upper = source.floors[1];
  upper.walls.find(w => w.id === "W1").thicknessMm = 400;
  const input = roof.roofInput(source);
  assert.deepEqual(input.walls, { west: -300, east: 10650, north: -350, south: 7000 });
  assert.equal(input.top, 5900);
  assert.equal(input.entrance, "south");
  assert.equal(roof.roofInput({ ...family, site: undefined }), undefined);
});

test("Ridge_ПрямоугольникИКвадрат_УчитываетВход", () => {
  assert.equal(roof.ridgeAlongX(rectangle, "east"), true);
  assert.equal(roof.ridgeAlongX({ ...rectangle, south: 15000 }, "north"), false);
  assert.equal(roof.ridgeAlongX(square, "east"), false);
  assert.equal(roof.ridgeAlongX(square, "north"), true);
});


test("FrontDoor_ОбеДвериНаЮге_ВыбранаПрихожая", () => {
  const villa = structuredClone(ready.find(p => p.id === "villa").plan);
  const f = villa.floors[0];
  const hall = f.rooms.find(r => r.type === "hallway");
  const entry = facadeSides(f).find(s => s.roomId === hall.id && s.openings.some(o => o.kind === "door"));
  const door = entry.openings.find(o => o.kind === "door");
  f.walls.sort((a,b) => Number(a.id === entry.wallId) - Number(b.id === entry.wallId));
  assert.equal(frontDoor(villa).id, door.id);
});

const site = { houseOffset: { x: 1000, y: 2000 }, widthMm: 20000, lengthMm: 30000, objects: [] };
const garage = { type: "garage", x: 13600, y: 10100, widthMm: 3500, lengthMm: 6000 };
test("Eaves_ГраницаУголИВысота_ОграниченыТолькоОпасныеСтороны", () => {
  const tight = { ...site, houseOffset: { x: 90, y: 2000 }, objects: [{ ...garage, x: 12690 }] };
  const e = roof.eaves(base, tight, 900);
  assert.equal(e.west, 90);
  assert.equal(e.north, 450);
  assert.ok(e.east < 200);
  assert.equal(roof.eaves({ ...base, top: 5900 }, tight, 450).east, 450);
  assert.equal(roof.eaves(base, site, 450, true).north, 100);
});

test("Eaves_НавесТеррасаИКозырёк_ПроверенаОтметкаНиза", () => {
  const canopy = { ...garage, type: "canopy", y: 3000, x: 13400 };
  const objects = [canopy, { ...canopy, type: "terrace", x: 0, widthMm: 1000 }];
  const low = roof.eaves({ ...base, top: 2650 }, { ...site, objects }, 450);
  assert.ok(low.east < 250);
  assert.equal(low.west, 450);
  assert.equal(roof.eaves(base, { ...site, objects }, 450).east, 450);
  assert.equal(roof.eaves({ ...base, top: 2490 }, site, 450).south, 0);
});

const over = { west: 400, east: 450, north: 200, south: 150 };

function closed(model) {
  const edges = new Map();
  for (const { points } of model.faces) {
    assert.ok(points.length >= 3);
    for (let i = 0; i < points.length; i++) {
      const a = points[i], b = points[(i + 1) % points.length];
      assert.ok(a.every(Number.isFinite));
      assert.notDeepEqual(a,b);
      const key = a + ":" + b;
      assert.ok(!edges.has(key), key);
      edges.set(key, b + ":" + a);
    }
  }
  for (const reversed of edges.values()) assert.ok(edges.has(reversed), reversed);
}

test("FlatRoof_РазныеСвесы_ЗамкнутыйПарапетИПлита", () => {
  const result = roof.flatRoof(base, over);
  closed(result);
  assert.deepEqual(result.bounds, { west: -400, east: 12450, north: -200, south: 8150, bottom: 2800, top: 3120 });
  assert.equal(result.faces.filter(f => f.points.every(p => p[1] === 320)).length, 4);
});

function normal({ points: [a, b, c] }) {
  const [x,y,z] = b.map((v,i) => v-a[i]);
  const [u,v,w] = c.map((value,i) => value-a[i]);
  return [y*w-z*v, z*u-x*w, x*v-y*u];
}

test("FlatRoof_СверхуИСнизу_ВнешниеНормали", () => {
  const { faces } = roof.flatRoof(base, over);
  for (const face of faces) {
    if (face.points.every(p => p[1] === 0)) assert.ok(normal(face)[1] < 0);
    if (face.points.every(p => p[1] === 320 || p[1] === 190) && new Set(face.points.map(p => p[1])).size === 1)
      assert.ok(normal(face)[1] > 0);
  }
});

const zero = { north: 0, east: 0, south: 0, west: 0 };
function planes(model) {
  return model.faces.filter(f => f.material === "slope" && normal(f)[1] > 0);
}
test("Shed_СеверИВосток_ВысокаяСторонаНадВходом", () => {
  for (const entrance of ["north", "east", "west", "south"]) {
    const model = roof.shedRoof({ ...base, entrance }, over);
    closed(model);
    const [plane] = planes(model);
    assert.equal(planes(model).length, 1);
    const axis = ["north","south"].includes(entrance) ? 2 : 0;
    const high = plane.points.filter(p => p[axis] === model.bounds[entrance]);
    assert.equal(high.length, 2);
    assert.ok(high.every(p => p[1] + base.top === model.bounds.top));
    const range = axis === 2 ? 8350 : 12850;
    assert.equal(Math.max(...plane.points.map(p => p[1])) - Math.min(...plane.points.map(p => p[1])), range * 0.2);
  }
});

test("Gable_ДвеОриентации_КонёкВдольДлиннойСтороны", () => {
  for (const walls of [rectangle, { ...rectangle, east: 6000 }]) {
    const input = { ...base, walls };
    for (const rise of [500, 800]) {
      const result = roof.gableRoof(input, zero, rise);
      closed(result);
      const slopes = planes(result);
      assert.equal(slopes.length, 2);
      const span = Math.min(walls.east, walls.south);
      assert.equal(result.bounds.top, base.top + 180 + span * rise / 2000);
      const ridge = slopes[0].points.filter(p => slopes[1].points.includes(p));
      assert.equal(ridge.length, 2);
      assert.ok(ridge.every(p => p[walls.east > walls.south ? 2 : 0] === span / 2));
      closed(roof.gableRoof(input, over, rise));
    }
  }
});

test("Hip_КвадратИУзкийДом_НетВырожденныхГраней", () => {
  for (const walls of [square, rectangle, { ...square, south: 26000 }]) {
    const model = roof.hipRoof({ ...base, walls }, over);
    closed(model);
    assert.equal(planes(model).length, 4);
    const peaks = new Set(planes(model).flatMap(f => f.points).filter(p => p[1] > 180));
    assert.equal(peaks.size, walls === square ? 1 : 2);
    for (const face of model.faces) assert.ok(Math.hypot(...normal(face)) > 0);
    for (const face of planes(model)) {
      const [x,y,z] = normal(face);
      assert.ok(Math.abs(Math.hypot(x,z)/y - 0.4) < 1e-8);
    }
  }
});

test("HouseRoof_СменаКрыши_СтарыйВидСохранёнИПланНеИзменён", () => {
  const copy = structuredClone(family);
  assert.equal(roof.houseRoof(copy, undefined), undefined);
  for (const type of Object.keys(roof.roofNames)) {
    const model = roof.houseRoof(copy, type);
    assert.equal(model.bounds.bottom, 5900);
    assert.ok(model.bounds.top > 5900);
    closed(model);
  }
  assert.deepEqual(copy, family);
});


const directions = ["south", "west", "north", "east"];

// Вращаем тестовый чертёж вместе с комнатами и обеими дверями, не меняя отступы.
function oriented(storeys, turns) {
  const plan = structuredClone(family);
  plan.floors = plan.floors.slice(0, storeys);
  plan.site = { ...site, widthMm: 40000, lengthMm: 40000,
    houseOffset: { x: 15000, y: 15000 }, entranceSide: directions[turns] };
  for (const f of plan.floors) {
    const points = [...f.nodes, ...f.rooms.flatMap(r => [...r.contour, r.anchor])];
    for (let i = 0; i < turns; i++) {
      for (const p of points) [p.x, p.y] = [-p.y, p.x];
      for (const s of f.stairs) {
        [s.x,s.y,s.widthMm,s.lengthMm] = [-s.y-s.lengthMm,s.x,s.lengthMm,s.widthMm];
      }
    }
  }
  return plan;
}

for (const levels of [1, 2]) {
  for (const [turns, direction] of directions.entries()) {
    for (const type of Object.keys(roof.roofNames)) {
      test(`Roof_${levels}эт_${direction}_${type}_ЗамкнутаяОболочка`, () => {
        const plan = oriented(levels, turns);
        const input = roof.roofInput(plan);
        assert.equal(input.entrance, direction);
        const door = entrance(plan);
        assert.deepEqual([door.dx, door.dy], [[0,1],[-1,0],[0,-1],[1,0]][turns]);
        const result = roof.houseRoof(plan, type);
        closed(result);
        assert.equal(result.bounds.bottom, levels === 1 ? 2800 : 5900);
        assert.equal(planes(result).length, { flat: 0, shed: 1, gable: 2, hip: 4 }[type]);
        for (const face of result.faces) {
          const n = normal(face);
          assert.ok(Math.hypot(...n) > 0);
          for (const [x,y,z] of face.points) {
            assert.ok(x >= result.bounds.west && x <= result.bounds.east);
            assert.ok(z >= result.bounds.north && z <= result.bounds.south);
            assert.ok(y >= 0 && y + input.top <= result.bounds.top);
          }
        }
      });
    }
  }
}

test("Eaves_КонтрольныйДомБ_ГраницыНавесИГараж", () => {
  const input = { ...base, walls: { ...square, east: 10000, south: 10000 }, top: 5900 };
  const plot = { ...site, houseOffset: { x: 1000, y: 12000 }, objects: [
    { type: "terrace", x: 1000, y: 9000, widthMm: 6000, lengthMm: 3000 },
    { type: "canopy", x: 12000, y: 18000, widthMm: 3000, lengthMm: 6000 },
    { type: "garage", x: 15500, y: 19000, widthMm: 3500, lengthMm: 6000 },
  ] };
  const limits = roof.eaves(input, plot, 450);
  assert.deepEqual(Object.values(limits), [450,450,450,450]);
  assert.ok(input.walls.east + plot.houseOffset.x + limits.east < plot.objects[1].x - 150);
  assert.ok(input.walls.west + plot.houseOffset.x - limits.west >= 0);
});

test("Roof_КвадратВытянутыйИНулевыеСвесы_ВсеКонструкцииЗамкнуты", () => {
  for (const walls of [square, { ...rectangle, east: 25000, south: 5000 }]) {
    for (const build of [roof.flatRoof, roof.shedRoof, roof.gableRoof, roof.hipRoof]) {
      for (const gaps of [zero, over, { ...over, east: 0, south: 0 }]) {
        const model = build({ ...base, walls }, gaps);
        closed(model);
        for (const face of model.faces) assert.ok(Math.hypot(...normal(face)) > 0);
      }
    }
  }
});

test("HouseRoof_Барнхаус_СвесНеБольше100", () => {
  for (const [short, limit] of [[true, 100], [false, 450]]) {
    const { bounds } = roof.houseRoof(family, "gable", 450, 500, short);
    assert.equal(roof.roofInput(family).walls.west - bounds.west, limit);
  }
});

test("CanopyRoof_ДваВида_ПрижатКСтенеИНеВышеПредела", () => {
  const gable = roof.canopyRoof("gable", 1200, 1300, 600).bounds;
  assert.deepEqual([gable.west, gable.east, gable.north, gable.south], [-1200, 1200, 0, 1300]);
  assert.ok(gable.top <= 600);
  const shed = roof.canopyRoof("shed", 1200, 1300, 600);
  assert.ok(shed.bounds.top <= 600);
  // Высокая кромка у стены: вода стекает от двери.
  const slope = shed.faces.find(f => f.material === "slope").points;
  const height = z => Math.max(...slope.filter(p => p[2] === z).map(p => p[1]));
  assert.ok(height(0) > height(1300));
  // Без места по высоте двускатного козырька нет.
  assert.equal(roof.canopyRoof("gable", 1200, 1300, 200), undefined);
});

test("GarageRoof_ЧетыреКонструкции_НеВышеРасчётаСвесов", () => {
  for (const w of [3500, 4000, 6000]) for (const type of Object.keys(roof.roofNames)) {
    const garage = { x: 1000, y: 1000, widthMm: w, lengthMm: 6200 };
    const { bounds } = roof.garageRoof(garage, { widthMm: 10000, lengthMm: 10000 }, type, 800, "east");
    // Столько закладывает eaves() для гаража: иначе свес дома и крыша гаража пересеклись бы.
    assert.ok(bounds.top <= w / 4 + 270, type);
    assert.ok(bounds.east - w / 2 <= 400);
  }
});
