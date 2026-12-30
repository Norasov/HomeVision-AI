import { useState } from "react";
import { sketch } from "./sketch";
import { Sketch } from "./DraftPanel";
import {
  ArrowLeft,
  ArrowRight,
  Building2,
  Car,
  Check,
  House,
  Minus,
  Plus,
  SlidersHorizontal,
  Sparkles,
  Trees,
  Umbrella,
  Warehouse,
  Waves,
} from "lucide-react";
import { api, ApiError, cache, go, notice, save, read, Action, useData, Data, session } from "./api";
import { MapView, SiteView } from "./PlanDrawing";
import type { Settings, Source } from "./appearanceHistory";
import { caption } from "./AppearanceCompare";
import { toSaved, wrongField, type SavedAppearance } from "./savedAppearance";
import { Tabs, Viewer, type SaveLook } from "./Viewer";
import { Facts, plural } from "./Cards";
import { VoiceButton } from "./VoiceButton";
import { scoreReasons, type Score } from "./score";
import { roomSize, type Plan } from "./geometry";
import {
  asWishes,
  changeCount,
  hasSize,
  lacksBathroom,
  mergeBrief,
  needsTwoBathrooms,
  oneSize,
  onlyFloor,
  roomArea,
  roomSides,
  roomsProblem,
  sideFromEntrance,
  usualFloor,
  windowSides,
} from "./brief";
const sides = { north: "Север", east: "Восток", south: "Юг", west: "Запад" };
const types: Record<string, string> = {
  living: "Гостиная",
  kitchenLiving: "Кухня-гостиная",
  kitchenDining: "Кухня-столовая",
  kitchen: "Кухня",
  bedroom: "Спальня",
  children: "Детская",
  bathroom: "Санузел",
  toilet: "Туалет",
  hallway: "Прихожая",
  storage: "Кладовая",
  wardrobe: "Гардеробная",
  boiler: "Котельная",
  corridor: "Коридор",
  hall: "Холл",
};
export const initial = {
  mode: "apartment",
  apartment: { totalAreaM2: 65, entranceSide: "south" },
  house: { totalAreaM2: 160, floors: 2 },
  site: { widthMm: 20000, lengthMm: 30000, entranceSide: "south" },
  residents: 3,
  outdoor: {},
  rooms: [],
  seed: "",
};
const yard: Record<string, string> = {
  garage: "гараж",
  canopy: "навес",
  pool: "бассейн",
  terrace: "терраса",
};
const steps = ["Пространство", "Комнаты", "Пожелания"];
function Stepper({
  name,
  value,
  max,
  change,
}: {
  name: string;
  value: number;
  max: number;
  change: (delta: number) => void;
}) {
  return (
    <span className="stepper">
      <button
        type="button"
        aria-label={"Убрать: " + name}
        disabled={!value}
        onClick={() => change(-1)}
      >
        <Minus />
      </button>
      <output>{value}</output>
      <button
        type="button"
        aria-label={"Добавить: " + name}
        disabled={value >= max}
        onClick={() => change(1)}
      >
        <Plus />
      </button>
    </span>
  );
}
/** Поля анкеты, которые сервер предлагает изменить, — словами. */
const changeable: Record<string, string> = {
  rooms: "набор комнат",
  site: "размеры участка",
  house: "размеры дома",
  outdoor: "гараж, бассейн и другие объекты",
  "house.floors": "число этажей",
  "house.totalAreaM2": "площадь дома",
  "house.widthMm": "ширину дома",
  "house.lengthMm": "длину дома",
  "apartment.totalAreaM2": "площадь квартиры",
  "apartment.widthMm": "ширину квартиры",
  "apartment.lengthMm": "длину квартиры",
  "apartment.windowSides": "стороны с окнами",
};
/** Запрос на генерацию по анкете. */
function prepare(form: any) {
  const house = form.mode === "house",
    space = form[house ? "house" : "apartment"],
    two = house && space.floors > 1;
  // Этаж имеет смысл только в двухэтажном доме: после смены анкеты он мог остаться от прежней.
  const rooms = form.rooms.map((r: any) => ({
    ...r,
    floor: two ? r.floor || usualFloor(r.type) : null,
  }));
  const body = {
    mode: house ? "house" : "apartment",
    ...(house
      ? {
          site: oneSize(form.site),
          house: oneSize(space),
          outdoor: form.outdoor,
        }
      : { apartment: oneSize(space) }),
    residents: form.residents,
    rooms: rooms.length ? rooms : undefined,
    seed: form.seed || undefined,
  };
  return { house, space, rooms, body };
}
export function Create({ project }: { project?: string }) {
  const [form, setForm] = useState<any>(() => read("form", initial)),
    [step, next] = useState(0),
    [assistant, showAssistant] = useState(false),
    [sending, setSending] = useState(false),
    [listening, listen] = useState(false),
    [chosen, choose] = useState(""),
    [text, write] = useState(read("message", "") as string),
    [agree, allow] = useState(false),
    [chat, reply] = useState<string[]>([]),
    [issues, report] = useState<any[]>([]),
    [busy, pending] = useState(false);
  const house = form.mode === "house",
    field = house ? "house" : "apartment",
    space = form[field],
    side = house ? "site" : "apartment";
  const rt = useData("room-types");
  const names: Record<string, string> = rt.data?.data?.length
    ? Object.fromEntries(rt.data.data.map((r: any) => [r.code, r.name]))
    : types;
  function patch(v: any) {
    const a = { ...form, ...v };
    save("form", a);
    setForm(a);
  }
  function group(k: string, v: any) {
    patch({ [k]: { ...form[k], ...v } });
  }
  const two = house && space.floors > 1;
  // В двухэтажном доме комнаты стоят в столбце того этажа, куда их поставит сервер.
  const list = two
    ? form.rooms.map((r: any) => ({
        ...r,
        floor: r.floor || usualFloor(r.type),
      }))
    : form.rooms;
  const order = (k: string) => Object.keys(types).indexOf(k) + 1 || 99;
  const first = (k: string) => list.find((r: any) => r.type === k);
  /** Сколько комнат этого типа всего или на одном этаже. */
  function total(k: string, floor?: number | null) {
    return list
      .filter(
        (r: any) =>
          r.type === k && (floor === undefined || (r.floor || null) === floor),
      )
      .reduce((n: number, r: any) => n + r.count, 0);
  }
  function wishes(k: string) {
    const r = first(k),
      { width, length } = roomSides(form.sides?.[k], r?.desiredAreaM2),
      size =
        width && length
          ? `${width} × ${length} м`
          : r?.desiredAreaM2 && r.desiredAreaM2 + " м²";
    return [
      r && (size || "Указать размеры"),
      r && !r.required && "по возможности",
      two && total(k, null) > 0 && total(k, null) + " на любом этаже",
    ]
      .filter(Boolean)
      .join(", ");
  }
  function count(k: string, delta: number, floor?: number | null) {
    let next = changeCount(list, k, delta, floor);
    // Без прихожей квартиру не построить, поэтому она появляется вместе с первой комнатой.
    if (!house && !form.rooms.length && k !== "hallway")
      next = changeCount(next, "hallway", 1);
    patch({ rooms: next });
  }
  function detail(v: any) {
    patch({
      rooms: list.map((r: any) => (r.type === chosen ? { ...r, ...v } : r)),
    });
  }
  /** Меняет одну сторону выбранной комнаты и пересчитывает её площадь. */
  function resize(side: "width" | "length", value: number) {
    const sides = {
        ...roomSides(form.sides?.[chosen], first(chosen).desiredAreaM2),
        [side]: value,
      },
      area = roomArea(sides);
    patch({
      sides: { ...form.sides, [chosen]: sides },
      ...(area && {
        rooms: list.map((r: any) =>
          r.type === chosen ? { ...r, desiredAreaM2: area } : r,
        ),
      }),
    });
  }
  const { rooms, body } = prepare(form);
  const draft = sketch(
    space,
    rooms,
    Object.fromEntries(
      (rt.data?.data ?? []).map(
        (r: { code: string; defaultAreaMm2: number }) => [
          r.code,
          r.defaultAreaMm2 / 1e6,
        ],
      ),
    ),
    form.residents,
  );
  const area = draft?.area ?? 0;
  function highlight(k: string) {
    return issues.some((e) =>
      e.canChange?.some((s: string) =>
        s.toLowerCase().includes(k.toLowerCase()),
      ),
    )
      ? "invalid"
      : "";
  }
  function dim(k: string, v: string, label: string) {
    return (
      <label className={highlight(v)}>
        {label}, м
        <input
          type="number"
          min=".1"
          step=".01"
          required
          value={form[k][v] ? form[k][v] / 1000 : ""}
          onChange={(e) =>
            group(k, { [v]: Math.round(+e.target.value * 1000) })
          }
        />
      </label>
    );
  }
  function compose(message: string) {
    write(message);
    save("message", message);
  }
  /** Возвращает новую анкету. Если помощник её не составил, а только спросил, — ничего. */
  async function send() {
    const a = await api("assistant/messages", {
      message: text,
      brief: body,
      consent: agree,
    });
    reply([
      ...chat,
      text,
      [a.question, ...(a.problems || [])].filter(Boolean).join(" ") ||
        "Анкета обновлена",
    ]);
    write("");
    save("message", "");
    report([]);
    if (!a.brief) return;
    const v = a.brief,
      filled = {
        ...form,
        ...mergeBrief(form, v),
        mode: v.mode?.toLowerCase() || field,
        seed: v.seed || "",
      };
    patch(filled);
    next(0);
    return filled;
  }
  function open(run: any) {
    sessionStorage.setItem("run." + run.id, JSON.stringify(run));
    go("result/" + run.id + (project ? "/" + project : ""));
  }
  async function generate(from = form) {
    const { house, space, rooms, body } = prepare(from);
    // Кнопки шагов позволяют уйти с первого шага, не заполнив размеры.
    if (!hasSize(space) || (house && !hasSize(from.site))) {
      report([{ message: "Заполните размеры." }]);
      next(0);
      return;
    }
    if (!house && !windowSides(space).length) {
      report([{ message: "Отметьте хотя бы одну сторону с окнами." }]);
      next(0);
      return;
    }
    const problem = roomsProblem(rooms, house, space.floors || 1);
    if (problem) {
      report([{ message: problem }]);
      next(1);
      return;
    }
    pending(true);
    report([]);
    try {
      const result = await api("runs", body);
      if (!result.variants?.length) {
        // Сервер не говорит, что помешало. Если без строгих требований к двору план есть, то дело в участке.
        const wishes = house && !result.conflicts?.length && asWishes(from.outdoor);
        const run = wishes && (await api("runs", { ...body, outdoor: wishes }));
        if (run && run.variants?.length) {
          const unmet = run.variants[0].plan.site?.unmet || [];
          if (!unmet.length) return open(run);
          report([
            {
              message:
                "На участке не хватает места. Вместе с домом не помещается: " +
                unmet.map((k: string) => yard[k] || k).join(", ") +
                ". Увеличьте участок, уменьшите дом или уберите лишнее на шаге «Пожелания».",
              run,
            },
          ]);
          next(0);
          return;
        }
        report(
          result.conflicts?.length
            ? result.conflicts
            : [
                {
                  message: house
                    ? "Комнаты не поместились. Увеличьте площадь дома или уберите комнату с того этажа, где их больше."
                    : "Комнаты не поместились. Увеличьте площадь квартиры, уберите одну комнату или отметьте ещё одну сторону, если окна есть и там.",
                },
              ],
        );
        next(0);
        return;
      }
      open(result);
    } catch (e) {
      report([{ message: (e as Error).message }]);
    } finally {
      pending(false);
    }
  }
  const alerts = issues.map((e, i) => (
    <p className="alert" key={i}>
      {e.message}{" "}
      {e.canChange?.length > 0 &&
        "Можно изменить: " +
          e.canChange.map((k: string) => changeable[k] || k).join(", ") +
          "."}
      {e.run && (
        <button type="button" onClick={() => open(e.run)}>
          Открыть план без этого
        </button>
      )}
    </p>
  ));
  const details = total(chosen) > 0 && (
    <fieldset className="details" key="details">
      <legend>{names[chosen]}</legend>
      <div className="pair">
        {(
          [
            ["width", "Ширина, м"],
            ["length", "Длина, м"],
          ] as const
        ).map(([side, label]) => (
          <label key={side}>
            {label}
            <input
              placeholder="Авто"
              type="number"
              min="1"
              max="50"
              step=".01"
              value={
                roomSides(
                  form.sides?.[chosen],
                  first(chosen).desiredAreaM2,
                )[side] || ""
              }
              onChange={(e) => resize(side, +e.target.value)}
            />
          </label>
        ))}
      </div>
      <label>
        Площадь каждой, м²
        <input
          placeholder="Авто"
          type="number"
          min="1"
          max="300"
          step=".1"
          value={first(chosen).desiredAreaM2 || ""}
          onChange={(e) =>
            detail({ desiredAreaM2: +e.target.value || null })
          }
        />
      </label>
      <small>
        Генератор старается сохранить площадь, стороны комнаты в
        плане могут отличаться.
      </small>
      {two && !usualFloor(chosen) && (
        <div className="any">
          На любом этаже
          <Stepper
            name={names[chosen] + ", любой этаж"}
            value={total(chosen, null)}
            max={15}
            change={(d) => count(chosen, d, null)}
          />
        </div>
      )}
      <label className="check">
        <input
          type="checkbox"
          checked={first(chosen).required}
          onChange={(e) => detail({ required: e.target.checked })}
        />
        Обязательная
      </label>
    </fieldset>
  );
  return (
    <main className="page">
      <div className="split builder">
        <div>
          <small>
            Новая планировка{!assistant && ` · Шаг ${step + 1} из 3`}
          </small>
          <h1>
            {assistant
              ? "Опишите свой дом"
              : ["Что создаём?", "Какие нужны комнаты?", "Последние детали"][
                  step
                ]}
          </h1>
          <div className="method">
            <button
              disabled={sending}
              aria-pressed={!assistant}
              onClick={() => showAssistant(false)}
            >
              <SlidersHorizontal />
              Вручную
            </button>
            <button
              disabled={busy}
              aria-pressed={assistant}
              onClick={() => showAssistant(true)}
            >
              <Sparkles />
              ИИ-помощник
            </button>
          </div>
        </div>
        <Sketch
          plan={draft}
          names={{ ...types, ...names, stairs: "Лестница" }}
          automatic={!rooms.length}
        />
        <section hidden={assistant}>
          <div className="steps">
            {steps.map((a, i) => (
              <button key={a} aria-pressed={step === i} onClick={() => next(i)}>
                {a}
              </button>
            ))}
          </div>
          {alerts}
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (step < 2) next(step + 1);
              else generate();
            }}
          >
            {step === 0 && (
              <>
                <div className="pair kinds">
                  <button
                    type="button"
                    aria-pressed={!house}
                    onClick={() => patch({ mode: "apartment" })}
                  >
                    <Building2 />
                    <strong>Квартира</strong>
                    <small>Комнаты внутри готового контура</small>
                  </button>
                  <button
                    type="button"
                    aria-pressed={house}
                    onClick={() => patch({ mode: "house" })}
                  >
                    <House />
                    <strong>Дом</strong>
                    <small>Один или два этажа на участке</small>
                  </button>
                </div>
                <label className="check">
                  <input
                    type="checkbox"
                    checked={space.totalAreaM2 == null}
                    onChange={(e) =>
                      group(
                        field,
                        e.target.checked
                          ? {
                              totalAreaM2: null,
                              widthMm: 10000,
                              lengthMm: house ? 9000 : 6500,
                            }
                          : {
                              totalAreaM2: house ? 160 : 65,
                              widthMm: null,
                              lengthMm: null,
                            },
                      )
                    }
                  />
                  Знаю точные размеры
                </label>
                {space.totalAreaM2 != null ? (
                  <label className={highlight("area")}>
                    Общая площадь, м²
                    <input
                      required
                      type="number"
                      min={20}
                      step=".1"
                      value={space.totalAreaM2 || ""}
                      onChange={(e) =>
                        group(field, { totalAreaM2: +e.target.value })
                      }
                    />
                  </label>
                ) : (
                  <div className="pair">
                    {dim(field, "widthMm", "Ширина")}
                    {dim(field, "lengthMm", "Длина")}
                  </div>
                )}
                {house && (
                  <>
                    <label>
                      Этажи
                      <select
                        value={space.floors}
                        onChange={(e) =>
                          group("house", { floors: +e.target.value })
                        }
                      >
                        <option value={1}>Один этаж</option>
                        <option value={2}>Два этажа: первый и второй</option>
                      </select>
                    </label>
                    {form.site.areaM2 || form.site.areaM2 === "" ? (
                      <>
                        <label>
                          Площадь участка, м²
                          <input
                            type="number"
                            min={100}
                            max={5000}
                            step="any"
                            required
                            value={form.site.areaM2}
                            onChange={(e) =>
                              group("site", { areaM2: +e.target.value || "" })
                            }
                          />
                        </label>
                        <button
                          type="button"
                          onClick={() => group("site", { areaM2: null })}
                        >
                          Указать ширину и длину
                        </button>
                      </>
                    ) : (
                      <div className="pair">
                        {dim("site", "widthMm", "Ширина участка")}
                        {dim("site", "lengthMm", "Длина участка")}
                      </div>
                    )}
                  </>
                )}
                <div className="pair">
                  <label>
                    Жильцы
                    <input
                      type="number"
                      min={1}
                      max={15}
                      required
                      value={form.residents || ""}
                      onChange={(e) => patch({ residents: +e.target.value })}
                    />
                  </label>
                  <label>
                    Вход
                    <select
                      value={form[side].entranceSide || "south"}
                      onChange={(e) =>
                        group(side, { entranceSide: e.target.value })
                      }
                    >
                      {Object.entries(sides).map(([v, a]) => (
                        <option key={v} value={v}>
                          {a}
                        </option>
                      ))}
                    </select>
                  </label>
                </div>
                {!house && (
                  <fieldset className={"facing " + highlight("windowSides")}>
                    <legend>Где в квартире окна?</legend>
                    <div>
                      {Object.entries(sides).map(([v, t]) => {
                        const on = windowSides(space);
                        return (
                          <button
                            key={v}
                            type="button"
                            aria-pressed={on.includes(v)}
                            onClick={() =>
                              group(field, {
                                windowSides: on.includes(v)
                                  ? on.filter((a) => a !== v)
                                  : [...on, v],
                              })
                            }
                          >
                            <strong>{t}</strong>
                            <small>
                              {sideFromEntrance(v, space.entranceSide)}
                            </small>
                          </button>
                        );
                      })}
                    </div>
                    <small>
                      {windowSides(space).length
                        ? "Оставьте только стороны, где окна есть на самом деле: обычно их одна или две."
                        : "Отметьте хотя бы одну сторону: комнатам нужны окна."}
                    </small>
                  </fieldset>
                )}
              </>
            )}
            {step === 1 && (
              <div className={highlight("room")}>
                <p>
                  {!form.rooms.length
                    ? "Добавьте комнаты кнопкой «+», у каждой можно указать ширину и длину. Если оставить список пустым, комнаты подберутся автоматически." +
                      (!two && needsTwoBathrooms(form.residents, area)
                        ? ` Для ${form.residents} жильцов добавим и второй санузел, если он поместится.`
                        : "")
                    : roomsProblem(rooms, house, space.floors || 1) ||
                      "Нажмите «Указать размеры», чтобы задать ширину и длину комнаты." +
                        (two
                          ? " Прихожую, холл и лестницу сервер добавит сам."
                          : "")}
                </p>
                <div className={two ? "picker two" : "picker"}>
                  {two && (
                    <div className="head">
                      <span>1 этаж</span>
                      <span>2 этаж</span>
                    </div>
                  )}
                  {Object.keys(names)
                    .sort((x, y) => order(x) - order(y))
                    .filter(
                      (k) => house || total(k) || !/^(corridor|hall|boiler)$/.test(k),
                    )
                    .map((k) => [
                      <div
                        key={k}
                        className={
                          (total(k) ? "on " : "") + (chosen === k ? "open" : "")
                        }
                      >
                        <button
                          type="button"
                          className="name"
                          disabled={!total(k)}
                          aria-expanded={chosen === k}
                          onClick={() => choose(chosen === k ? "" : k)}
                        >
                          {names[k]}
                          <small>{wishes(k)}</small>
                        </button>
                        {(two ? [1, 2] : [undefined]).map((f) =>
                          // Прихожая и котельная бывают только на первом этаже, холл — только на втором.
                          f &&
                          onlyFloor(k) &&
                          f !== onlyFloor(k) &&
                          !total(k, f) ? (
                            <span key={f} />
                          ) : (
                            <Stepper
                              key={f || 0}
                              name={names[k] + (f ? ", " + f + " этаж" : "")}
                              value={total(k, f)}
                              max={onlyFloor(k) ? 1 : 15}
                              change={(d) => count(k, d, f)}
                            />
                          ),
                        )}
                      </div>,
                      chosen === k && details,
                    ])}
                </div>
                {lacksBathroom(list, form.residents, area) && (
                  <p className="advice">
                    Для {form.residents} жильцов удобнее два санузла.
                    <button
                      type="button"
                      onClick={() =>
                        count(
                          "bathroom",
                          1,
                          // В двухэтажном доме — на тот этаж, где санузла ещё нет.
                          two ? (total("bathroom", 1) ? 2 : 1) : undefined,
                        )
                      }
                    >
                      <Plus /> Добавить санузел
                    </button>
                  </p>
                )}
                {form.rooms.length > 0 && (
                  <button
                    type="button"
                    className="link clear"
                    onClick={() => patch({ rooms: [] })}
                  >
                    Очистить и подобрать автоматически
                  </button>
                )}
              </div>
            )}
            {step === 2 && (
              <>
                <h3 className="sum">
                  {house ? "Дом" : "Квартира"},{" "}
                  {space.totalAreaM2 ||
                    ((space.widthMm * space.lengthMm) / 1e6) *
                      (space.floors || 1)}{" "}
                  м²
                </h3>
                <p>
                  {!list.length && "Автоматический подбор комнат"}
                  {(two ? [1, 2, null] : [undefined]).map((f) => {
                    const some = list
                      .filter((r: any) => f === undefined || r.floor === f)
                      .map((r: any) => names[r.type] + " × " + r.count)
                      .join(" · ");
                    return (
                      some && (
                        <span className="level" key={f ?? 0}>
                          {f === undefined
                            ? ""
                            : f
                              ? f + " этаж: "
                              : "Любой этаж: "}
                          {some}
                        </span>
                      )
                    );
                  })}
                </p>
                {house && (
                  <div className="tiles">
                    {(
                      [
                        ["garageSpaces", "Гараж", Warehouse],
                        ["canopySpaces", "Навес", Car],
                        ["pool", "Бассейн", Waves],
                        ["terrace", "Терраса", Umbrella],
                        ["garden", "Сад", Trees],
                      ] as const
                    ).map(([k, t, Icon]) => {
                      const cars = k.endsWith("Spaces"),
                        wish = form.outdoor[k],
                        value = wish?.value === 0 ? null : wish;
                      return (
                        <div className="tile" key={k}>
                          <label className="check">
                            <Icon />
                            <span>{t}</span>
                            <input
                              type="checkbox"
                              checked={!!value}
                              onChange={(e) =>
                                group("outdoor", {
                                  [k]: e.target.checked
                                    ? {
                                        required: true,
                                        ...(cars && { value: 1 }),
                                      }
                                    : null,
                                })
                              }
                            />
                          </label>
                          {value && cars && (
                            <select
                              aria-label={"Машино-места: " + t}
                              value={value.value}
                              onChange={(e) =>
                                group("outdoor", {
                                  [k]: {
                                    value: +e.target.value,
                                    required: true,
                                  },
                                })
                              }
                            >
                              <option value={1}>1 место</option>
                              <option value={2}>2 места</option>
                            </select>
                          )}
                        </div>
                      );
                    })}
                  </div>
                )}
                <label>
                  Код генерации (необязательно)
                  <input
                    value={form.seed}
                    placeholder="Автоматически"
                    onChange={(e) => patch({ seed: e.target.value })}
                  />
                </label>
              </>
            )}
            <div className="row">
              {step > 0 && (
                <button type="button" onClick={() => next(step - 1)}>
                  <ArrowLeft /> Назад
                </button>
              )}
              <button className="primary" disabled={busy}>
                {busy
                  ? "Создаём варианты…"
                  : step === 2
                    ? "Создать планировку"
                    : "Продолжить"}
                <ArrowRight />
              </button>
            </div>
          </form>
          {step === 0 && (
            <p>
              <a href="#ready">Выберите готовый проект →</a>
            </p>
          )}
        </section>
        {assistant && (
          <aside className="assistant">
            <p>
              Скажите или напишите площадь, комнаты и что нужно на участке:
              гараж, бассейн, террасу. Помощник заполнит анкету и сразу построит
              план.
            </p>
            <div aria-live="polite">
              {chat
                .slice()
                .reverse()
                .map((s, i) => (
                  <p key={chat.length - i}>
                    <b>{i % 2 ? "Вы" : "Помощник"}</b> · {s}
                  </p>
                ))}
            </div>
            <div role="alert">{alerts}</div>
            <textarea
              disabled={sending}
              aria-label="Пожелания к планировке"
              maxLength={2000}
              value={text}
              placeholder="Например, квартира 75 м² с кухней-гостиной и двумя спальнями"
              readOnly={listening}
              onChange={(e) => compose(e.target.value)}
            />
            <VoiceButton
              text={text}
              disabled={sending}
              change={compose}
              listen={listen}
            />
            <label className="check">
              <input
                type="checkbox"
                checked={agree}
                disabled={sending}
                onChange={(e) => allow(e.target.checked)}
              />
              Разрешаю передать текст и анкету в Google Gemini
            </label>
            <Action
              className="primary"
              disabled={!agree || !text.trim() || listening || sending}
              run={async () => {
                setSending(true);
                try {
                  const filled = await send();
                  if (filled) await generate(filled);
                } finally {
                  setSending(false);
                }
              }}
            >
              Построить план
            </Action>
            <Action
              disabled={!agree || !text.trim() || listening || sending}
              run={() => {
                setSending(true);
                return send().finally(() => setSending(false));
              }}
            >
              Заполнить анкету
            </Action>
            {chat.length > 0 && (
              <button disabled={sending} onClick={() => showAssistant(false)}>
                Проверить анкету <ArrowRight />
              </button>
            )}
            <a href="#demo">Посмотреть пример квартиры →</a>
          </aside>
        )}
      </div>
    </main>
  );
}
export function Preview({ plan, source, save }: { plan: Plan; source?: Source; save?: SaveLook }) {
  const [view, set] = useState(-1),
    [level, floor] = useState(0);
  const levels = [
    ...plan.floors.map((f, i) => [i, f.number + " этаж"] as const),
    ...(plan.site ? [[-1, "Участок"] as const] : []),
  ];
  return (
    <>
      {source?.saved && wrongField(source.saved) && (
        <p className="alert" role="alert">
          Оформление этого дома сделано в новой версии сайта. Показан прежний вид. План доступен, запись не изменится.
        </p>
      )}
      <div className="preview">
        {levels.length > 1 && (
          <div className="levels" role="group" aria-label="Этаж">
            {levels.map(([i, t]) => (
              <button
                key={i}
                aria-pressed={level === i}
                onClick={() => floor(i)}
              >
                {t}
              </button>
            ))}
          </div>
        )}
        {level < 0 ? (
          <SiteView plan={plan} />
        ) : (
          <MapView floor={plan.floors[level]} />
        )}
        <Tabs value={-1} select={set} />
      </div>
      {view >= 0 && (
        <Viewer key={source?.key} source={source}
          save={save}
          plan={plan}
          start={view}
          initialLevel={Math.max(0, level)}
          exit={() => set(-1)}
        />
      )}
    </>
  );
}
/** Выбор фасада до сохранения проекта: его помнит страница, а сервер получит вместе с планом. */
export function useLook(name: string) {
  const [looks, set] = useState<Record<string, Settings>>({});
  return {
    initial: looks[name] as Settings | undefined,
    save: {
      label: "Применить",
      hint: "Выбор сохранится вместе с проектом.",
      run: async (v: Settings) => {
        set((all) => ({ ...all, [name]: v }));
        notice("Оформление выбрано. Сохраните проект, чтобы его не потерять.");
      },
    },
  };
}
export function ChosenLook({ plan, look }: { plan: Plan; look?: Settings }) {
  if (!look || !toSaved(plan, look)) return null;
  return <p role="status">Оформление: {caption(plan, look)}. Сохранится вместе с проектом.</p>;
}
/** Коротко о варианте: площадь комнат, спальни и санузлы. */
function about(plan: Plan) {
  const rooms = plan.floors.flatMap((f) => f.rooms),
    count = (t: RegExp) => rooms.filter((r) => t.test(r.type)).length;
  return [
    (rooms.reduce((s, r) => s + r.areaMm2, 0) / 1e6).toFixed(1) + " м² комнат",
    plural(count(/bedroom|children/i), "спальня", "спальни", "спален"),
    plural(count(/bath|toilet/i), "санузел", "санузла", "санузлов"),
  ];
}
/** Создаёт проект из варианта запуска и открывает его. Гостю сохраняет ключ черновика. */
export async function storeProject(payload: {
  runId: string;
  variantNumber: number;
  title: string;
  appearance: SavedAppearance | null;
}) {
  const r = await api("projects", payload);
  if (r.draftKey)
    save("drafts", {
      ...read("drafts", {}),
      [r.id]: { title: payload.title, key: r.draftKey },
    });
  go("project/" + r.id, session() ? "" : "Черновик сохранён в этом браузере.");
}
function Comfort({ score }: { score: Score }) {
  const { good, weak } = scoreReasons(score);
  return (
    <ul className="comfort">
      {good.map((text) => (
        <li key={text}>
          <Check size={16} aria-label="Плюс" />
          {text}
        </li>
      ))}
      {weak.map((text) => (
        <li key={text} className="weak">
          <Minus size={16} aria-label="Минус" />
          {text}
        </li>
      ))}
    </ul>
  );
}
export function Result({ run, project }: { run: any; project?: string }) {
  const [idx, pick] = useState(0),
    [title, name] = useState("Моя планировка");
  const [compare, show] = useState(false);
  const v = run.variants[idx];
  const look = useLook(String(idx));
  if (!v)
    return (
      <main className="page">
        <h1>Вариантов нет</h1>
        <a href="#create">Изменить анкету</a>
      </main>
    );
  async function keep(revision?: number) {
    const payload = {
      runId: run.id,
      variantNumber: v.number,
      appearance: look.initial ? toSaved(v.plan, look.initial) : null,
    };
    if (project) {
      try {
        await api("projects/" + project + "/versions", { ...payload, revision });
      } catch (e) {
        if (!(e instanceof ApiError) || e.status !== 409) throw e;
        await cache.invalidateQueries();    // выбор на странице остаётся, обновляется только ревизия
        throw Error("Проект успели изменить. Ваш выбор остался здесь: нажмите «Добавить версию» ещё раз.");
      }
      go("project/" + project);
      return;
    }
    await storeProject({ ...payload, title });
  }
  return (
    <main className="page">
      <div className="row spread">
        <h1>Ваша планировка</h1>
        {run.variants.length > 1 && (
          <button aria-pressed={compare} onClick={() => show(!compare)}>
            {compare ? "Закрыть сравнение" : "Сравнить варианты"}
          </button>
        )}
      </div>
      {compare && (
        <div className="grid compare">
          {run.variants.map((a: any, i: number) => (
            <button
              key={i}
              aria-pressed={i === idx}
              onClick={() => {
                pick(i);
                show(false);
              }}
            >
              <strong>Вариант {a.number}</strong>
              {a.score && <span>Удобство {a.score.total} из 100</span>}
              {a.plan.floors.map((f: Plan["floors"][number]) => (
                <MapView key={f.number} floor={f} bare />
              ))}
              <Facts list={about(a.plan)} />
            </button>
          ))}
        </div>
      )}
      <div className="split">
        <section>
          <Preview key={idx} plan={v.plan} source={{ key: `run:${run.id}:${v.number}`, access: "local", initial: look.initial }} save={look.save} />
          <ChosenLook plan={v.plan} look={look.initial} />
        </section>
        <aside>
          <div className="row">
            {run.variants.map((a: any, i: number) => (
              <button key={i} aria-pressed={idx === i} onClick={() => pick(i)}>
                Вариант {a.number}
              </button>
            ))}
          </div>
          <Facts list={about(v.plan)} />
          {/* В запуске, сохранённом до появления оценки, баллов нет. */}
          {v.score && (
            <>
              <h3>Удобство {v.score.total} из 100</h3>
              <Comfort score={v.score} />
            </>
          )}
          {v.plan.floors.map((f: Plan["floors"][number]) => (
            <div className="rooms" key={f.number}>
              <h3>{f.number} этаж</h3>
              {f.rooms.map((r) => (
                <div className="line" key={r.id}>
                  {r.name}
                  <span>
                    <small>{roomSize(r)}</small>
                    {+(r.areaMm2 / 1e6).toFixed(2)} м²
                  </span>
                </div>
              ))}
            </div>
          ))}
          {project ? (
            <Data path={"projects/" + project}>
              {(p) => (
                <Action className="primary" run={() => keep(p.revision)}>
                  Добавить версию
                </Action>
              )}
            </Data>
          ) : (
            <>
              <label>
                Название
                <input value={title} onChange={(e) => name(e.target.value)} />
              </label>
              <Action
                disabled={!title.trim()}
                className="primary"
                run={() => keep()}
              >
                Сохранить проект
              </Action>
            </>
          )}
          <a href={"#create" + (project ? "/" + project : "")}>
            Изменить анкету
          </a>
        </aside>
      </div>
    </main>
  );
}
