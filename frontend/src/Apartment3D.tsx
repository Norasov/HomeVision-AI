import { OrbitControls } from "@react-three/drei";
import { Canvas, useFrame, useThree } from "@react-three/fiber";
import {
  Bloom,
  BrightnessContrast,
  EffectComposer,
  HueSaturation,
  N8AO,
  ToneMapping,
} from "@react-three/postprocessing";
import { ToneMappingMode } from "postprocessing";
import {
  Suspense,
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from "react";
import * as T from "three";
import { notice } from "./api";
import { materialsReady } from "./world/materials";
import type { Capture } from "./AppearanceCompare";
import { capturePhoto, savePhoto } from "./world/photo";
import {
  blocked,
  bounds,
  inside,
  pieces,
  stairFrame,
  type Floor,
  type Plan,
  type Point,
} from "./geometry";
import {
  arrival,
  furnish,
  leafOf,
  occupied,
  outOf,
  stairsInside,
  swingOf,
  touches,
} from "./layout";
import type { Options } from "./Viewer";
import { choicesFor } from "./appearance";
import { Character } from "./world/Character";
import { Facade } from "./world/Facade";
import { HouseRoof } from "./world/Gable";
import { Roof as DesignedRoof } from "./world/Roof";
import type { RoofModel } from "./roof";
import { Cladding, FacadeFloor, Roof, Site, Slab } from "./world/House";
import { Interior } from "./world/Interior";
import { lampLevel, lights, sunVector, useBaked, type Baked } from "./world/light";
import { Materials } from "./world/materials";
import {
  NearSide,
  Opening,
  RoomShell,
  Walls,
} from "./world/Shell";
import { doorstep, entrance, frontDoor, parking, planting, terraceSet, withYard } from "./world/site";
import { Sky } from "./world/Sky";
import { Stairs, StairWell } from "./world/Stairs";
type Props = {
  capture?: Capture;
  roofModel?: RoofModel;
  o: Options;
  plan: Plan;
  move: (p: Point) => void;
  update: (v: Partial<Options>) => void;
};
/** Уровни графики: «Авто» выбирает один из них и меняет его по частоте кадров. */
const tiers = [
  { dpr: 0.8, shadow: 1024, ao: false, bloom: false, samples: 0, fine: false },
  { dpr: 1, shadow: 2048, ao: false, bloom: true, samples: 2, fine: false },
  { dpr: 1.5, shadow: 4096, ao: true, bloom: true, samples: 4, fine: true },
  { dpr: 2, shadow: 4096, ao: true, bloom: true, samples: 8, fine: true },
];
const ease = (t: number) => (t < 0.5 ? 4 * t ** 3 : 1 - (-2 * t + 2) ** 3 / 2);

/** Съёмка каждой комнаты из её середины: из этих снимков берутся отражения. */
function Reflections({
  kits,
  baked,
  doors,
}: {
  kits: Materials[];
  /** Открытая или закрытая дверь меняет отражения. */
  doors: unknown;
  baked: Baked | null;
}) {
  const { gl, scene } = useThree();
  const cubes = useMemo(
    () =>
      kits.map(
        () =>
          new T.WebGLCubeRenderTarget(256, { type: T.HalfFloatType }),
      ),
    [kits],
  );
  useEffect(
    () => () => {
      kits.forEach((k) => k.reflect(null));
      cubes.forEach((c) => c.dispose());
    },
    [kits, cubes],
  );
  const blur = useMemo(() => new T.PMREMGenerator(gl), [gl]),
    soft = useRef<T.WebGLRenderTarget[]>([]);
  useEffect(
    () => () => {
      soft.current.forEach((t) => t.dispose());
      soft.current = [];
      blur.dispose();
    },
    [blur, cubes],
  );
  const wait = useRef(0);
  useEffect(() => {
    wait.current = 3;
  }, [baked, kits, cubes]);
  useEffect(() => {
    wait.current = 60;
  }, [doors]);
  // Одна комната за кадр, чтобы съёмка не останавливала движение.
  useFrame(() => {
    if (!baked || wait.current === 0) return;
    if (wait.current > 1) {
      wait.current--;
      if (wait.current === 1) wait.current = -1;
      return;
    }
    const i = -wait.current - 1;
    if (i >= kits.length) {
      wait.current = 0;
      return;
    }
    const camera = new T.CubeCamera(0.05, 200, cubes[i]);
    camera.position.copy(kits[i].eye);
    camera.update(gl, scene);
    // Размытые копии снимка нужны матовым поверхностям.
    soft.current[i]?.dispose();
    soft.current[i] = blur.fromCubemap(cubes[i].texture);
    kits[i].reflect(soft.current[i].texture);
    wait.current--;
  });
  return null;
}
function World({
  capture,
  plan: given,
  roofModel,
  o,
  move,
  update,
  stick,
  ready,
}: Props & { stick: Point; ready: () => void }) {
  const { camera, gl, setDpr, size } = useThree();
  const walk = o.view === 2;
  const choice = o.appearance;
  const finish = choice && choicesFor(given, choice.styleId).find(a => a.variantId === choice.variantId)?.look;
  const roof = useMemo(() => o.roofType && { type: o.roofType, rise: o.rise ?? 500 }, [o.roofType, o.rise]);
  const roofBounds = roofModel?.bounds;
  /** Входную дверь уже открывали: у квартиры с этого момента есть двор. */
  const [opened, open] = useState(false);
  const plan = useMemo(
    () => (walk && opened && !given.site ? withYard(given) : given),
    [given, walk, opened],
  );
  const f = plan.floors[o.level],
    light = lights[o.light],
    parts = useMemo(() => pieces(f), [f]),
    b = useMemo(() => bounds(f.nodes), [f]),
    H = f.heightMm / 1000,
    site = plan.site,
    full = !walk && o.roof,
    // Высота подъёма: от пола до пола, вместе с перекрытием.
    rise = plan.floors[1]
      ? (plan.floors[1].elevationMm - plan.floors[0].elevationMm) / 1000
      : H;
  const layouts = useMemo(() => f.rooms.map((r) => furnish(f, r)), [f]),
    obstacles = useMemo(() => layouts.flatMap((a) => a.spots), [layouts]);
  const phone = size.width < 720;
  const [auto, setAuto] = useState(phone ? 1 : 2);
  const [shooting, shoot] = useState(false);
  // Снимок делается на лучших настройках, даже если просмотр идёт на низких.
  const tier = tiers[shooting ? (phone ? 2 : 3) : o.quality ? o.quality - 1 : auto];
  const kits = useMemo(
      () =>
        f.rooms.map((r) => {
          const c = bounds(r.contour);
          return new Materials(
            new T.Box3(
              new T.Vector3(c.x / 1000, 0, c.y / 1000),
              new T.Vector3((c.x + c.w) / 1000, H, (c.y + c.h) / 1000),
            ),
          );
        }),
      [f, H],
    ),
    // Облегчённые карты фасада: телефон в режиме «Авто», а также «Низкое» и «Среднее» качество.
    lite = o.quality ? o.quality < 3 : phone,
    outdoor = useMemo(() => new Materials(undefined, lite), [lite]);
  useEffect(() => () => kits.forEach((k) => k.dispose()), [kits]);
  useEffect(() => () => outdoor.dispose(), [outdoor]);
  const baked = useBaked(f, layouts, o.light, !walk, o.quality ? tier.fine : !phone);
  useEffect(() => {
    if (baked) ready();
  }, [baked, ready]);

  const physics = useRef<{
    dispose: () => void;
    blocked: (p: Point) => boolean;
  } | null>(null);
  useEffect(() => {
    if (!walk) return;
    let cancelled = false;
    import("./physics")
      .then((m) => m.furnitureWorld(obstacles))
      .then((w) => {
        if (cancelled) w.dispose();
        else physics.current = w;
      })
      .catch(() => notice("Включена упрощённая проверка столкновений"));
    return () => {
      cancelled = true;
      physics.current?.dispose();
      physics.current = null;
    };
  }, [walk, obstacles]);
  // Наружные двери закрыты, межкомнатные открыты. Входная остаётся открытой, если человек уже выходил.
  const entry = useMemo(
    () => (o.level ? undefined : frontDoor(plan)),
    [plan, o.level],
  );
  const outer = useCallback(
    () =>
      new Set(
        parts
          .filter((p) => p.kind === "door" && p.external && !(opened && p.id === entry?.id))
          .map((p) => p.id),
      ),
    [parts],
  );
  const [closed, doors] = useState(outer);
  useEffect(() => doors(outer), [outer]);
  /** Человек вышел на участок. */
  const [street, goOut] = useState(false);

  /** Сколько кадров ещё пересчитывать тени. Пока ничего не движется, они не меняются. */
  const shadows = useRef(0),
    seen = useRef("");
  useEffect(() => {
    shadows.current = 90;
  }, [f, o, closed, baked, tier, size]);
  useEffect(() => {
    gl.shadowMap.autoUpdate = false;
    return () => {
      gl.shadowMap.autoUpdate = true;
    };
  }, [gl]);

  const player = useRef<T.Group>(null),
    speed = useRef(0),
    velocity = useRef({ x: 0, y: 0 }),
    heading = useRef(0),
    follow = useRef(0),
    height = useRef(0),
    keys = useRef(new Set<string>()),
    look = useRef({ yaw: 0, pitch: 0 }),
    p = useRef({ x: 0, y: 0 }),
    onStairs = useRef(false),
    sent = useRef(0);
  const stairs = useMemo(
    () => f.stairs.map((s) => stairFrame(s, plan.floors[0])),
    [f, plan],
  );
  const mid = useMemo(
    () => ({ x: b.x + b.w / 2, y: b.y + b.h / 2 }),
    [b],
  );
  const ox = -(site?.houseOffset.x || 0),
    oz = -(site?.houseOffset.y || 0),
    ground = -f.elevationMm / 1000;
  const car = useMemo(() => parking(plan), [plan]);
  /** Открытые створки: тонкие препятствия рядом с проёмами. */
  const leaves = useMemo(
    () =>
      parts
        .filter((d) => d.kind === "door" && !closed.has(d.id))
        .map((d) => leafOf(d, swingOf(d, f, obstacles, outOf(d, mid)))),
    [parts, closed, f, obstacles, mid],
  );

  // Камера макета: направление съёмки и расстояние, при котором всё помещается в кадр.
  const series = capture?.series;
  const framing = series?.bounds ?? roofBounds;
  const angle = series?.angle ?? 0;
  const pose = useMemo(() => {
    const lens = 32,
      aspect = size.width / Math.max(1, size.height),
      half = (lens * Math.PI) / 360,
      narrow = Math.min(half, Math.atan(Math.tan(half) * aspect));
    // Дом показываем со стороны входа, квартиру — со стороны, где больше окон.
    const door = entrance(plan),
      windows = pieces(f).filter((v) => v.kind === "window");
    let side = door ? Math.atan2(door.dx, door.dy) : 0;
    if (!door) {
      const count = [0, 1, 2, 3].map(
        (i) =>
          windows.filter(
            (v) => v.horizontal === (i % 2 === 0) && outOf(v, mid) === (i < 2 ? 1 : -1),
          ).length,
      );
      side = (count.indexOf(Math.max(...count)) * Math.PI) / 2;
    }
    // Снимаем с того угла, который не закрывает гараж.
    const garage = site?.objects.find((s) => /garage|canopy/i.test(s.type));
    const across =
      garage && door
        ? (garage.x + garage.widthMm / 2 - door.x) * door.dy -
          (garage.y + garage.lengthMm / 2 - door.y) * door.dx
        : -1;
    const span = Math.hypot(b.w, b.h) / 1000;
    const turn = full ? side - Math.sign(across) * 0.62 + angle * Math.PI / 2 : 0.58,
      tilt = full ? 0.17 : 0.78,
      radius = full && site ? span * (garage ? 1 : 0.8) * (phone ? 1.15 : 1) : span * (phone ? 0.59 : 0.51);
    // С гаражом кадр сдвигается к нему, чтобы машина тоже была видна.
    const shift = full && garage ? 0.36 : 0;
    const target = new T.Vector3(
      T.MathUtils.lerp(mid.x, ox + (garage?.x ?? 0) + (garage?.widthMm ?? 0) / 2, shift) / 1000,
      full ? (f.elevationMm ? ground : 0) + plan.floors.length * 0.55 : 0.2,
      T.MathUtils.lerp(mid.y, oz + (garage?.y ?? 0) + (garage?.lengthMm ?? 0) / 2, shift) / 1000,
    );
    // Сфера вокруг дома с учётом сдвига кадра к гаражу и крайних точек кровли.
    let fit = radius;
    if (full && framing) {
      const r = framing;
      target.y = ground + r.top / 2000;
      const dx = Math.max(target.x - r.west / 1000, r.east / 1000 - target.x);
      const dz = Math.max(target.z - r.north / 1000, r.south / 1000 - target.z);
      fit = Math.max(fit, Math.hypot(dx, dz, r.top / 2000) * 1.1);
    }
    const distance = fit / Math.sin(narrow);
    return {
      lens,
      target,
      position: new T.Vector3(
        Math.sin(turn) * Math.cos(tilt),
        Math.sin(tilt),
        Math.cos(turn) * Math.cos(tilt),
      )
        .multiplyScalar(distance)
        .add(target),
      distance,
    };
  }, [b, mid, full, site, plan, f, ground, size, phone, ox, oz, framing, angle]);
  const flight = useRef<{
    t: number;
    from: T.Vector3;
    turn: T.Quaternion;
    lens: number;
  } | null>(null);
  const [flying, fly] = useState(false);
  const mounted = useRef(false);
  /** Начинает плавный перелёт камеры из текущего положения. */
  const depart = useCallback(() => {
    const quick = matchMedia("(prefers-reduced-motion: reduce)").matches,
      lens = (camera as T.PerspectiveCamera).fov;
    if (!mounted.current && !quick && o.fly) {
      // Первый показ: взгляд сверху, как на 2D-плане.
      camera.position.set(mid.x / 1000, pose.distance * 1.05, mid.y / 1000 + 0.01);
      camera.lookAt(mid.x / 1000, 0, mid.y / 1000);
    } else if (!mounted.current || quick) {
      mounted.current = true;
      flight.current = null;
      fly(false);
      return;
    }
    mounted.current = true;
    flight.current = {
      t: 0,
      from: camera.position.clone(),
      turn: camera.quaternion.clone(),
      lens: o.fly ? 32 : lens,
    };
    fly(true);
  }, [camera, mid, pose, o.fly]);
  const saved = useRef<T.PerspectiveCamera | null>(null);
  const spawnKey = useRef<unknown>(null);
  useEffect(() => {
    if (!walk) {
      if (series || saved.current) {
        flight.current = null;
        fly(false);
        const lens = camera as T.PerspectiveCamera;
        if (series) {
          saved.current ??= lens.clone();
          lens.position.copy(pose.position);
          lens.lookAt(pose.target);
          lens.fov = pose.lens;
        } else if (saved.current) {
          lens.position.copy(saved.current.position);
          lens.quaternion.copy(saved.current.quaternion);
          lens.fov = saved.current.fov;
          saved.current = null;
        }
        lens.updateProjectionMatrix();
        return;
      }
      depart();
      if (!flight.current) {
        camera.position.copy(pose.position);
        camera.lookAt(pose.target);
        (camera as T.PerspectiveCamera).fov = pose.lens;
        camera.updateProjectionMatrix();
      }
      return;
    }
    if (onStairs.current) {
      onStairs.current = false;
      return;
    }
    const key = o.spawn || f;
    if (spawnKey.current === key && mounted.current) return;
    spawnKey.current = key;
    follow.current = 0;
    velocity.current = { x: 0, y: 0 };
    const inner =
      entry &&
      [
        { x: entry.x, y: entry.y - 750 },
        { x: entry.x, y: entry.y + 750 },
        { x: entry.x - 750, y: entry.y },
        { x: entry.x + 750, y: entry.y },
      ].find((v) => f.rooms.some((r) => inside(v, r.contour)));
    p.current = { ...(o.spawn || inner || f.rooms[0].anchor) };
    look.current = { yaw: 0, pitch: -0.1 };
    const room = f.rooms.find((r) => inside(p.current, r.contour));
    if (room) {
      const a = layouts[f.rooms.indexOf(room)],
        frame =
          stairsInside(f, room) &&
          stairs.find((s) => s.sample(room.anchor, o.level));
      if (frame) {
        const at = frame.start(o.level);
        p.current = at.p;
        look.current = { yaw: at.yaw, pitch: -0.1 };
      } else if (
        o.spawn &&
        o.spawn.x === room.anchor.x &&
        o.spawn.y === room.anchor.y
      ) {
        // Ищем точку, откуда комната видна лучше всего: подальше от главной стены
        // и так, чтобы шкаф или открытая дверь не закрывали обзор.
        const cos = Math.cos(a.angle),
          sin = Math.sin(a.angle),
          // В туалете тесно: взгляд идёт прямо на унитаз и раковину, а не на главную стену.
          close = /toilet/i.test(room.type) && a.spots.length > 0,
          middle = (k: "x" | "y") => a.spots.reduce((n, s) => n + s[k], 0) / a.spots.length,
          aim = close
            ? { x: middle("x"), y: middle("y") }
            : { x: a.cx - sin * a.d * 120, y: a.cz - cos * a.d * 120 };
        const tall = [...a.spots.filter((s) => s.h > 1.2), ...leaves];
        let best = p.current,
          most = -1e6;
        for (const i of [-0.4, -0.3, -0.15, 0, 0.15, 0.3, 0.4])
          for (const j of [0.05, 0.2, 0.3, 0.36, 0.42]) {
            const dx = a.w * 1000 * i,
              dz = a.d * 1000 * j;
            const v = arrival(f, room, obstacles, {
              x: a.cx + dx * cos + dz * sin,
              y: a.cz + dz * cos - dx * sin,
            });
            let score = Math.min(4500, Math.hypot(v.x - aim.x, v.y - aim.y));
            for (const s of tall)
              for (const t of [0, 0.15, 0.3, 0.5, 0.7])
                if (
                  Math.abs(v.x + (aim.x - v.x) * t - s.x) < s.w / 2 + 330 &&
                  Math.abs(v.y + (aim.y - v.y) * t - s.y) < s.d / 2 + 330
                )
                  score -= 900;
            if (score > most) {
              most = score;
              best = v;
            }
          }
        p.current = best;
        look.current = {
          yaw: Math.atan2(best.x - aim.x, best.y - aim.y),
          // В маленькой комнате взгляд опускается, иначе видна одна стена.
          pitch: close ? -0.6 : room.areaMm2 < 9e6 ? -0.34 : -0.12,
        };
        // В прихожей главной стены нет: взгляд идёт туда, где дальше всего видно.
        if (/hall|corridor/i.test(room.type)) {
          most = 0;
          for (let i = 0; i < 24; i++) {
            const yaw = (i * Math.PI) / 12;
            let depth = 0;
            for (const side of [-0.45, 0, 0.45])
              for (let d = 200; d < 7000; d += 200) {
                const x = best.x - Math.sin(yaw + side) * d,
                  y = best.y - Math.cos(yaw + side) * d;
                if (!inside({ x, y }, room.contour)) break;
                depth += side ? 1 : 1.5;
              }
            if (depth > most) {
              most = depth;
              look.current.yaw = yaw;
            }
          }
        }
      } else {
        p.current = arrival(f, room, obstacles, p.current);
        if (inner && entry && (!o.spawn || Math.hypot(o.spawn.x - entry.x, o.spawn.y - entry.y) < 1000))
          look.current.yaw = Math.atan2(entry.x - inner.x, entry.y - inner.y);
      }
    } else if (entry)
      // На улице человек стоит спиной к дому.
      look.current.yaw = Math.atan2(entry.x - p.current.x, entry.y - p.current.y);
    heading.current = look.current.yaw + Math.PI;
    move({ ...p.current });
    depart();
  }, [f, walk, o.spawn, pose, o.cameraReset]);

  useEffect(() => {
    let dragging = false;
    const canvas = gl.domElement;
    canvas.style.touchAction = "none";
    function down(e: KeyboardEvent) {
      if (!walk) return;
      if (e.code === "Escape") return keys.current.clear();
      keys.current.add(e.code);
      if (e.code !== "KeyE" || e.repeat) return;
      const distance = (b: Point) =>
        Math.hypot(p.current.x - b.x, p.current.y - b.y);
      const door = parts
        .filter((b) => b.kind === "door" && distance(b) < 1700)
        .sort((x, y) => distance(x) - distance(y))[0];
      if (!door) return notice("Подойдите ближе к двери");
      if (distance(door) < 350) return notice("Отойдите от проёма");
      if (door.external) open(true);
      doors((prev) => {
        const s = new Set(prev);
        if (!s.delete(door.id)) s.add(door.id);
        return s;
      });
    }
    const up = (e: KeyboardEvent) => keys.current.delete(e.code);
    function reset() {
      dragging = false;
      keys.current.clear();
    }
    function drag(e: PointerEvent) {
      if (!walk || !dragging) return;
      look.current.yaw -= e.movementX * 0.005;
      look.current.pitch = T.MathUtils.clamp(
        look.current.pitch - e.movementY * 0.004,
        -1.2,
        1.1,
      );
    }
    function press(e: PointerEvent) {
      if (!walk) return;
      dragging = true;
      // Курсор не прячется, чтобы кнопки оставались доступны. Поворот не обрывается, если мышь уйдёт с холста.
      canvas.setPointerCapture(e.pointerId);
      canvas.style.cursor = "grabbing";
    }
    const release = () => {
      dragging = false;
      canvas.style.cursor = walk ? "grab" : "";
    };
    release();
    window.addEventListener("keydown", down);
    window.addEventListener("keyup", up);
    window.addEventListener("blur", reset);
    canvas.addEventListener("pointerdown", press);
    canvas.addEventListener("lostpointercapture", release);
    canvas.addEventListener("pointermove", drag);
    return () => {
      window.removeEventListener("keydown", down);
      window.removeEventListener("keyup", up);
      window.removeEventListener("blur", reset);
      canvas.removeEventListener("pointerdown", press);
      canvas.removeEventListener("lostpointercapture", release);
      canvas.removeEventListener("pointermove", drag);
      reset();
    };
  }, [walk, parts, gl, site]);

  // Кнопка «На улицу» и «Домой»: переносит через входную дверь и оставляет её открытой.
  useEffect(() => {
    function pass() {
      const places = doorstep(given.site ? given : withYard(given)),
        door = frontDoor(given);
      if (!places || !door) return notice("В этом плане нет входной двери");
      open(true);
      doors((prev) => new Set([...prev].filter((id) => id !== door.id)));
      update({ level: 0, spawn: street ? places.inside : places.outside });
    }
    window.addEventListener("street", pass);
    return () => window.removeEventListener("street", pass);
  }, [given, street, update]);
  const trunks = useMemo(() => planting(plan).trees, [plan]),
    seats = useMemo(() => terraceSet(plan), [plan]);

  function valid(v: Point, probe = false) {
    if (!probe && (physics.current?.blocked(v) ?? occupied(v, obstacles)))
      return false;
    if (stairs.some((s) => s.sample(v, o.level)?.forbidden)) return false;
    // Кто уже стоит у створки, может отойти, поэтому своё место не проверяется.
    if (leaves.some((s) => touches(v, s) && !touches(p.current, s))) return false;
    const street = site && !o.level;
    if (street) {
      const gap = probe ? 60 : 200;
      if (
        site.objects.some(
          (s) =>
            /garage|pool/i.test(s.type) &&
            v.x > ox + s.x - gap &&
            v.x < ox + s.x + s.widthMm + gap &&
            v.y > oz + s.y - gap &&
            v.y < oz + s.y + s.lengthMm + gap,
        )
      )
        return false;
      if (
        car &&
        Math.abs(v.x - ox - car.x) < (car.across ? 2190 : 1020) + gap &&
        Math.abs(v.y - oz - car.y) < (car.across ? 1020 : 2190) + gap
      )
        return false;
      if (
        v.x < ox + 250 ||
        v.y < oz + 250 ||
        v.x > ox + site.widthMm - 250 ||
        // За участком начинается тротуар и дорога: по ним тоже можно пройти.
        v.y > oz + site.lengthMm + 7300
      )
        return false;
      if (
        !probe &&
        seats.some(
          (s) =>
            Math.abs(v.x - ox - s.x) < s.w / 2 + gap &&
            Math.abs(v.y - oz - s.y) < s.h / 2 + gap,
        )
      )
        return false;
      if (trunks.some((t) => Math.hypot(v.x - ox - t.x, v.y - oz - t.y) < 200 + gap))
        return false;
    } else if (v.x < b.x || v.x > b.x + b.w || v.y < b.y || v.y > b.y + b.h)
      return false;
    return !blocked(v, parts, closed, probe ? 130 : 205);
  }

  const meter = useRef({ n: 0, t: 0 });
  const goal = useMemo(
    () => ({
      position: new T.Vector3(),
      turn: new T.Quaternion(),
      euler: new T.Euler(0, 0, 0, "YXZ"),
      eye: new T.PerspectiveCamera(),
    }),
    [],
  );
  // Снимаем уже отрисованный кадр после обновления теней и загрузки карт.
  const pending = useRef({ series, frames: 0 });
  useFrame(() => {
    const data = gl.domElement.dataset;
    const changed = (name: string, value: string) => { if (data[name] !== value) data[name] = value; };
    changed("quality", String(tiers.indexOf(tier) + 1));
    changed("geometries", String(gl.info.memory.geometries));
    changed("textures", String(gl.info.memory.textures));
    changed("loaded", String(materialsReady()));
    changed("variant", o.appearance?.variantId ?? "");
    changed("frame", String(flying ? "moving" : "ready"));
    if (!capture || !series) return;
    if (pending.current.series !== series) pending.current = {series, frames:0};
    if (!materialsReady() || flying) return;
    if (++pending.current.frames !== 5) return;
    capturePhoto(gl.domElement).then(blob=>{
      const reader = new FileReader();
      reader.onload = () => capture.finish(String(reader.result));
      reader.onerror = () => capture.finish();
      reader.readAsDataURL(blob);
    }).catch(()=>capture.finish());
  });
  useFrame(({ clock }, delta) => {
    const dt = Math.min(delta, 0.05),
      lens = camera as T.PerspectiveCamera;
    // Автоматическое качество: ступень вниз, если кадров мало. При экономии батареи
    // браузер сам держит 30 кадров, поэтому порог заметно ниже.
    const q = meter.current;
    q.n++;
    q.t += delta;
    if (q.t > 2.5) {
      if (!series && !shooting && !o.quality && !flying && baked?.done && q.n / q.t < 24 && auto > 0)
        setAuto(auto - 1);
      q.n = q.t = 0;
    }
    // Камера обошла угол: другая стена скрыта, значит, и тень другая.
    const corner = `${camera.position.x > mid.x / 1000}${camera.position.z > mid.y / 1000}`;
    if (!walk && corner !== seen.current) {
      seen.current = corner;
      shadows.current = Math.max(shadows.current, 3);
    }
    if (shadows.current > 0 || (o.person && speed.current > 0.05)) {
      shadows.current--;
      gl.shadowMap.needsUpdate = true;
    }

    let target = pose.position,
      turn = goal.turn,
      fov = pose.lens,
      outside = 0;
    if (walk) {
      const k = (s: string) => Number(keys.current.has(s)),
        { yaw, pitch } = look.current,
        a = p.current;
      let x = k("KeyD") + k("ArrowRight") - k("KeyA") - k("ArrowLeft") + stick.x,
        z = k("KeyS") + k("ArrowDown") - k("KeyW") - k("ArrowUp") + stick.y;
      const push = Math.hypot(x, z);
      if (push > 1) {
        x /= push;
        z /= push;
      }
      const run = k("ShiftLeft") || k("ShiftRight") || push > 1.25 ? 3.3 : 1.55;
      const wish = {
        x: (Math.cos(yaw) * x + Math.sin(yaw) * z) * run,
        y: (-Math.sin(yaw) * x + Math.cos(yaw) * z) * run,
      };
      // Разгон мягче торможения: шаг начинается плавно, а останавливается точно.
      const v = velocity.current,
        rate = push > 0.05 ? 7 : 11;
      v.x = T.MathUtils.damp(v.x, wish.x, rate, dt);
      v.y = T.MathUtils.damp(v.y, wish.y, rate, dt);
      const lastX = a.x,
        lastY = a.y;
      if (!flight.current) {
        // Длинный шаг делится на короткие, чтобы на бегу не проскочить стену.
        const n = Math.ceil((Math.hypot(v.x, v.y) * dt) / 0.06);
        for (let i = 0; i < n; i++) {
          const nx = a.x + (v.x * dt * 1000) / n,
            ny = a.y + (v.y * dt * 1000) / n;
          if (valid({ x: nx, y: a.y })) a.x = nx;
          else v.x = 0;
          if (valid({ x: a.x, y: ny })) a.y = ny;
          else v.y = 0;
        }
      }
      const real = Math.hypot(a.x - lastX, a.y - lastY) / 1000 / Math.max(dt, 0.001);
      speed.current = T.MathUtils.damp(speed.current, real, 14, dt);
      if (
        clock.elapsedTime - sent.current > 0.12 &&
        (lastX !== a.x || lastY !== a.y)
      ) {
        move({ ...a });
        sent.current = clock.elapsedTime;
      }
      const here = f.rooms.some((r) => inside(a, r.contour)) || !site;
      outside = here ? 0 : 1;
      if (street === here) goOut(!here);
      let lift = 0;
      const within =
        a.x > b.x - 200 && a.x < b.x + b.w + 200 && a.y > b.y - 200 && a.y < b.y + b.h + 200;
      if (site && !o.level && !within) lift = -0.16;
      for (const s of stairs) {
        const t = s.sample(a, o.level);
        if (!t) continue;
        lift = t.offset * rise;
        if (t.level !== o.level && plan.floors[t.level] && !onStairs.current) {
          onStairs.current = true;
          // Высота та же, но отсчитывается уже от другого этажа.
          height.current += (plan.floors[o.level].elevationMm - plan.floors[t.level].elevationMm) / 1000;
          update({ level: t.level, spawn: { ...a } });
        }
      }
      height.current = T.MathUtils.damp(height.current, lift, 12, dt);
      const back = { x: Math.sin(yaw), z: Math.cos(yaw) };
      let distance = 0;
      if (o.person)
        for (let i = 0.1; i < 2.7; i += 0.06) {
          if (!valid({ x: a.x + back.x * i * 1000, y: a.y + back.z * i * 1000 }, true)) break;
          distance = i;
        }
      // К стене камера приближается сразу, а отходит плавно.
      follow.current = Math.min(distance, T.MathUtils.damp(follow.current, distance, 5, dt));
      if (speed.current > 0.15) {
        const to = Math.atan2(v.x, v.y);
        const diff = Math.atan2(Math.sin(to - heading.current), Math.cos(to - heading.current));
        heading.current += diff * (1 - Math.exp(-9 * dt));
      }
      if (player.current) {
        player.current.visible = !!o.person && follow.current > 0.55;
        player.current.position.set(a.x / 1000, height.current, a.y / 1000);
        player.current.rotation.y = heading.current;
      }
      const up = Math.min(H - 0.25, 1.62 + follow.current * 0.12);
      goal.position.set(
        a.x / 1000 + back.x * follow.current,
        height.current + up,
        a.y / 1000 + back.z * follow.current,
      );
      goal.euler.set(pitch - follow.current * 0.05, yaw, 0);
      goal.turn.setFromEuler(goal.euler);
      target = goal.position;
      fov = phone && size.height > size.width ? 74 : 60;
    } else {
      if (player.current) player.current.visible = false;
      goal.eye.position.copy(pose.position);
      goal.eye.lookAt(pose.target);
      turn = goal.eye.quaternion;
    }
    const trip = flight.current;
    if (trip) {
      trip.t = Math.min(1, trip.t + dt / (walk ? 1.4 : 0.9));
      const k = ease(trip.t);
      camera.position.lerpVectors(trip.from, target, k);
      camera.quaternion.slerpQuaternions(trip.turn, turn, k);
      lens.fov = T.MathUtils.lerp(trip.lens, fov, k);
      lens.updateProjectionMatrix();
      if (trip.t === 1) {
        flight.current = null;
        fly(false);
      }
    } else if (walk) {
      camera.position.copy(target);
      camera.quaternion.copy(turn);
      if (lens.fov !== fov) {
        lens.fov = fov;
        lens.updateProjectionMatrix();
      }
    }
    // Выдержка подстраивается под комнату, как глаз: в тёмной прихожей она больше.
    const levels = baked?.floor === f ? baked.levels : [];
    let exposure = light.exposure * (site ? 1 : 1.5);
    if (!full && !outside && levels.length) {
      const at = f.rooms.findIndex((r) => inside(p.current, r.contour));
      const level =
        walk && at >= 0
          ? levels[at]
          : levels.reduce((a, v) => a + v, 0) / levels.length;
      // Предел нужен для совсем тёмных комнат: иначе шум и отражения станут белыми.
      exposure = Math.min(5, (light.key[walk ? 0 : 1] * Math.PI) / (0.72 * level));
    }
    gl.toneMappingExposure = series ? exposure : T.MathUtils.damp(gl.toneMappingExposure, exposure, 3, dt);
  }, -1);

  useEffect(() => {
    let live = true,
      busy = false;
    async function photo() {
      if (busy) return;
      busy = true;
      notice("Готовим снимок");
      shoot(true);
      // Новому размеру, теням и сглаживанию нужно несколько кадров.
      for (let i = 0; i < 12 && live; i++)
        await new Promise(requestAnimationFrame);
      if (!live) return;
      try {
        const start = performance.now();
        while (!materialsReady() && live && performance.now()-start<20000) await new Promise(requestAnimationFrame);
        if (!live || !materialsReady()) throw new Error();
        await savePhoto(gl.domElement);
      } catch {
        notice("Снимок недоступен. Дождитесь загрузки материалов и повторите.");
      } finally {
        if (live) shoot(false);
        busy = false;
      }
    }
    window.addEventListener("photo", photo);
    return () => {
      live = false;
      window.removeEventListener("photo", photo);
    };
  }, [gl]);
  useEffect(() => {
    // Снимок — 4K на компьютере и не больше трёхкратного размера на телефоне.
    setDpr(
      shooting
        ? Math.min(3, 3840 / Math.max(size.width, size.height))
        : Math.min(window.devicePixelRatio, tier.dpr),
    );
  }, [tier, setDpr, shooting, size]);

  // Солнце: карта теней охватывает только дом и ближний участок.
  const sun = useMemo(() => {
    const l = new T.DirectionalLight(new T.Color(...light.power), 1);
    const r = roofBounds;
    const reach = r ? Math.hypot(
      Math.max(mid.x - r.west, r.east - mid.x),
      Math.max(mid.y - r.north, r.south - mid.y),
      Math.max(r.top - f.elevationMm, f.elevationMm),
    ) / 1000 : 0;
    const span = Math.max(Math.hypot(b.w, b.h) / 2000 + (site ? 5.5 : 5), reach + 1);
    l.position
      .copy(sunVector(light))
      .multiplyScalar(40)
      .add(new T.Vector3(mid.x / 1000, 0, mid.y / 1000));
    l.target.position.set(mid.x / 1000, 0, mid.y / 1000);
    l.castShadow = true;
    l.shadow.mapSize.setScalar(tier.shadow);
    Object.assign(l.shadow.camera, {
      left: -span,
      right: span,
      top: span,
      bottom: -span,
      near: 5,
      far: 80,
    });
    l.shadow.bias = -0.0004;
    l.shadow.normalBias = 0.02;
    l.shadow.radius = o.light === 1 ? 2 : 3.2;
    return l;
  }, [light, b, mid, site, tier.shadow, o.light, roofBounds, f.elevationMm]);
  useEffect(() => () => sun.dispose(), [sun]);

  const lamp = light.lamps;
  return (
    <>
      <Sky mode={o.light} view={site ? "sky" : walk ? "city" : "studio"} />
      <primitive object={sun} />
      <primitive object={sun.target} />
      {baked && <primitive object={baked.probes} />}
      <Reflections kits={kits} baked={baked} doors={closed} />
      {!walk && (
        <OrbitControls
          key={`${full}-${o.cameraReset}`}
          enabled={!flying && !series}
          target={pose.target}
          maxPolarAngle={site ? 1.5 : 1.42}
          minDistance={3}
          maxDistance={pose.distance * 2.2}
          enableDamping
          dampingFactor={0.07}
          rotateSpeed={0.6}
          zoomSpeed={0.7}
        />
      )}
      <group ref={player} visible={false}>
        <Suspense fallback={null}>
          {o.person > 0 && <Character speed={speed} kit={street ? outdoor : kits[0]} />}
        </Suspense>
      </group>
      {!full && (
        <>
          {f.rooms.map((r, i) => (
            <RoomShell key={r.id} r={r} f={f} kit={kits[i]} map={baked?.floor === f ? baked.maps[i] : undefined} ceiling={walk} />
          ))}
          <Walls f={f} kit={outdoor} cut={!walk && o.cut} cap={!walk} mid={mid} bare={!!finish} />
          {parts
            .filter((v) => v.kind !== "wall")
            .map((v) => {
              const at = f.rooms.findIndex((r) =>
                [-1, 1].some((k) =>
                  inside(
                    v.horizontal
                      ? { x: v.x, y: v.y + k * (v.d / 2 + 100) }
                      : { x: v.x + k * (v.w / 2 + 100), y: v.y },
                    r.contour,
                  ),
                ),
              );
              return (
                <NearSide
                  key={v.id}
                  side={v.external ? (v.horizontal ? "y" + v.y : "x" + v.x) : "inner"}
                  cut={!walk && o.cut}
                  mid={mid}
                >
                  <Opening
                    p={v}
                    f={f}
                    kit={kits[Math.max(0, at)]}
                    closed={closed.has(v.id)}
                    spots={obstacles}
                    mid={mid}
                    curtains
                    glow={light.power[0] * 0.035 + lamp * 0.05}
                    look={v.external ? finish : undefined}
                    outdoor={outdoor}
                  />
                </NearSide>
              );
            })}
          <Suspense fallback={null}>
            {f.rooms.map((r, i) => (
              <Interior key={r.id} a={layouts[i]} r={r} f={f} kit={kits[i]} lamp={lampLevel(f, r, light)} seed={i + 1} open={!walk} />
            ))}
          </Suspense>
          {stairs.map((s, i) => (
            <Stairs key={i} frame={s} height={rise} level={o.level} kit={kits[0]} />
          ))}
          {walk && stairs.length > 0 && (
            <StairWell
              plan={plan}
              level={o.level}
              kit={kits[Math.max(0, f.rooms.findIndex((r) => stairsInside(f, r)))]}
              light={
                (baked?.floor === f &&
                  baked.levels[f.rooms.findIndex((r) => stairsInside(f, r))]) ||
                0.8
              }
            />
          )}
          {walk && <Lid b={b} y={H} />}
          {!site && <Base b={b} kit={outdoor} />}
        </>
      )}
      {site && (
        <group position-y={ground}>
          {plan.floors.map((v, i) =>
            full || i < o.level || (walk && i > o.level) ? (
              <group key={v.number} position-y={v.elevationMm / 1000}>
                <FacadeFloor f={v} kit={outdoor} lamp={lamp} look={finish} slab={
                    plan.floors[i + 1]
                      ? (plan.floors[i + 1].elevationMm - v.elevationMm - v.heightMm) / 1000
                      : 0
                  }
                  hollow={walk}
                />
              </group>
            ) : null,
          )}
          {walk && plan.floors[o.level + 1] && (
            <group position-y={f.elevationMm / 1000}>
              <Slab f={f} kit={outdoor} slab={rise - H} bare={!!finish} />
            </group>
          )}
          {(full || walk) && (
            <group position-y={plan.floors[plan.floors.length - 1].elevationMm / 1000}>
              {roofModel ? (
                <group position-y={plan.floors.at(-1)!.heightMm / 1000}>
                  <DesignedRoof model={roofModel} kit={outdoor} look={finish}
                    base={(plan.floors.at(-1)!.elevationMm + plan.floors.at(-1)!.heightMm) / 1000} />
                </group>
              ) : given.site ? (
                <HouseRoof plan={plan} kit={outdoor} lamp={lamp} />
              ) : (
                <Roof f={plan.floors[plan.floors.length - 1]} kit={outdoor} />
              )}
            </group>
          )}
          <Suspense fallback={null}>
            {finish ? (
              <Facade plan={plan} look={finish} roof={roofModel} level={full || walk ? plan.floors.length - 1 : o.level}
                kit={outdoor} lamp={lamp} cut={!full && !walk && o.cut} bright={tier.bloom} />
            ) : (
              <Cladding plan={plan} level={full || walk ? plan.floors.length - 1 : o.level} kit={outdoor} lamp={lamp} />
            )}
          </Suspense>
          <group position={[ox / 1000, 0, oz / 1000]}>
            <Suspense fallback={null}>
              <Site plan={plan} kit={outdoor} mode={o.light} walk={walk} look={finish} roof={roof} bright={tier.bloom} />
            </Suspense>
          </group>
        </group>
      )}
      {!site && full && (
        <>
          <FacadeFloor f={f} kit={outdoor} lamp={lamp} slab={0} />
          <Roof f={f} kit={outdoor} />
          <Base b={b} kit={outdoor} />
        </>
      )}
      {!site && !walk && <Table y={-0.32} mid={mid} />}
      {tier.bloom && (
        <EffectComposer multisampling={tier.samples} enableNormalPass={false}>
          <>
            {tier.ao && (
              <N8AO
                halfRes={tier.samples < 8}
                quality="medium"
                aoRadius={0.42}
                distanceFalloff={0.5}
                intensity={full ? 1.3 : 1.7}
                color="#1d120a"
              />
            )}
          </>
          <Bloom intensity={0.32} luminanceThreshold={2.2} luminanceSmoothing={0.6} mipmapBlur radius={0.72} />
          <ToneMapping mode={ToneMappingMode.AGX} />
          <HueSaturation saturation={0.16} />
          <BrightnessContrast brightness={0} contrast={0.14} />
        </EffectComposer>
      )}
    </>
  );
}
/** Невидимая крышка: не пускает солнце в комнаты сверху, пока человек идёт внутри. */
function Lid({ b, y }: { b: ReturnType<typeof bounds>; y: number }) {
  return (
    <mesh userData={{ helper: true }} position={[(b.x + b.w / 2) / 1000, y + 0.15, (b.y + b.h / 2) / 1000]} castShadow>
      <boxGeometry args={[b.w / 1000 + 0.3, 0.3, b.h / 1000 + 0.3]} />
      <meshBasicMaterial colorWrite={false} depthWrite={false} shadowSide={T.DoubleSide} />
    </mesh>
  );
}
/** Подставка макета: плита перекрытия и деревянный кант. */
function Base({ b, kit }: { b: ReturnType<typeof bounds>; kit: Materials }) {
  const x = (b.x + b.w / 2) / 1000,
    z = (b.y + b.h / 2) / 1000,
    w = b.w / 1000 + 0.3,
    d = b.h / 1000 + 0.3;
  return (
    <group position={[x, 0, z]}>
      <mesh position-y={-0.07} receiveShadow material={kit.get("asphalt", { color: "#cfc6b9" })}>
        <boxGeometry args={[w, 0.13, d]} />
      </mesh>
      <mesh position-y={-0.23} receiveShadow castShadow material={kit.get("walnut")}>
        <boxGeometry args={[w + 0.5, 0.18, d + 0.5]} />
      </mesh>
    </group>
  );
}
/** Стол под макетом виден только по тени. */
function Table({ y, mid }: { y: number; mid: Point }) {
  return (
    <mesh rotation-x={-Math.PI / 2} position={[mid.x / 1000, y, mid.y / 1000]} receiveShadow>
      <planeGeometry args={[120, 120]} />
      <shadowMaterial transparent opacity={0.24} color="#2a1a0e" />
    </mesh>
  );
}
function ProjectTags({
  refs,
  f,
}: {
  refs: React.RefObject<(HTMLButtonElement | null)[]>;
  f: Floor;
}) {
  const v = useMemo(() => new T.Vector3(), []);
  useFrame(({ camera, size }) => {
    const drawn: { x: number; y: number; w: number; h: number }[] = [];
    f.rooms.forEach((r, i) => {
      const el = refs.current[i];
      if (!el) return;
      v.set(r.anchor.x / 1000, 1.3, r.anchor.y / 1000).project(camera);
      const cx = ((v.x + 1) * size.width) / 2,
        cy = ((1 - v.y) * size.height) / 2,
        w = el.offsetWidth,
        h = el.offsetHeight;
      // Если рядом тесно, сдвигаем подпись в пределах половины её высоты.
      const x = Math.max(w / 2 + 4, Math.min(cx, size.width - w / 2 - 4));
      const y = [cy, cy - h / 2, cy + h / 2].find(
        (top) => top >= 83 && top <= size.height - 110 &&
          !drawn.some((d) => Math.abs(x - d.x) < (d.w + w) / 2 + 3 &&
            Math.abs(top - d.y) < (d.h + h) / 2 + 3),
      );
      if (v.z < 0 || v.z > 1 || Math.abs(cx - x) > 16 || y === undefined) {
        el.style.visibility = "hidden";
      } else {
        el.style.visibility = "visible";
        drawn.push({ x, y, w, h });
        el.style.transform = `translate3d(${Math.round(x)}px,${Math.round(y)}px,0) translate(-50%,-50%)`;
      }
    });
  });
  return null;
}
/**
 * Пока модели грузятся, а свет считается, кадры не рисуются: каждый неполный кадр
 * заставил бы видеокарту собирать лишние шейдеры. Готовые шейдеры собираются в фоне.
 */
function Loaded({ lit, show }: { lit: React.RefObject<boolean>; show: () => void }) {
  const { gl, scene, camera } = useThree();
  useEffect(() => {
    const m = T.DefaultLoadingManager,
      { onStart, onLoad } = m;
    let busy = false,
      calm = 0;
    m.onStart = () => {
      busy = true;
    };
    m.onLoad = () => {
      busy = false;
    };
    const target = new T.WebGLRenderTarget(4, 4, { type: T.HalfFloatType });
    const timer = setInterval(() => {
      calm = busy || !lit.current ? 0 : calm + 1;
      if (calm !== 4) return;
      clearInterval(timer);
      gl.setRenderTarget(target);
      const compiled = gl.compileAsync(scene, camera);
      gl.setRenderTarget(null);
      compiled.finally(show);
    }, 60);
    return () => {
      clearInterval(timer);
      target.dispose();
      m.onStart = onStart;
      m.onLoad = onLoad;
    };
  }, [gl, scene, camera, lit, show]);
  return null;
}
export default function Scene(props: Props) {
  const [ready, show] = useState(false);
  const stick = useRef({ x: 0, y: 0 }),
    knob = useRef<HTMLSpanElement>(null),
    lit = useRef(false),
    refs = useRef<(HTMLButtonElement | null)[]>([]);
  const f = props.plan.floors[props.o.level],
    tags = props.o.view === 1 && props.o.tags && !props.o.roof;
  const light = useCallback(() => {
      lit.current = true;
    }, []),
    reveal = useCallback(() => show(true), []);
  const lift = () => {
    Object.assign(stick.current, { x: 0, y: 0 });
    if (knob.current) knob.current.style.transform = "";
  };
  return (
    <>
      <Canvas
        shadows="percentage"
        frameloop={ready ? "always" : "never"}
        camera={{ fov: 60, near: 0.05, far: 900 }}
        gl={{
          antialias: false,
          preserveDrawingBuffer: true,
          powerPreference: "high-performance",
          toneMapping: T.AgXToneMapping,
        }}
      >
        <Suspense fallback={null}>
          <World {...props} stick={stick.current} ready={light} />
          {tags && <ProjectTags refs={refs} f={f} />}
          <Loaded lit={lit} show={reveal} />
        </Suspense>
      </Canvas>
      {tags &&
        ready &&
        f.rooms.map((r, i) => (
          <button
            ref={(el) => {
              refs.current[i] = el;
            }}
            key={r.id}
            className="roomTag"
            aria-label={r.name}
            onClick={() =>
              props.update({ view: 2, spawn: { ...r.anchor }, roof: false })
            }
          >
            <strong>{r.name}</strong>
            <span>{+(r.areaMm2 / 1e6).toFixed(1)} м²</span>
          </button>
        ))}
      {!ready && (
        <div className="center renderLoading" role="status">
          Готовим материалы и свет…
        </div>
      )}
      {props.o.view === 2 && (
        <button
          className="joystick"
          aria-label="Джойстик"
          onPointerDown={(e) => e.currentTarget.setPointerCapture(e.pointerId)}
          onPointerMove={(e) => {
            if (!e.currentTarget.hasPointerCapture(e.pointerId)) return;
            const b = e.currentTarget.getBoundingClientRect();
            const x = ((e.clientX - b.left) / b.width) * 2 - 1,
              y = ((e.clientY - b.top) / b.height) * 2 - 1,
              k = Math.min(1, 1.4 / Math.max(0.01, Math.hypot(x, y)));
            stick.current.x = x * k;
            stick.current.y = y * k;
            if (knob.current)
              knob.current.style.transform = `translate(${x * k * 22}px,${y * k * 22}px)`;
          }}
          onLostPointerCapture={lift}
        >
          <span ref={knob} />
        </button>
      )}
    </>
  );
}
