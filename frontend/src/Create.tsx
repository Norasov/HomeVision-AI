import { useState } from "react";
import {
  ArrowLeft,
  ArrowRight,
  Building2,
  Car,
  Check,
  House,
  Minus,
  Plus,
  Sparkles,
  Trees,
  Umbrella,
  Warehouse,
  Waves,
} from "lucide-react";
import { api, go, save, read, Action, useData, Data, session } from "./api";
import { MapView, SiteView } from "./PlanDrawing";
import { Tabs, Viewer } from "./Viewer";
import { Facts, plural } from "./Cards";
import { scoreReasons, type Score } from "./score";
import type { Plan } from "./geometry";
import {
  changeCount,
  mergeBrief,
  oneSize,
  roomsProblem,
  usualFloor,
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
  hallway: "Прихожая",
  storage: "Кладовая",
  wardrobe: "Гардеробная",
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
export function Create({ project }: { project?: string }) {
  const [form, setForm] = useState<any>(() => read("form", initial)),
    [step, next] = useState(0),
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
    const r = first(k);
    return [
      r?.desiredAreaM2 && r.desiredAreaM2 + " м²",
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
  // Этаж имеет смысл только в двухэтажном доме: после смены анкеты он мог остаться от прежней.
  const rooms = two ? list : list.map((r: any) => ({ ...r, floor: null }));
  const body = {
    mode: field,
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
    if (a.brief) {
      const v = a.brief;
      patch({
        ...mergeBrief(form, v),
        mode: v.mode?.toLowerCase() || field,
        seed: v.seed || "",
      });
      next(0);
    }
    write("");
    save("message", "");
  }
  async function generate() {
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
        report(
          result.conflicts?.length
            ? result.conflicts
            : [
                {
                  message:
                    house
                      ? "Комнаты не поместились. Увеличьте площадь дома или уберите комнату с того этажа, где их больше."
                      : "Комнаты не поместились. Увеличьте площадь квартиры или уберите одну комнату.",
                },
              ],
        );
        next(0);
        return;
      }
      sessionStorage.setItem("run." + result.id, JSON.stringify(result));
      go("result/" + result.id + (project ? "/" + project : ""));
    } catch (e) {
      report([{ message: (e as Error).message }]);
    } finally {
      pending(false);
    }
  }
  return (
    <main className="page">
      <div className="split">
        <section>
          <small>Новая планировка · Шаг {step + 1} из 3</small>
          <h1>
            {["Что создаём?", "Какие нужны комнаты?", "Последние детали"][step]}
          </h1>
          {step === 0 && (
            <p>
              Не хочется заполнять анкету?{" "}
              <a href="#ready">Выберите готовый проект</a>
            </p>
          )}
          <div className="steps">
            {steps.map((a, i) => (
              <button key={a} aria-pressed={step === i} onClick={() => next(i)}>
                {a}
              </button>
            ))}
          </div>
          {issues.map((e, i) => (
            <p className="alert" key={i}>
              {e.message}{" "}
              {e.canChange?.length > 0 &&
                "Можно изменить: " +
                  e.canChange.map((k: string) => changeable[k] || k).join(", ") +
                  "."}
            </p>
          ))}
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
                    {form.site.areaM2 ? (
                      <label>
                        Площадь участка, м²
                        <input
                          type="number"
                          value={form.site.areaM2}
                          onChange={(e) =>
                            group("site", { areaM2: +e.target.value })
                          }
                        />
                      </label>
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
                  <details>
                    <summary>Стороны с окнами</summary>
                    {Object.entries(sides).map(([v, t]) => {
                      const arr =
                        space.windowSides ||
                        Object.keys(sides).filter(
                          (k) => k !== space.entranceSide,
                        );
                      return (
                        <label key={v} className="check">
                          <input
                            type="checkbox"
                            checked={arr.includes(v)}
                            onChange={(e) =>
                              group(field, {
                                windowSides: e.target.checked
                                  ? [...arr, v]
                                  : arr.filter((a: string) => a !== v),
                              })
                            }
                          />
                          {t}
                        </label>
                      );
                    })}
                  </details>
                )}
              </>
            )}
            {step === 1 && (
              <div className={highlight("room")}>
                <p>
                  {!form.rooms.length
                    ? "Можно ничего не выбирать: тогда набор комнат подберёт сервер."
                    : roomsProblem(rooms, house, space.floors || 1) ||
                      "Нажмите на название выбранной комнаты, чтобы задать площадь." +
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
                      (k) => house || total(k) || !/^(corridor|hall)$/.test(k),
                    )
                    .map((k) => (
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
                          // Прихожая бывает только на первом этаже, холл — только на втором.
                          f &&
                          k.startsWith("hall") &&
                          f !== usualFloor(k) &&
                          !total(k, f) ? (
                            <span key={f} />
                          ) : (
                            <Stepper
                              key={f || 0}
                              name={names[k] + (f ? ", " + f + " этаж" : "")}
                              value={total(k, f)}
                              max={k.startsWith("hall") ? 1 : 15}
                              change={(d) => count(k, d, f)}
                            />
                          ),
                        )}
                      </div>
                    ))}
                </div>
                {total(chosen) > 0 && (
                  <fieldset className="details">
                    <legend>{names[chosen]}</legend>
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
        </section>
        <aside className="assistant">
          <div className="cover" />
          <h2>
            <Sparkles /> Помощник
          </h2>
          <p>Опишите будущий дом своими словами. Помощник заполнит анкету.</p>
          {chat.map((s, i) => (
            <p key={i}>
              <b>{i % 2 ? "Помощник" : "Вы"}</b> · {s}
            </p>
          ))}
          <textarea
            maxLength={2000}
            value={text}
            placeholder="Например, квартира 75 м² с кухней-гостиной и двумя спальнями"
            onChange={(e) => {
              write(e.target.value);
              save("message", e.target.value);
            }}
          />
          <label className="check">
            <input
              type="checkbox"
              checked={agree}
              onChange={(e) => allow(e.target.checked)}
            />
            Разрешаю передать текст и анкету в Google Gemini
          </label>
          <Action disabled={!agree || !text.trim()} run={send}>
            Заполнить анкету
          </Action>
          <a href="#demo">Посмотреть пример квартиры →</a>
        </aside>
      </div>
    </main>
  );
}
export function Preview({ plan }: { plan: Plan }) {
  const [view, set] = useState(-1),
    [level, floor] = useState(0);
  const levels = [
    ...plan.floors.map((f, i) => [i, f.number + " этаж"] as const),
    ...(plan.site ? [[-1, "Участок"] as const] : []),
  ];
  return (
    <>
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
        <Viewer
          plan={plan}
          start={view}
          initialLevel={Math.max(0, level)}
          exit={() => set(-1)}
        />
      )}
    </>
  );
}
/** Коротко о варианте: площадь комнат, спальни и санузлы. */
function about(plan: Plan) {
  const rooms = plan.floors.flatMap((f) => f.rooms),
    count = (t: RegExp) => rooms.filter((r) => t.test(r.type)).length;
  return [
    (rooms.reduce((s, r) => s + r.areaMm2, 0) / 1e6).toFixed(1) + " м² комнат",
    plural(count(/bedroom|children/i), "спальня", "спальни", "спален"),
    plural(count(/bath/i), "санузел", "санузла", "санузлов"),
  ];
}
/** Создаёт проект из варианта запуска и открывает его. Гостю сохраняет ключ черновика. */
export async function storeProject(payload: {
  runId: string;
  variantNumber: number;
  title: string;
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
  if (!v)
    return (
      <main className="page">
        <h1>Вариантов нет</h1>
        <a href="#create">Изменить анкету</a>
      </main>
    );
  async function keep(revision?: number) {
    const payload = { runId: run.id, variantNumber: v.number };
    if (project) {
      await api("projects/" + project + "/versions", { ...payload, revision });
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
          <Preview key={idx} plan={v.plan} />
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
                  <span>{+(r.areaMm2 / 1e6).toFixed(2)} м²</span>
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
