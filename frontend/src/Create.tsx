import { useState } from "react";
import {
  ArrowLeft,
  ArrowRight,
  Building2,
  Car,
  House,
  Plus,
  Sparkles,
  Trees,
  Trash2,
  Umbrella,
  Warehouse,
  Waves,
} from "lucide-react";
import {
  api,
  go,
  save,
  read,
  Action,
  useData,
  notice,
  Data,
  session,
} from "./api";
import { MapView, SiteView } from "./PlanDrawing";
import { Tabs, Viewer } from "./Viewer";
import { Facts, plural } from "./Cards";
import type { Plan } from "./geometry";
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
const initial = {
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
export function Create({ project }: { project?: string }) {
  const [form, setForm] = useState<any>(() => read("form", initial)),
    [step, next] = useState(0),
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
  function room(i: number, v: any) {
    patch({
      rooms: form.rooms.map((r: any, n: number) =>
        n === i ? { ...r, ...v } : r,
      ),
    });
  }
  const body = {
    mode: field,
    ...(house
      ? { site: form.site, house: space, outdoor: form.outdoor }
      : { apartment: space }),
    residents: form.residents,
    rooms: form.rooms.length ? form.rooms : undefined,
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
        ...Object.fromEntries(Object.entries(v).filter(([, x]) => x != null)),
        mode: v.mode?.toLowerCase() || field,
        rooms: v.rooms || [],
        seed: v.seed || "",
      });
      next(0);
    }
    write("");
    save("message", "");
  }
  async function generate() {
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
                    "Подходящая планировка не найдена. Попробуйте изменить размеры или набор помещений.",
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
          <div className="steps">
            {steps.map((a, i) => (
              <button key={a} aria-pressed={step === i} onClick={() => next(i)}>
                {a}
              </button>
            ))}
          </div>
          {issues.map((e, i) => (
            <p className="alert" key={i}>
              {e.message} {e.canChange?.join(", ")}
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
                        <option>1</option>
                        <option>2</option>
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
                {!form.rooms.length && (
                  <p>
                    Выберите комнаты или оставьте список пустым: тогда набор
                    подберёт сервер.
                  </p>
                )}
                <div className="chips">
                  {Object.entries(names).map(([v, t]) => (
                    <button
                      type="button"
                      key={v}
                      onClick={() =>
                        patch({
                          rooms: [
                            ...form.rooms,
                            { type: v, count: 1, required: true },
                          ],
                        })
                      }
                    >
                      <Plus /> {t}
                    </button>
                  ))}
                </div>
                {form.rooms.map((r: any, i: number) => (
                  <div key={i} className="room">
                    <div className="row">
                      <b>{names[r.type]}</b>
                      <button
                        type="button"
                        className="icon"
                        aria-label={"Удалить: " + names[r.type]}
                        onClick={() =>
                          patch({
                            rooms: form.rooms.filter(
                              (_: unknown, j: number) => j !== i,
                            ),
                          })
                        }
                      >
                        <Trash2 />
                      </button>
                    </div>
                    <div className="pair">
                      <label>
                        Количество
                        <input
                          type="number"
                          min={1}
                          max={15}
                          required
                          value={r.count || ""}
                          onChange={(e) => room(i, { count: +e.target.value })}
                        />
                      </label>
                      <label>
                        Площадь, м²
                        <input
                          placeholder="Авто"
                          type="number"
                          min="1"
                          step=".1"
                          value={r.desiredAreaM2 || ""}
                          onChange={(e) =>
                            room(i, { desiredAreaM2: +e.target.value || null })
                          }
                        />
                      </label>
                    </div>
                    {house && (
                      <label>
                        Этаж
                        <select
                          value={r.floor || ""}
                          onChange={(e) =>
                            room(i, { floor: +e.target.value || null })
                          }
                        >
                          <option value="">Любой</option>
                          <option>1</option>
                          {space.floors > 1 && <option>2</option>}
                        </select>
                      </label>
                    )}
                    <label className="check">
                      <input
                        type="checkbox"
                        checked={r.required}
                        onChange={(e) =>
                          room(i, { required: e.target.checked })
                        }
                      />
                      Обязательная
                    </label>
                  </div>
                ))}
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
                  {form.rooms
                    .map((r: any) => names[r.type] + " × " + r.count)
                    .join(" · ") || "Автоматический подбор комнат"}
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
                        value = form.outdoor[k];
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
                                    ? { required: true, ...(cars && { value: 1 }) }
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
                                  [k]: { value: +e.target.value, required: true },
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
              <button key={i} aria-pressed={level === i} onClick={() => floor(i)}>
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
    const r = await api("projects", { ...payload, title });
    if (r.draftKey)
      save("drafts", {
        ...read("drafts", {}),
        [r.id]: { title, key: r.draftKey },
      });
    if (!session()) notice("Черновик сохранён в этом браузере.");
    go("project/" + r.id);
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
