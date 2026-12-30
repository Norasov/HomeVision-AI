import { Suspense, useEffect, useMemo } from "react";
import * as T from "three";
import type { Finish, Look } from "../appearance";
import { cutDetails, facadeDetails, facadePlanes, type Detail, type Facade as Parts, type Plane } from "../facade";
import { bounds, type Plan, type Rect } from "../geometry";
import { canopyRoof, garageRoof, type RoofModel, type RoofType } from "../roof";
import { Boxes, type Solid } from "./Boxes";
import { Model } from "./Interior";
import { finish, type Materials } from "./materials";
import { Roof } from "./Roof";
import { NearSide } from "./Shell";
import { aheadOf, frontDoor, porchLayout } from "./site";
import { skinGeometry } from "./surface";

/** Светящийся плафон на улице. */
export function Glow({ list, on, kit }: { list: Solid[]; on: number; kit: Materials }) {
  const m = kit.get("matte", {
    color: "#fff1d8",
    emissive: new T.Color("#ffb766"),
    emissiveIntensity: 0.1 + on * 7,
  });
  return <Boxes list={list} m={m} cast={false} />;
}

let halo: T.CanvasTexture | undefined;
/** Мягкое пятно света: белое в середине, чёрное по краям. */
function haloTexture() {
  if (halo) return halo;
  const canvas = document.createElement("canvas");
  canvas.width = canvas.height = 128;
  const ctx = canvas.getContext("2d")!,
    g = ctx.createRadialGradient(64, 64, 0, 64, 64, 64);
  for (const [k, v] of [[0, 1], [0.25, 0.55], [0.55, 0.16], [1, 0]])
    g.addColorStop(k, `rgb(${[255, 255, 255].map((c) => Math.round(c * v)).join()})`);
  ctx.fillStyle = g;
  ctx.fillRect(0, 0, 128, 128);
  halo = new T.CanvasTexture(canvas);
  halo.colorSpace = T.SRGBColorSpace;
  return halo;
}
/** Плоское пятно на стене, м. Центр c и размеры — вдоль стены и по высоте, дальше стены пятно обрезано. */
type Patch = { axis: string; out: number; c: number; y: number; w: number; h: number; from: number; to: number; top: number };
/**
 * Свет на стене без источника света: полупрозрачное пятно складывается с цветом стены.
 * Настоящих источников в сцене остаётся столько же, сколько у прежнего вида.
 */
function Wash({ list, on }: { list: Patch[]; on: number }) {
  const geometry = useMemo(() => {
    const position: number[] = [], uv: number[] = [], index: number[] = [];
    list.forEach(({ axis, out, c, y, w, h, from, to, top }, i) => {
      const a0 = Math.max(from, c - w / 2), a1 = Math.min(to, c + w / 2), y0 = y - h / 2, y1 = Math.min(top, y + h / 2);
      for (const [a, b] of [[a0, y0], [a1, y0], [a1, y1], [a0, y1]]) {
        position.push(...(axis === "x" ? [a, b, out] : [out, b, a]));
        uv.push((a - c) / w + 0.5, (b - y) / h + 0.5);
      }
      index.push(...[0, 1, 2, 0, 2, 3].map((k) => k + i * 4));
    });
    const g = new T.BufferGeometry();
    g.setAttribute("position", new T.Float32BufferAttribute(position, 3));
    g.setAttribute("uv", new T.Float32BufferAttribute(uv, 2));
    g.setIndex(index);
    return g;
  }, [list]);
  useEffect(() => () => geometry.dispose(), [geometry]);
  if (!on || !list.length) return null;
  return (
    <mesh geometry={geometry}>
      <meshBasicMaterial map={haloTexture()} color="#ffb469" transparent opacity={on * 0.42}
        blending={T.AdditiveBlending} depthWrite={false} side={T.DoubleSide} />
    </mesh>
  );
}

/** Дерево с картой гладкого шпона идёт вдоль бруска, остальные узоры — по общей оси фасада. */
const grain = (f: Finish) => (f.material === "walnut" ? "y" : "facade");

type Skin = Parameters<typeof skinGeometry>[0];
function Skins({ list, m }: { list: Skin; m: T.Material }) {
  const geometry = useMemo(() => skinGeometry(list), [list]);
  useEffect(() => () => geometry.dispose(), [geometry]);
  // Тень уже даёт сама стена: она на 14 мм глубже.
  return <mesh geometry={geometry} material={m} receiveShadow />;
}

/** Светильник на стене. Размеры заданы относительно стены: вдоль неё, по высоте и наружу. */
function lampParts(lamps: Parts["lamps"], kind: Look["lamp"], planes: Plane[], top: number) {
  const body: Solid[] = [], glow: Solid[] = [], wash: Patch[] = [];
  for (const l of lamps) {
    const along = (l.start + l.end) / 2000, y = (l.low + l.high) / 2000, flat = l.axis === "x";
    const at = (a: number, v: number, out: number, w: number, h: number, d: number): Solid => {
      const o = l.outside / 1000 + l.normal * out;
      return flat ? [along + a, y + v, o, w, h, d] : [o, y + v, along + a, d, h, w];
    };
    if (kind === "bar") {
      body.push(at(0, 0, 0.03, 0.1, 0.4, 0.06));
      glow.push(at(0, 0, 0.066, 0.05, 0.34, 0.014));
    } else {
      body.push(at(0, 0.02, 0.01, 0.1, 0.26, 0.02), at(0, 0.165, 0.06, 0.03, 0.03, 0.1),
        at(0, 0.14, 0.12, 0.17, 0.03, 0.17), at(0, 0.17, 0.12, 0.09, 0.03, 0.09), at(0, -0.14, 0.12, 0.14, 0.025, 0.14),
        ...[-1, 1].flatMap((a) => [-1, 1].map((b) => at(a * 0.062, 0, 0.12 + b * 0.062, 0.014, 0.26, 0.014))));
      glow.push(at(0, -0.01, 0.12, 0.085, 0.21, 0.085));
    }
    const wall = planes.find((p) => p.key === l.key)!;
    wash.push({
      axis: l.axis, out: (l.outside + l.normal * 20) / 1000, c: along, y: y + 0.1, w: 1.7, h: 2.6,
      from: wall.start / 1000, to: wall.end / 1000, top,
    });
  }
  return { body, glow, wash };
}

/** Линейный свет под свесом: только там, где свес действительно есть. */
function eaveLight(planes: Plane[], top: number, roof: RoofModel) {
  const glow: Solid[] = [], wash: Patch[] = [];
  const edge = { x: { 1: roof.bounds.south, [-1]: roof.bounds.north }, y: { 1: roof.bounds.east, [-1]: roof.bounds.west } };
  for (const p of planes) {
    if (Math.abs(edge[p.axis as "x" | "y"][p.normal as 1] - p.outside) < 200) continue;
    const c = (p.start + p.end) / 2000, long = (p.end - p.start) / 1000, flat = p.axis === "x";
    const o = (p.outside + p.normal * 90) / 1000, near = (p.outside + p.normal * 60) / 1000;
    glow.push(flat ? [c, top - 0.012, o, long, 0.02, 0.03] : [o, top - 0.012, c, 0.03, 0.02, long]);
    // Пятно втрое шире стены: по её длине свет почти ровный. Верхняя половина обрезана крышей.
    wash.push({ axis: p.axis, out: near, c, y: top, w: long * 3, h: 2.4, from: p.start / 1000, to: p.end / 1000, top });
  }
  return { glow, wash };
}

/** Наружная отделка дома: стены, детали из facadeDetails, светильники и вход. */
export function Facade({ plan, look, roof, level, cut, kit, lamp, bright }: {
  plan: Plan;
  look: Look;
  roof?: RoofModel;
  /** Показать только до этого этажа включительно. */
  level: number;
  /** Скрывать у верхнего показанного этажа стены между камерой и комнатами. */
  cut: boolean;
  kit: Materials;
  lamp: number;
  /** На низком качестве остаются плафоны, но не источник света. */
  bright: boolean;
}) {
  const facade = useMemo(
    () => facadeDetails(plan, look.scheme, frontDoor(plan)?.id, aheadOf(plan)),
    [plan, look],
  );
  const whole = level === plan.floors.length - 1 && !cut;
  /** Части, которые исчезают вместе, собраны в одну группу и рисуются одной сеткой на материал. */
  const groups = useMemo(() => {
    type Group = { skins: Map<Finish, Skin>; details: Map<Detail["part"], Solid[]>; lamps: Parts["lamps"] };
    const out = new Map<string, Group>();
    const group = (floor: number, side: string) => {
      const key = cut && floor === level ? side : "inner";
      if (!out.has(key)) out.set(key, { skins: new Map(), details: new Map(), lamps: [] });
      return out.get(key)!;
    };
    plan.floors.slice(0, level + 1).forEach((f, i) => {
      const next = i < level ? plan.floors[i + 1] : undefined;
      const f0 = plan.floors.length > 1 && !i && look.ground ? look.ground : look.wall;
      for (const plane of facadePlanes(f)) {
        const { skins } = group(i, plane.key);
        skins.set(f0, [...(skins.get(f0) ?? []), {
          plane, base: f.elevationMm, low: f.elevationMm - (i ? 0 : 20),
          high: next ? next.elevationMm : f.elevationMm + plane.height,
        }]);
      }
    });
    const { elevationMm, heightMm } = plan.floors[level],
      shown = facade.details.filter((d) => d.floor <= level);
    // Без крыши и верхнего этажа детали заканчиваются там же, где стена.
    for (const d of whole ? shown : cutDetails(shown, elevationMm + heightMm)) {
      const { details } = group(d.floor, d.key);
      details.set(d.part, [...(details.get(d.part) ?? []), d.box.map((v) => v / 1000) as Solid]);
    }
    for (const l of facade.lamps) if (level >= 0) group(0, l.key).lamps.push(l);
    return [...out];
  }, [plan, facade, look, level, cut, whole]);
  const b = bounds(plan.floors[0].nodes),
    mid = { x: b.x + b.w / 2, y: b.y + b.h / 2 };
  const paints: Record<Detail["part"], Finish> = {
    base: look.base, trim: look.trim, accent: look.accent,
    // Без сглаживания тонкие тёмные щели между рейками дают муар, поэтому на низком качестве их нет.
    dark: bright ? { material: "dark", color: "#1d1b1a" } : look.accent, frame: { material: "matte", color: look.frame },
  };
  const ground = useMemo(() => facadePlanes(plan.floors[0]), [plan]);
  // Верх показанных стен: выше него светить не на что.
  const upper = plan.floors[level],
    height = (upper.elevationMm + upper.heightMm) / 1000;
  const eave = useMemo(
    () => (whole && roof && look.lamp === "bar" ? eaveLight(facadePlanes(upper), height, roof) : null),
    [whole, roof, look, upper, height],
  );
  return (
    <>
      {/* Основание под стенами и порогами дверей. */}
      <Boxes
        m={finish(kit, look.base)}
        along="facade"
        list={[[mid.x / 1000, -0.14, mid.y / 1000, b.w / 1000 + 0.34, 0.24, b.h / 1000 + 0.34]]}
      />
      {groups.map(([side, g]) => (
        <NearSide key={side} side={side} cut={cut} mid={mid}>
          {[...g.skins].map(([f, list], i) => <Skins key={i} list={list} m={finish(kit, f)} />)}
          {[...g.details].map(([part, list]) => (
            <Boxes key={part} list={list} m={finish(kit, paints[part])} along={grain(paints[part])} />
          ))}
          <Lamps list={g.lamps} kind={look.lamp} kit={kit} on={lamp} planes={ground} top={height} />
        </NearSide>
      ))}
      {facade.entrance && (
        <NearSide side={cut && !level ? facade.entrance.key : "inner"} cut={cut} mid={mid}>
          <Entrance e={facade.entrance} look={look} kit={kit} lamp={lamp} />
        </NearSide>
      )}
      <Porch plan={plan} look={look} kit={kit} lamp={lamp} bright={bright} />
      {eave && (
        <>
          <Glow kit={kit} on={lamp * 0.6} list={eave.glow} />
          <Wash on={lamp * 0.75} list={eave.wash} />
        </>
      )}
    </>
  );
}
function Lamps({ list, kind, kit, on, planes, top }: {
  list: Parts["lamps"]; kind: Look["lamp"]; kit: Materials; on: number; planes: Plane[]; top: number;
}) {
  const { body, glow, wash } = useMemo(() => lampParts(list, kind, planes, top), [list, kind, planes, top]);
  if (!list.length) return null;
  return (
    <>
      <Boxes m={kit.get("dark", { color: "#1f1d1b", roughness: 0.4 })} list={body} />
      <Glow kit={kit} on={on} list={glow} />
      <Wash on={on} list={wash} />
    </>
  );
}

/** Крыльцо, вазоны и свет у входа. */
function Porch({ plan, look, kit, lamp, bright }: { plan: Plan; look: Look; kit: Materials; lamp: number; bright: boolean }) {
  const layout = porchLayout(plan);
  if (!layout) return null;
  const { e, wall, lower, upper, half, pots } = layout, o = plan.site!.houseOffset;
  const w = e.width / 1000;
  const step = (end: number, width: number, y: number, height: number): Solid =>
    [0, y, (wall + end) / 2000, width / 1000, height, (end - wall) / 1000];
  return (
    <group position={[(e.x - o.x) / 1000, 0, (e.y - o.y) / 1000]} rotation-y={Math.atan2(e.dx, e.dy)}>
      <Boxes m={kit.get("darkStone")} along="x"
        list={[step(upper, Math.max(e.width, half * 2 - 300), -0.06, 0.13), step(lower, half * 2, -0.115, 0.09)]} />
      {pots && [-1, 1].map((k) => (
        <group key={k} position={[k * (w / 2 + 0.5), 0, 0.62]}>
          <Boxes m={finish(kit, look.trim)} along="facade" list={[[0, 0.21, 0, 0.36, 0.42, 0.36], [0, 0.42, 0, 0.4, 0.04, 0.4]]} />
          <Suspense fallback={null}>
            <Model name="outdoor/bush" kit={kit} position-y={0.38} scale={0.46} rotation-y={k} />
          </Suspense>
        </group>
      ))}
      {bright && <pointLight position={[0, 2.2, Math.min(0.9, upper / 1000)]} color="#ffb870" intensity={lamp * 5} distance={7} />}
    </group>
  );
}

/** Козырёк входа. Опор на земле нет: он держится на стене, поэтому участок проверять не нужно. */
function Entrance({ e, look, kit, lamp }: { e: NonNullable<Parts["entrance"]>; look: Look; kit: Materials; lamp: number }) {
  const flat = e.axis === "x",
    h = e.half / 1000,
    d = e.depth / 1000,
    trim = finish(kit, look.trim),
    accent = finish(kit, look.accent);
  // Кровля лежит на полочке чуть выше дверного наличника.
  const shelf = e.high + 130;
  const roof = useMemo(
    () => (e.kind === "gable" || e.kind === "shed" ? canopyRoof(e.kind, e.half, e.depth, e.top - shelf) : undefined),
    [e, shelf],
  );
  const light = (y: number, z: number, wide: number) =>
    <Glow kit={kit} on={lamp} list={[[0, y, z, wide, 0.012, 0.05]]} />;
  let body: React.ReactNode;
  if (e.kind === "portico")
    body = (
      <>
        <Boxes m={trim} along="facade" list={[
          [0, 2.36, d / 2, h * 2, 0.26, d],
          [0, 2.52, d / 2 + 0.03, h * 2 + 0.14, 0.07, d + 0.06],
          [0, 2.58, d / 2 + 0.05, h * 2 + 0.22, 0.05, d + 0.1],
          ...[-1, 1].flatMap((k): Solid[] => {
            const x = k * (h - 0.13);
            return [
              [x, 1.12, 0.05, 0.22, 2.2, 0.1], [x, 0.12, 0.065, 0.28, 0.24, 0.13], [x, 2.16, 0.065, 0.28, 0.12, 0.13],
              // Кронштейн из трёх уступов.
              [x, 2.17, d * 0.34, 0.16, 0.12, d * 0.62], [x, 2.05, d * 0.24, 0.16, 0.13, d * 0.42], [x, 1.93, d * 0.15, 0.16, 0.13, d * 0.24],
            ];
          }),
        ]} />
        {light(2.224, d * 0.55, h)}
      </>
    );
  else if (e.kind === "portal")
    body = (
      <>
        <Boxes m={trim} list={[
          ...[-1, 1].map((k): Solid => [k * (h - 0.04), 1.18, d / 2, 0.08, 2.34, d]),
          [0, 2.39, d / 2, h * 2, 0.1, d],
        ]} />
        <Boxes m={accent} along="x" cast={false} list={[[0, 2.33, d / 2, h * 2 - 0.16, 0.02, d - 0.04]]} />
        {light(2.314, d * 0.6, h * 1.4)}
      </>
    );
  else if (roof)
    body = (
      <group position-y={shelf / 1000}>
        <Roof model={roof} kit={kit} look={{ ...look, gable: look.trim, roof: { ...look.roof, soffit: look.accent } }} />
        <Boxes m={trim} along="facade" list={[-1, 1].flatMap((k): Solid[] => [
          [k * (h - 0.1), -0.3, 0.045, 0.09, 0.62, 0.09],
          [k * (h - 0.1), -0.04, d * 0.45, 0.09, 0.08, d * 0.9],
        ])} />
        {[-1, 1].map((k) => (
          <group key={k} position={[k * (h - 0.1), -0.3, 0.3]} rotation-x={Math.PI / 4}>
            <Boxes m={trim} list={[[0, 0, 0, 0.07, 0.07, 0.7]]} />
          </group>
        ))}
        {light(-0.008, d * 0.55, h)}
      </group>
    );
  else
    body = (
      <>
        <Boxes m={trim} list={[[0, 2.4, d / 2, h * 2, 0.16, d]]} />
        <Boxes m={accent} along="x" cast={false} list={[[0, 2.312, d / 2, h * 2 - 0.08, 0.02, d - 0.08]]} />
        {light(2.298, d * 0.6, h * 1.3)}
      </>
    );
  return (
    <group
      position={flat ? [e.center / 1000, 0, e.outside / 1000] : [e.outside / 1000, 0, e.center / 1000]}
      rotation-y={flat ? (e.normal > 0 ? 0 : Math.PI) : (e.normal * Math.PI) / 2}
    >
      {body}
    </group>
  );
}

/** Гараж в отделке дома. Место, размеры и ворота те же, что у прежнего вида. */
export function GarageFacade({ garage, site, look, roof: { type, rise }, high, kit, lamp, bright }: {
  garage: Rect;
  site: NonNullable<Plan["site"]>;
  look: Look;
  /** Конструкция, которую сейчас показывает дом. */
  roof: { type: RoofType; rise: number };
  high: "west" | "east";
  kit: Materials;
  lamp: number;
  bright: boolean;
}) {
  const w = garage.widthMm / 1000, d = garage.lengthMm / 1000;
  const H = 2.75,
    gate = w - 0.7,
    trim = finish(kit, look.trim),
    gateFinish = look.gate ?? look.door,
    base = look.scheme.base?.height ?? 0;
  const roof = useMemo(() => garageRoof(garage, site, type, rise, high), [garage, site, type, rise, high]);
  const edge = 0.1, low = base / 1000 - 0.04;
  return (
    <group>
      <Boxes m={finish(kit, look.ground ?? look.wall)} along="facade" list={[
        [-w / 2 + 0.1, H / 2, 0, 0.2, H, d - 0.4],
        [w / 2 - 0.1, H / 2, 0, 0.2, H, d - 0.4],
        [0, H / 2, -d / 2 + 0.1, w, H, 0.2],
        [0, H - 0.2, d / 2 - 0.1, gate, 0.4, 0.2],
        [-w / 2 + 0.175, H / 2, d / 2 - 0.1, 0.35, H, 0.2],
        [w / 2 - 0.175, H / 2, d / 2 - 0.1, 0.35, H, 0.2],
      ]} />
      <Boxes m={finish(kit, look.base)} along="facade" list={[
        ...[-1, 1].map((k): Solid => [k * (w / 2 + 0.015), low / 2, 0, 0.05, low, d + 0.08]),
        [0, low / 2, -d / 2 - 0.015, w - 0.02, low, 0.05],
      ]} />
      {/* Секционные ворота и обрамление проёма. */}
      <Boxes m={finish(kit, gateFinish)} along={gateFinish.material === "walnut" ? "x" : "facade"}
        list={Array.from({ length: 5 }, (_, i): Solid => [0, 0.235 + i * 0.466, d / 2 - 0.12, gate, 0.455, 0.05])} />
      <Boxes m={kit.get("dark")} list={[[0, H / 2 - 0.2, d / 2 - 0.16, gate, H - 0.4, 0.02]]} cast={false} />
      <Boxes m={trim} along="facade" list={[
        ...[-1, 1].map((k): Solid => [k * (gate / 2 + edge / 2), 1.175, d / 2 + 0.015, edge, 2.35, 0.03]),
        [0, 2.35 + edge / 2, d / 2 + 0.015, gate + edge * 2, edge, 0.03],
      ]} />
      <group position-y={H}>
        <Roof model={roof} kit={kit} look={look} base={H} />
      </group>
      <Glow kit={kit} on={lamp} list={[[0, 2.52, d / 2 + 0.05, 0.5, 0.05, 0.05]]} />
      {bright && <pointLight position={[0, 2.1, d / 2 + 0.8]} color="#ffb870" intensity={lamp * 4} distance={7} />}
    </group>
  );
}
