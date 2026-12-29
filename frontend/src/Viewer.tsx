import { lazy, Suspense, useEffect, useState } from "react";
import {
  ArrowLeft,
  Box,
  Footprints,
  Scan,
  Maximize,
  ChevronUp,
  Camera,
  Settings2,
  ArrowUpRight,
  DoorOpen,
  PersonStanding,
  RotateCcw,
  House,
  Trees,
} from "lucide-react";
import {
  bounds,
  inside,
  type Plan,
  type Point,
  type Room,
} from "./geometry";
import { notice } from "./api";
import { MapView } from "./PlanDrawing";
const Scene = lazy(() => import("./Apartment3D"));
const views = ["2D-план", "3D-макет", "Прогулка"];
const icons = [Scan, Box, Footprints];
export function Tabs({
  value,
  select,
}: {
  value: number;
  select: (i: number) => void;
}) {
  return (
    <div className="tabs">
      {views.map((t, i) => {
        const Icon = icons[i];
        return (
          <button key={t} aria-pressed={value === i} onClick={() => select(i)}>
            <Icon />
            {t}
          </button>
        );
      })}
    </div>
  );
}
export function Home({
  plan,
  open,
}: {
  plan: Plan;
  open: (view: number, room?: Room) => void;
}) {
  const f = plan.floors[0],
    living = f.rooms.find((r) => /living/i.test(r.type)) || f.rooms[0];
  return (
    <main className="hero">
      <section>
        <h1>
          Ваш дом
          <br />
          <i>до постройки</i>
        </h1>
        <p>
          Создайте планировку с ИИ и прогуляйтесь
          <br className="desk" /> по будущему дому в 3D.
        </p>
        <a href="#create" className="primary">
          Создать планировку <ArrowUpRight />
        </a>
      </section>
      <button
        className="spot"
        aria-label="Зайти внутрь"
        onClick={() => open(2, living)}
      >
        <ChevronUp />
      </button>
      <Tabs value={2} select={open} />
      <button
        className="mini"
        aria-label="Развернуть план"
        onClick={() => open(0)}
      >
        <Maximize />
        <MapView floor={f} mini pos={living.anchor} />
        {living.name}
      </button>
    </main>
  );
}
export type Options = {
  view: number;
  level: number;
  person: number;
  light: number;
  roof: boolean;
  tags: boolean;
  cut: boolean;
  quality: number;
  /** Камера прилетает сверху: перед этим был открыт 2D-план. */
  fly?: boolean;
  cameraReset?: number;
  spawn?: Point;
};
export function Viewer({
  plan,
  start = 0,
  initialLevel = 0,
  room,
  exit,
}: {
  plan: Plan;
  initialLevel?: number;
  start?: number;
  room?: Room;
  exit: () => void;
}) {
  const [gl] = useState(
    () => !!document.createElement("canvas").getContext("webgl2"),
  );
  const [o, set] = useState<Options>({
    view: gl ? start : 0,
    level: initialLevel,
    person: 0,
    light: 2,
    roof: false,
    tags: true,
    cut: true,
    quality: 0,
    spawn: room?.anchor,
  });
  const update = (d: Partial<Options>) => set((v) => ({ ...v, ...d }));
  const [settings, toggle] = useState(false),
    [track, move] = useState<Point | undefined>(room?.anchor);
  const f = plan.floors[o.level],
    walk = o.view === 2,
    current = track && f.rooms.find((r) => inside(track, r.contour)),
    house = bounds(f.nodes),
    outdoors =
      !!track &&
      !o.level &&
      (track.x < house.x ||
        track.y < house.y ||
        track.x > house.x + house.w ||
        track.y > house.y + house.h);
  function select(view: number, r?: Room) {
    if (view && !gl) return notice("WebGL 2 недоступен. Открыт 2D-план.");
    update({
      view,
      roof: false,
      fly: !o.view,
      spawn: r ? { ...r.anchor } : track,
    });
    toggle(false);
  }
  function key(k: string) {
    window.dispatchEvent(new KeyboardEvent("keydown", { code: k }));
    window.dispatchEvent(new KeyboardEvent("keyup", { code: k }));
  }
  useEffect(() => {
    const down = (e: KeyboardEvent) => {
      if (e.code === "KeyV" && !e.repeat)
        set((v) => ({ ...v, person: v.person ? 0 : 1 }));
      if (e.code === "Escape") toggle(false);
    };
    window.addEventListener("keydown", down);
    return () => window.removeEventListener("keydown", down);
  }, []);
  return (
    <main className={"viewer " + (walk ? "walking" : "")}>
      {!o.view ? (
        <div className="planScroll">
          <MapView floor={f} choose={(r) => select(2, r)} />
        </div>
      ) : (
        <Suspense fallback={<div className="center">Загружаем 3D…</div>}>
          <Scene plan={plan} o={o} move={move} update={update} />
        </Suspense>
      )}
      <div className="tools">
        <button onClick={exit}>
          <ArrowLeft /> Назад
        </button>
        {plan.floors.length > 1 && (
          <select
            aria-label="Этаж"
            value={o.level}
            onChange={(e) => {
              move(undefined);
              update({ level: +e.target.value, roof: false, spawn: undefined });
            }}
          >
            {plan.floors.map((a, i) => (
              <option value={i} key={i}>
                {a.number} этаж
              </option>
            ))}
          </select>
        )}
        {o.view === 1 && (
          <button
            className="whole"
            aria-pressed={o.roof}
            onClick={() => update({ roof: !o.roof })}
          >
            {o.roof ? "В разрезе" : plan.site ? "Весь дом" : "Крыша"}
          </button>
        )}
        {o.view === 1 && (
          <button aria-label="Вернуть ракурс" title="Вернуть ракурс"
            onClick={() => update({cameraReset:(o.cameraReset ?? 0)+1, fly:false})}>
            <RotateCcw/>
          </button>
        )}
        {o.view > 0 && (
          <>
            <button aria-label="Параметры" onClick={() => toggle(!settings)}>
              <Settings2 />
            </button>
            <button
              aria-label="Фото"
              onClick={() => window.dispatchEvent(new Event("photo"))}
            >
              <Camera />
            </button>
          </>
        )}
      </div>
      {settings && (
        <aside className="opts">
          <label>
            Свет
            <select
              value={o.light}
              onChange={(e) => update({ light: +e.target.value })}
            >
              {["Утро", "День", "Вечер", "Ночь"].map((a, i) => (
                <option key={i} value={i}>
                  {a}
                </option>
              ))}
            </select>
          </label>
          <label>
            Качество
            <select
              value={o.quality}
              onChange={(e) => update({ quality: +e.target.value })}
            >
              {["Авто", "Низкое", "Среднее", "Высокое", "Ультра"].map(
                (a, i) => (
                  <option key={i} value={i}>
                    {a}
                  </option>
                ),
              )}
            </select>
          </label>
          {walk ? (
            <>
              <select
                aria-label="Персонаж"
                value={o.person}
                onChange={(e) => update({ person: +e.target.value })}
              >
                <option value="0">От первого лица</option>
                <option value="1">Показывать человека</option>
              </select>
              <small>
                Удерживайте мышь — осмотреться · WASD — идти · Shift — бег · E —
                дверь · V — персонаж
              </small>
            </>
          ) : (
            <>
              <button onClick={() => update({ tags: !o.tags, roof: false })}>
                {o.tags ? "Скрыть" : "Показать"} названия комнат
              </button>
              <button onClick={() => update({ cut: !o.cut, roof: false })}>
                {o.cut ? "Все стены" : "Скрыть ближние"}
              </button>
            </>
          )}
        </aside>
      )}
      {walk && (
        <>
          <div className="mini">
            <MapView floor={f} mini pos={track} choose={(r) => select(2, r)} />
          </div>
          <div className="roomname">
            {current
              ? current.name +
                " · " +
                +(current.areaMm2 / 1e6).toFixed(1) +
                " м²"
              : outdoors
                ? plan.site
                  ? "Участок"
                  : "Двор"
                : "Прогулка"}
          </div>
          <div className="walkbuttons">
            <button onClick={() => window.dispatchEvent(new Event("street"))}>
              {outdoors ? <House /> : <Trees />}
              {outdoors ? "Домой" : "На улицу"}
            </button>
            <button
              aria-label="Персонаж"
              aria-pressed={!!o.person}
              onClick={() => key("KeyV")}
            >
              <PersonStanding />
            </button>
            <button aria-label="Дверь" onClick={() => key("KeyE")}>
              <DoorOpen />
            </button>
            <button
              aria-label="К макету"
              onClick={() => (
                move(undefined),
                update({ spawn: undefined, level: 0, view: 1, roof: false })
              )}
              title="К макету"
            >
              <RotateCcw />
            </button>
          </div>
        </>
      )}
      <Tabs value={o.view} select={select} />
      <small className="credit">
        {walk
          ? "Удерживайте кнопку мыши, чтобы осмотреться. WASD — идти"
          : o.view
            ? "Мебель и отделка для примера"
            : "Нажмите на комнату для прогулки"}
      </small>
    </main>
  );
}
