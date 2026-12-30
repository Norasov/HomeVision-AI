import test from "node:test";
import assert from "node:assert/strict";
import family from "./family.json" with { type: "json" };
import ready from "../src/ready.json" with { type: "json" };
import { choicesFor, styles } from "../src/appearance.ts";
import { cutDetails, facadeDetails, facadePlanes, facadeSides, skin } from "../src/facade.ts";
import { skinGeometry } from "../src/world/surface.ts";
import { aheadOf, frontDoor, porchLayout } from "../src/world/site.ts";

const houses = ready.filter(r => r.plan.mode === "house").map(r => r.plan);
const newStyles = Object.keys(styles).filter(id => id !== "legacy");
const looks = plan => newStyles.flatMap(id => choicesFor(plan, id));
const detailsOf = (plan, look) => facadeDetails(plan, look.scheme, frontDoor(plan)?.id, aheadOf(plan));

/** О: одноэтажный прямоугольник 10 × 7 м. Проёмы заданы от левого или верхнего конца стены. */
function single(openings, entranceSide = "south") {
  const nodes = [[-150, -150], [10150, -150], [10150, 7150], [-150, 7150]]
    .map(([x, y], i) => ({ id: "N" + i, x, y }));
  const wall = (id, from, to) => ({ id, from, to, thicknessMm: 300, isExternal: true, heightMm: 2800 });
  return {
    mode: "house",
    floors: [{
      number: 1, elevationMm: 0, heightMm: 2800, nodes, stairs: [],
      walls: [wall("north", "N0", "N1"), wall("east", "N1", "N2"), wall("south", "N3", "N2"), wall("west", "N0", "N3")],
      openings: openings.map(([wallId, type, offsetMm, widthMm], i) => ({
        id: "P" + i, wallId, type, offsetMm, widthMm,
        sillMm: type === "door" ? 0 : 900, heightMm: type === "door" ? 2100 : 1500,
      })),
      rooms: [{ id: "R1", type: "hallway", name: "Прихожая", areaMm2: 7e7, anchor: { x: 5000, y: 3500 },
        contour: [{ x: 0, y: 0 }, { x: 10000, y: 0 }, { x: 10000, y: 7000 }, { x: 0, y: 7000 }] }],
    }],
    site: { widthMm: 24000, lengthMm: 24000, houseOffset: { x: 7000, y: 8000 }, entranceSide, objects: [] },
  };
}
const look = (id, plan = family) => choicesFor(plan, id)[0].look;
const kindsOf = (r, kind, of) => r.details.filter(d => d.kind === kind && (!of || d.of === of));
/** Прямоугольник детали на плоскости фасада: вдоль стены и по высоте, мм. */
function area(d) {
  const [x, y, z, w, h, l] = d.box, flat = d.key[0] === "y";
  const at = flat ? x : z, long = flat ? w : l;
  return { start: at - long / 2, end: at + long / 2, low: y - h / 2, high: y + h / 2 };
}
const crosses = (a, b, gap = 1) =>
  a.start < b.end - gap && a.end > b.start + gap && a.low < b.high - gap && a.high > b.low + gap;

test("PorchLayout_ДоГраницыМетр_ОбеСтупениВнутри", () => {
  const plan = single([["south", "door", 4500, 1000]]);
  plan.site.lengthMm = 16300;
  assert.equal(aheadOf(plan), 1000);
  const porch = porchLayout(plan);
  assert.ok(porch.upper > 150 && porch.upper < porch.lower);
  assert.ok(porch.lower <= 1150);
  plan.site.objects.push({ type: "garage", x: 13100, y: 15600, widthMm: 3000, lengthMm: 600 });
  assert.equal(porchLayout(plan), undefined);
});

test("FacadeDetails_ОкноВ50МмОтДвери_НаличникНеЗадеваетОкно", () => {
  for (const offset of [2950, 5550]) {
    const plan = single([["south", "door", 4500, 1000], ["south", "window", offset, 1500]]);
    const window = facadePlanes(plan.floors[0]).flatMap(p => p.openings).find(o => o.id === "P1");
    for (const id of newStyles) {
      const r = detailsOf(plan, look(id, plan));
      const trim = kindsOf(r, "casing", "P0");
      assert.ok(trim.every(d => !crosses(area(d), window, 0)), id);
      assert.ok(trim.length || r.skipped.some(v => v.kind === "casing" && v.of === "P0"));
    }
  }
});

test("FacadePlanes_СтенаСТстыком_ОднаПлоскостьДоНаружныхУглов", () => {
  for (const floor of family.floors) {
    const planes = facadePlanes(floor), sides = facadeSides(floor);
    assert.equal(planes.length, 4);
    assert.deepEqual(planes.flatMap(p => p.wallIds).sort(), sides.map(s => s.wallId).sort());
    assert.equal(planes.flatMap(p => p.openings).length, sides.flatMap(s => s.openings).length);
    for (const p of planes) {
      for (const o of p.openings) assert.ok(floor.openings.some(q => q.id === o.id && q.wallId === o.wallId));
      // Соседние плоскости сходятся в одном углу, поэтому на ребре дома нет щели.
      const corners = planes.filter(q => q.axis !== p.axis).map(q => q.outside).sort((a, b) => a - b);
      assert.deepEqual([p.start, p.end], corners);
    }
  }
  const south = facadePlanes(family.floors[0]).find(p => p.axis === "x" && p.normal === 1);
  assert.equal(south.outside, 7000 + skin);
});

test("SkinGeometry_ТстыкИОкно_УзорПривязанКОсиФасадаИВысоте", () => {
  for (const [i, floor] of family.floors.entries())
    for (const plane of facadePlanes(floor)) {
      const g = skinGeometry([{ plane, low: floor.elevationMm, high: floor.elevationMm + plane.height, base: floor.elevationMm }]);
      const { position, uv, normal } = g.attributes;
      let area = 0;
      for (let k = 0; k < position.count; k++) {
        if (normal.getY(k)) continue;
        const along = plane.axis === "x" ? position.getX(k) : position.getZ(k);
        assert.ok(Math.abs(uv.getX(k) - along) < 1e-5, "ряд сдвинут вдоль стены");
        assert.ok(Math.abs(uv.getY(k) - position.getY(k)) < 1e-5, "ряд сдвинут по высоте");
        assert.equal(Math.sign(plane.axis === "x" ? normal.getZ(k) : normal.getX(k)), plane.normal);
      }
      // Площадь отделки равна площади плоскости без проёмов: нет щелей и наложений.
      for (let k = 0; k < position.count; k += 4) {
        if (normal.getY(k)) continue;
        const us = [0, 1, 2, 3].map(n => uv.getX(k + n)), vs = [0, 1, 2, 3].map(n => uv.getY(k + n));
        area += (Math.max(...us) - Math.min(...us)) * (Math.max(...vs) - Math.min(...vs));
      }
      const holes = plane.openings.reduce((s, o) => s + (o.end - o.start) * (o.high - o.low), 0);
      assert.ok(Math.abs(area - ((plane.end - plane.start) * plane.height - holes) / 1e6) < 1e-3, "этаж " + i);
    }
});

test("FacadeDetails_ВсеВариантыИДома_ПроёмыСвободныИДеталиНеНаложены", () => {
  for (const plan of houses) for (const { look: l, styleId, variantId } of looks(plan)) {
    const r = detailsOf(plan, l);
    plan.floors.forEach((floor, i) => {
      for (const plane of facadePlanes(floor)) {
        const mine = r.details.filter(d => d.floor === i && d.key === plane.key);
        for (const o of plane.openings) {
          const hole = { ...o, low: o.low + floor.elevationMm, high: o.high + floor.elevationMm };
          for (const d of mine) assert.ok(!crosses(area(d), hole), `${styleId}/${variantId}: ${d.kind} закрывает ${o.id}`);
        }
        const own = kind => mine.filter(d => d.kind === kind).map(area);
        for (const [a, b] of [["casing", "corner"], ["casing", "insert"], ["shutter", "corner"], ["shutter", "insert"],
          ["shutter", "casing"], ["insert", "corner"], ["insert", "base"], ["casing", "base"], ["casing", "cornice"]])
          for (const p of own(a)) for (const q of own(b))
            assert.ok(!crosses(p, q), `${styleId}/${variantId}: ${a} и ${b} пересекаются`);
      }
    });
  }
});

test("FacadeDetails_Пояс_ТолькоМеждуЭтажами", () => {
  const one = houses.find(p => p.floors.length === 1);
  for (const { look: l, styleId } of looks(family)) {
    assert.equal(kindsOf(detailsOf(one, l), "belt").length, 0);
    const belts = kindsOf(detailsOf(family, l), "belt");
    if (l.scheme.belt) assert.ok(belts.length >= 4, styleId);
    const [ground, upper] = family.floors;
    for (const b of belts.map(area)) {
      assert.ok(b.low >= ground.heightMm - 1);
      assert.ok(b.high <= upper.elevationMm + 1);
    }
  }
});

test("FacadeDetails_ДверьТеррасыИВход_ЦокольПрерываетсяДверьСвободна", () => {
  const plan = single([["south", "door", 4500, 1000], ["north", "door", 2000, 1000], ["south", "window", 6300, 1500]]);
  for (const { look: l, styleId } of looks(plan)) {
    const r = detailsOf(plan, l);
    for (const id of ["P0", "P1"]) {
      const plane = facadePlanes(plan.floors[0]).find(p => p.openings.some(o => o.id === id));
      const door = plane.openings.find(o => o.id === id);
      for (const d of r.details.filter(d => d.key === plane.key)) {
        const a = area(d);
        // Створка открывается наружу на ширину двери: перед проёмом ниже двери пусто.
        assert.ok(a.end <= door.start + 1 || a.start >= door.end - 1 || a.low >= door.high - 1, `${styleId}: ${d.kind} у ${id}`);
      }
    }
    for (const lamp of r.lamps) assert.ok(lamp.low > 1200);
    const base = kindsOf(r, "base").filter(d => d.key === "y7150").map(area);
    if (l.scheme.base) assert.ok(base.some(a => a.end <= 4350) && base.some(a => a.start >= 5350), styleId);
  }
});

test("FacadeDetails_ОкноУУглаИРядомСДверью_СтавниИсключеныСПричиной", () => {
  // P1 в 300 мм от угла, P2 рядом с дверью, P3 на свободной стене.
  const plan = single([["south", "door", 4500, 1000], ["south", "window", 450, 1500], ["south", "window", 5800, 1500], ["north", "window", 4000, 1800]]);
  const r = detailsOf(plan, look("american", plan));
  assert.deepEqual(kindsOf(r, "shutter").map(d => d.of).filter((v, i, a) => a.indexOf(v) === i), ["P3"]);
  const missed = r.skipped.filter(s => s.kind === "shutter");
  assert.deepEqual(missed.map(s => s.of).sort(), ["P1", "P2"]);
  assert.ok(missed.every(s => /не хватает/.test(s.reason)));
});

test("FacadeDetails_ТесноеОкно_НаличникУменьшенДоМинимумаЗатемУбран", () => {
  const width = gap => {
    const plan = single([["south", "door", 7000, 1000], ["north", "window", 2000, 1500], ["north", "window", 3500 + gap, 1500]]);
    const r = detailsOf(plan, look("american", plan));
    return kindsOf(r, "casing", "P1").map(area).filter(a => a.high - a.low > 1000).map(a => Math.round(a.end - a.start));
  };
  const full = look("american").scheme.casing;
  assert.deepEqual(width(900), [full.width, full.width]);
  assert.deepEqual(width(2 * full.min), [full.min, full.min]);
  assert.deepEqual(width(full.min - 10), []);
});

test("FacadeDetails_ГлухаяСтенаИУзкийПростенок_РитмИлиТолькоМатериал", () => {
  const blind = single([["south", "door", 4500, 1000]]);
  // На севере самый широкий простенок уже 900 мм.
  const narrow = single([["south", "door", 4500, 1000], ["north", "window", 800, 2600], ["north", "window", 3900, 2600], ["north", "window", 7000, 2600]]);
  for (const { look: l, styleId, variantId } of looks(blind)) {
    const inserts = plan => kindsOf(detailsOf(plan, l), "insert").filter(d => d.key === "y-150");
    if (l.scheme.insert && l.scheme.insert.place !== "entrance")
      assert.ok(inserts(blind).length > 0, `${styleId}/${variantId}: глухая стена пустая`);
    assert.equal(inserts(narrow).length, 0, `${styleId}/${variantId}: вставка в узком простенке`);
  }
});

test("FacadeDetails_СоседнееОкноУВхода_ОдинСветильникИУзкийКозырёк", () => {
  const free = single([["south", "door", 4500, 1000]]);
  const right = single([["south", "door", 4500, 1000], ["south", "window", 5700, 1800]]);
  const both = single([["south", "door", 4500, 1000], ["south", "window", 5700, 1800], ["south", "window", 2500, 1800]]);
  for (const { look: l, styleId } of looks(free)) {
    const [a, b, c] = [free, right, both].map(p => detailsOf(p, l));
    const main = r => r.lamps.filter(v => v.of === "P0").length;
    assert.deepEqual([main(a), main(b), main(c)], [2, 1, 0], styleId);
    assert.ok(a.entrance.half > b.entrance.half, styleId);
    assert.ok(4850 + b.entrance.half <= 5550, styleId + ": козырёк над окном");
  }
});

test("FacadeDetails_ТесныйУчасток_КозырёкУкороченИлиИсключён", () => {
  const plan = single([["south", "door", 4500, 1000]]);
  const l = look("modern", plan);
  const full = detailsOf(plan, l).entrance.depth;
  plan.site.objects = [{ type: "canopy", x: 11000, y: 8000 + 7300 + 1000, widthMm: 3000, lengthMm: 5000 }];
  assert.ok(detailsOf(plan, l).entrance.depth < full);
  plan.site.objects[0].y = 8000 + 7300 + 300;
  const none = detailsOf(plan, l);
  assert.equal(none.entrance, undefined);
  assert.ok(none.skipped.some(s => s.kind === "entrance"));
});

test("FacadeDetails_РазворотСтенИПовтор_ТеЖеДетали", () => {
  const reversed = structuredClone(family);
  for (const f of reversed.floors) {
    for (const w of f.walls) {
      const [a, b] = [w.from, w.to].map(id => f.nodes.find(n => n.id === id));
      const length = Math.abs(a.x - b.x) + Math.abs(a.y - b.y);
      for (const o of f.openings.filter(o => o.wallId === w.id)) o.offsetMm = length - o.offsetMm - o.widthMm;
      [w.from, w.to] = [w.to, w.from];
    }
    f.openings.reverse();
  }
  const before = JSON.stringify(family);
  for (const { look: l } of looks(family)) assert.deepEqual(detailsOf(reversed, l), detailsOf(family, l));
  assert.equal(JSON.stringify(family), before);
});

test("FacadeDetails_ВсеСтили_ДеталиВыступаютПередОтделкой", () => {
  // Деталь вровень с отделкой мерцала бы, а деталь глубже её не была бы видна.
  for (const { styleId, look } of looks(family)) {
    for (const d of detailsOf(family, look).details) {
      const p = facadePlanes(family.floors[d.floor]).find(v => v.key === d.key), k = p.axis === "x" ? 2 : 0;
      const face = (d.box[k] + p.normal * d.box[k + 3] / 2 - p.outside) * p.normal;
      assert.ok(face >= skin + 5, `${styleId}: ${d.kind} выступает на ${face}`);
    }
  }
});

test("CutDetails_РазрезПервогоЭтажа_ДеталиНеВышеСтены", () => {
  for (const { styleId, look } of looks(family)) {
    const top = family.floors[0].heightMm, all = detailsOf(family, look).details.filter(d => d.floor === 0);
    const cut = cutDetails(all, top);
    assert.ok(cut.length > 0 && cut.length <= all.length);
    for (const { kind, box: [, y, , , h] } of cut) {
      assert.ok(h > 0 && y + h / 2 <= top, `${styleId}: ${kind} выше стены`);
    }
    // Низ деталей остаётся на месте.
    assert.equal(Math.min(...cut.map(d => d.box[1] - d.box[4] / 2)), Math.min(...all.map(d => d.box[1] - d.box[4] / 2)));
  }
});
