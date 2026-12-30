import { lazy, Suspense, useEffect, useMemo, useRef, useState } from "react";
import { houseRoof, roofInput, type RoofType } from "./roof";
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
import { bounds, inside, type Plan, type Point, type Room } from "./geometry";
import { ApiError, notice } from "./api";
import { styles, type AppearanceChoice } from "./appearance";
import { AppearancePanel } from "./AppearancePanel";
import { AppearanceCompare, caption, seriesFor, type Series } from "./AppearanceCompare";
import {
  editHistory,
  match,
  openHistory,
  roofSettings,
  same,
  settle,
  unsaved,
  type History,
  type Source,
  type Settings,
} from "./appearanceHistory";
import { fromSaved, toSaved, wrongField, type SavedAppearance } from "./savedAppearance";
import { facadeDetails } from "./facade";
import { aheadOf, frontDoor } from "./world/site";
import { MapView } from "./PlanDrawing";
const Scene = lazy(() => import("./Apartment3D"));
const views = ["2D-план", "3D-макет", "Прогулка"];
const icons = [Scan, Box, Footprints];
export function Tabs({ value, select }: { value: number; select: (i: number) => void }) {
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
export function Home({ plan, open }: { plan: Plan; open: (view: number, room?: Room) => void }) {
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
      <button className="spot" aria-label="Зайти внутрь" onClick={() => open(2, living)}>
        <ChevronUp />
      </button>
      <Tabs value={2} select={open} />
      <button className="mini" aria-label="Развернуть план" onClick={() => open(0)}>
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
  appearance?: AppearanceChoice;
  roofType?: RoofType;
  overhang?: number;
  rise?: number;
  tags: boolean;
  cut: boolean;
  quality: number;
  /** Камера прилетает сверху: перед этим был открыт 2D-план. */
  fly?: boolean;
  cameraReset?: number;
  spawn?: Point;
};
/** Куда записать выбранное оформление. Без этого редактор только показывает варианты. */
export type SaveLook = {
  label: string;
  hint: string;
  run: (settings: Settings) => Promise<unknown>;
  /** Свежая версия проекта: нужна, когда его успели изменить (409). */
  refresh?: () => Promise<{ number: number; plan: Plan; appearance: SavedAppearance | null }>;
};
/** Выбор, который не удалось записать. Переживает повторный вход и перезагрузку вкладки. */
const kept = {
  key: (source: Source) => "look." + source.key,
  read(source: Source): Settings | undefined {
    const text = sessionStorage.getItem(kept.key(source));
    return text ? JSON.parse(text) : undefined;
  },
  write: (source: Source, v: Settings) => sessionStorage.setItem(kept.key(source), JSON.stringify(v)),
  clear: (source: Source) => sessionStorage.removeItem(kept.key(source)),
};
function restore(plan: Plan, source: Source): History {
  const h = openHistory(plan, source),
    v = h.source.access === "local" && kept.read(source);
  return v ? editHistory(h, v) : h;
}
export function Viewer({
  source = { key: "demo", access: "local" },
  save,
  plan,
  start = 0,
  initialLevel = 0,
  room,
  exit,
}: {
  source?: Source;
  save?: SaveLook;
  plan: Plan;
  initialLevel?: number;
  start?: number;
  room?: Room;
  exit: () => void;
}) {
  const [gl] = useState(() => {
    const probe = document.createElement("canvas").getContext("webgl2");
    probe?.getExtension("WEBGL_lose_context")?.loseContext();
    return !!probe;
  });
  const [base, set] = useState<Options>({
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
  const houseEditor = plan.mode === "house" && !!plan.site;
  const [history, change] = useState(() => restore(plan, source));
  const [saving, busy] = useState(false);
  /** Проект изменили в другом месте: предлагаем посмотреть свежую версию. */
  const [stale, outdated] = useState(false);
  const [panel, expand] = useState(false);
  const [leaving, ask] = useState(false);
  const [pins, pin] = useState<Settings[]>([]);
  const [series, show] = useState<Series>();
  const serial = useRef(0);
  const taking = series && series.images.length < series.items.length ? series : undefined;
  const [loading, waiting] = useState(false);
  useEffect(() => {
    waiting(false);
    if (!panel || taking) return;
    const timer = window.setInterval(() => {
      waiting(document.querySelector(".viewer canvas")?.getAttribute("data-loaded") === "false");
    }, 150);
    return () => clearInterval(timer);
  }, [panel, taking]);
  const [error, report] = useState("");
  const current = history.current;
  const frame = taking?.items[taking.images.length] ?? current;
  const selected = match(plan, current.appearance);
  const o = useMemo(
    () =>
      houseEditor
        ? {
            ...base,
            appearance: frame.appearance,
            ...roofSettings(plan, frame),
            light: taking?.light ?? (source.access === "read" ? base.light : current.light),
          }
        : base,
    [houseEditor, base, frame, plan, taking, source.access, current.light],
  );
  function cancel() {
    serial.current++;
    show(undefined);
  }
  function edit(action: Parameters<typeof editHistory>[1]) {
    cancel();
    report("");
    change((h) => editHistory(h, action));
  }
  async function store() {
    if (!save) return;
    cancel();
    report("");
    busy(true);
    // Записываем до запроса: истёкший вход закрывает страницу раньше, чем придёт ошибка
    kept.write(source, current);
    try {
      await save.run(current);
      kept.clear(source);
      outdated(false);
      change(settle);
    } catch (e) {
      const conflict = e instanceof ApiError && e.status === 409;
      outdated(conflict);
      report(
        conflict
          ? "Проект изменили в другой вкладке или на другом устройстве. Ваш выбор остался в редакторе."
          : (e as Error).message,
      );
    } finally {
      busy(false);
    }
  }
  async function loadFresh() {
    if (!save?.refresh) return;
    busy(true);
    try {
      const fresh = await save.refresh();
      const unknown = !!fresh.appearance && !!wrongField(fresh.appearance);
      const look: Settings = {
        ...(fresh.appearance && !unknown
          ? fromSaved(fresh.appearance)
          : { appearance: { styleId: "legacy", variantId: "original" }, manualRoof: {} }),
        light: current.light,
      };
      const otherPlan = JSON.stringify(fresh.plan) !== JSON.stringify(plan);
      const equal = !unknown && JSON.stringify(toSaved(plan, look)) === JSON.stringify(toSaved(plan, current));
      outdated(false);
      if (!unknown && !equal)
        pin([...pins.filter((v) => !same(v, current) && !same(v, look)), current, look].slice(-3));
      report(
        [
          `Свежая версия — № ${fresh.number}:`,
          unknown ? "неизвестное оформление" : caption(plan, look),
          otherPlan && "(другая планировка)",
          equal ? "— такое же, как у вас." : !unknown && "— добавлена в сравнение.",
          `Она останется: ваш выбор сохранится как № ${fresh.number + 1}.`,
        ]
          .filter(Boolean)
          .join(" "),
      );
    } catch (e) {
      report((e as Error).message);
    } finally {
      busy(false);
    }
  }
  function compare(angle = 0) {
    report("");
    show(seriesFor(plan, pins, ++serial.current, angle, o.light));
  }
  function finish(image?: string) {
    if (!taking || serial.current !== taking.id) return;
    if (!image) {
      cancel();
      report("Не удалось получить снимок. Повторите сравнение.");
      return;
    }
    show((v) => (v === taking ? { ...v, images: [...v.images, image] } : v));
  }
  const modified = houseEditor && unsaved(plan, history);
  useEffect(() => {
    if (!modified) return;
    function before(e: BeforeUnloadEvent) {
      e.preventDefault();
      e.returnValue = true;
    }
    function leave(e: Event) {
      if (!window.confirm("Выйти без записи оформления? Отмена продолжит редактирование."))
        e.preventDefault();
      else kept.clear(source);
    }
    window.addEventListener("beforeunload", before);
    window.addEventListener("leaveViewer", leave);
    return () => {
      window.removeEventListener("beforeunload", before);
      window.removeEventListener("leaveViewer", leave);
    };
  }, [modified]);
  useEffect(() => {
    if (!taking) return;
    const timer = window.setTimeout(() => {
      if (serial.current === taking.id) {
        serial.current++;
        show(undefined);
        report("Материалы не загрузились вовремя. Повторите сравнение.");
      }
    }, 30000);
    return () => clearTimeout(timer);
  }, [taking]);
  const short = frame.appearance.styleId === "barnhouse";
  const roofModel = useMemo(
    () => houseRoof(plan, o.roofType, o.overhang, o.rise, short),
    [plan, o.roofType, o.overhang, o.rise, short],
  );
  const missed = useMemo(
    () =>
      selected?.look
        ? facadeDetails(plan, selected.look.scheme, frontDoor(plan)?.id, aheadOf(plan)).skipped
        : [],
    [plan, selected],
  );
  const walls = useMemo(() => roofInput(plan)?.walls, [plan]);
  const limits = roofModel &&
    walls && {
      север: walls.north - roofModel.bounds.north,
      восток: roofModel.bounds.east - walls.east,
      юг: roofModel.bounds.south - walls.south,
      запад: walls.west - roofModel.bounds.west,
    };
  const [settings, toggle] = useState(false),
    [track, move] = useState<Point | undefined>(room?.anchor);
  const f = plan.floors[o.level],
    walk = o.view === 2,
    currentRoom = track && f.rooms.find((r) => inside(track, r.contour)),
    house = bounds(f.nodes),
    outdoors =
      !!track &&
      !o.level &&
      (track.x < house.x || track.y < house.y || track.x > house.x + house.w || track.y > house.y + house.h);
  function select(view: number, r?: Room) {
    cancel();
    expand(false);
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
      if (e.code === "KeyV" && !e.repeat) set((v) => ({ ...v, person: v.person ? 0 : 1 }));
      if (e.code === "Escape") toggle(false);
    };
    window.addEventListener("keydown", down);
    return () => window.removeEventListener("keydown", down);
  }, []);
  return (
    <main className={"viewer " + (walk ? "walking" : panel ? "editing" : "")}>
      {!gl && houseEditor && (
        <p className="ap-fallback">
          3D недоступно. {styles[selected.styleId]} · {selected.name}
        </p>
      )}
      {panel && (
        <AppearancePanel
          plan={plan}
          history={history}
          edit={edit}
          limits={limits}
          missed={missed.map((s) => s.reason)}
          close={() => {
            cancel();
            expand(false);
          }}
          walk={() => select(2)}
          hint={save?.hint ?? "Выбор не сохраняется."}
          busy={saving}
        >
          {save && (
            <button className="ap-primary" disabled={saving || !modified} onClick={store}>
              {saving ? "Подождите…" : save.label}
            </button>
          )}
          {error && <small role="alert">{error}</small>}
          {stale && save?.refresh && (
            <button disabled={saving} onClick={loadFresh}>
              Загрузить свежую версию
            </button>
          )}
          <div className="ap-row">
            <button
              disabled={pins.length >= 3 || pins.some((s) => same(s, current))}
              onClick={() => {
                cancel();
                pin([...pins, current]);
              }}
            >
              В сравнение
            </button>
            <button
              className="ap-primary"
              disabled={pins.length < 2 || !!taking || !base.roof}
              onClick={() => compare()}
            >
              Сравнить
            </button>
          </div>
          <small>
            {base.roof
              ? "Закрепите 2 или 3 варианта. Свет общий для всех кадров."
              : "Для сравнения включите «Весь дом»."}
          </small>
          <ol className="pinned">
            {pins.map((v, i) => (
              <li key={i}>
                {caption(plan, v)}
                <button
                  aria-label={"Убрать вариант " + (i + 1)}
                  onClick={() => {
                    cancel();
                    pin(pins.filter((x) => x !== v));
                  }}
                >
                  ×
                </button>
              </li>
            ))}
          </ol>
        </AppearancePanel>
      )}
      {panel && loading && !taking && (
        <div className="ap-loading" role="status">
          Загружаем материалы…
          <button
            onClick={() => {
              if (history.past.length) edit("undo");
              waiting(false);
              expand(false);
            }}
          >
            Отменить загрузку
          </button>
        </div>
      )}
      {taking && (
        <div className="ap-busy" role="status">
          Готовим снимок {taking.images.length + 1} из {pins.length}
          <button onClick={cancel}>Отменить съёмку</button>
        </div>
      )}
      {series && !taking && (
        <AppearanceCompare
          plan={plan}
          series={series}
          turn={() => compare(series.angle + 1)}
          close={cancel}
          choose={edit}
        />
      )}
      {leaving && (
        <dialog
          ref={(node) => {
            if (node && !node.open) node.showModal();
          }}
          onCancel={() => ask(false)}
          className="ap-leave"
          role="alertdialog"
          aria-label="Закрыть редактор"
        >
          <strong>Изменения оформления будут потеряны</strong>
          <button autoFocus onClick={() => ask(false)}>
            Продолжить редактирование
          </button>
          {save && (
            <button
              onClick={() => {
                ask(false);
                expand(true);
                store();
              }}
            >
              {save.label}
            </button>
          )}
          <button
            onClick={() => {
              kept.clear(source);
              exit();
            }}
          >
            Выйти без записи
          </button>
        </dialog>
      )}
      {!o.view ? (
        <div className="planScroll">
          <MapView floor={f} choose={(r) => select(2, r)} />
        </div>
      ) : (
        <Suspense fallback={<div className="center">Загружаем 3D…</div>}>
          <Scene
            capture={taking ? { series: taking, finish } : undefined}
            plan={plan}
            roofModel={roofModel}
            o={o}
            move={move}
            update={update}
          />
        </Suspense>
      )}
      {houseEditor && o.view === 1 && !panel && (
        <button
          className="ap-open"
          onClick={() => {
            toggle(false);
            expand(true);
            update({ roof: true });
          }}
        >
          Фасады
        </button>
      )}
      <div className="tools">
        <button
          onClick={() => {
            cancel();
            if (modified) ask(true);
            else exit();
          }}
        >
          <ArrowLeft /> Назад
        </button>
        {plan.floors.length > 1 && (
          <select
            disabled={!!taking}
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
            disabled={!!taking}
            className="whole"
            aria-pressed={o.roof}
            onClick={() => update({ roof: !o.roof })}
          >
            {o.roof ? "В разрезе" : plan.site ? "Весь дом" : "Крыша"}
          </button>
        )}
        {o.view === 1 && (
          <button
            disabled={!!taking}
            aria-label="Вернуть ракурс"
            title="Вернуть ракурс"
            onClick={() => update({ cameraReset: (o.cameraReset ?? 0) + 1, fly: false })}
          >
            <RotateCcw />
          </button>
        )}
        {o.view > 0 && (
          <>
            <button
              disabled={!!taking}
              aria-label="Параметры"
              onClick={() => {
                expand(false);
                toggle(!settings);
              }}
            >
              <Settings2 />
            </button>
            <button
              disabled={!!taking}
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
              onChange={(e) =>
                houseEditor && source.access === "local"
                  ? edit({ ...current, light: +e.target.value })
                  : update({ light: +e.target.value })
              }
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
            <select value={o.quality} onChange={(e) => update({ quality: +e.target.value })}>
              {["Авто", "Низкое", "Среднее", "Высокое", "Ультра"].map((a, i) => (
                <option key={i} value={i}>
                  {a}
                </option>
              ))}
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
                Удерживайте мышь — осмотреться · WASD — идти · Shift — бег · E — дверь · V — персонаж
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
            {currentRoom
              ? currentRoom.name + " · " + +(currentRoom.areaMm2 / 1e6).toFixed(1) + " м²"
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
            <button aria-label="Персонаж" aria-pressed={!!o.person} onClick={() => key("KeyV")}>
              <PersonStanding />
            </button>
            <button aria-label="Дверь" onClick={() => key("KeyE")}>
              <DoorOpen />
            </button>
            <button
              aria-label="К макету"
              onClick={() => (move(undefined), update({ spawn: undefined, level: 0, view: 1, roof: false }))}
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
