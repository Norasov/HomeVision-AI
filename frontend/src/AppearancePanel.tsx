import { useState } from "react";
import { choicesFor, nextChoice, styles, type Appearance } from "./appearance";
import { dirty, match, preset, roofSettings, unsaved, type History, type Settings } from "./appearanceHistory";
import type { Plan } from "./geometry";
import { roofNames, type RoofType } from "./roof";
import "./appearance.css";

const tabs = ["Стиль", "Крыша", "Стены", "Окна и вход", "Свет"];
const lights = ["Утро", "День", "Вечер", "Ночь"];

export function AppearancePanel({
  plan,
  history,
  edit,
  close,
  limits,
  missed,
  children,
  walk,
  hint,
  busy,
}: {
  plan: Plan;
  history: History;
  edit: (value: Settings | "undo" | "redo" | "reset") => void;
  close: () => void;
  limits?: Record<string, number>;
  missed: string[];
  children: React.ReactNode;
  walk: () => void;
  /** Что станет с выбором после сохранения. */
  hint: string;
  busy: boolean;
}) {
  const [tab, select] = useState(0);
  const current = history.current,
    a = match(plan, current.appearance);
  const choices = choicesFor(plan, a.styleId),
    roof = roofSettings(plan, current);
  const read = history.source.access === "read";
  function style(value: string) {
    const first = choicesFor(plan, value as Appearance["styleId"])[0];
    if (!first || first.styleId === a.styleId) return;
    const next = preset(first, current.light),
      defaults = roofSettings(plan, next);
    const { roofType, rise, overhang } = current.manualRoof;
    const changes = [
      roofType && "Тип крыши → " + (defaults.roofType ? roofNames[defaults.roofType] : "Прежняя"),
      rise != null &&
        "Уклон → " + (defaults.roofType === "gable" ? defaults.rise + " мм/м" : "не применяется"),
      overhang != null && "Свес → " + (defaults.roofType ? defaults.overhang + " мм" : "не применяется"),
    ].filter(Boolean);
    if (
      !changes.length ||
      window.confirm(["Сбросить ручные настройки для нового стиля?", ...changes].join("\n"))
    )
      edit(next);
  }
  const apply = (v: Appearance) => edit({ ...preset(v, current.light), manualRoof: current.manualRoof });
  const adjust = (change: Settings["manualRoof"]) =>
    edit({ ...current, manualRoof: { ...current.manualRoof, ...change } });
  return (
    <aside className="appearance" aria-label="Оформление дома">
      <header>
        <strong>Фасады</strong>
        <button onClick={close} aria-label="Свернуть панель">
          Свернуть
        </button>
      </header>
      <small>
        {history.unsupported
          ? "Оформление сделано в новой версии сайта. Показан прежний вид, запись не изменится."
          : read
            ? "Авторский вид · Только просмотр"
            : unsaved(plan, history)
              ? "Есть несохранённые изменения. " + hint
              : hint}
      </small>
      <div className="ap-tabs">
        {tabs.map((t, i) => (
          <button key={t} aria-pressed={tab === i} onClick={() => select(i)}>
            {t}
          </button>
        ))}
      </div>
      <fieldset disabled={read || busy}>
        {tab === 0 && (
          <label>
            Фасад
            <select aria-label="Фасад" value={a.styleId} onChange={(e) => style(e.target.value)}>
              {Object.entries(styles).map(([id, name]) => (
                <option value={id} key={id}>
                  {name}
                </option>
              ))}
            </select>
          </label>
        )}
        {[0, 2, 3].includes(tab) && (
          <>
            <strong>
              {styles[a.styleId]} · {a.name}
            </strong>
            {tab === 2 && <small>Стены, цоколь и отделка подобраны вместе. Выберите палитру.</small>}
            {tab === 3 && (
              <small>
                Рамы и вход меняются вместе с палитрой. Для окна до пола нужно изменить проём в плане.
              </small>
            )}
            <div className="swatches">
              {choices.map((v) => (
                <button key={v.variantId} aria-pressed={a === v} onClick={() => apply(v)}>
                  <i
                    style={{
                      background: v.look?.wall.color ?? "#dad0bf",
                      borderBottomColor: v.look?.door.color ?? "#66574c",
                    }}
                  />
                  {a === v && "✓ "}
                  {v.name}
                </button>
              ))}
            </div>
            {choices.length > 1 ? (
              <button onClick={() => apply(nextChoice(choices, a))}>Другой вариант</button>
            ) : (
              <small>Для этого вида есть только одна палитра.</small>
            )}
          </>
        )}
        {tab === 1 && (
          <>
            <label>
              Тип крыши
              <select
                aria-label="Тип крыши"
                value={roof.roofType ?? ""}
                onChange={(e) => adjust({ roofType: (e.target.value || undefined) as RoofType | undefined })}
              >
                {!a.look && <option value="">Прежняя</option>}
                {Object.entries(roofNames).map(([id, name]) => (
                  <option value={id} key={id}>
                    {name}
                  </option>
                ))}
              </select>
            </label>
            {roof.roofType === "gable" && (
              <label>
                Уклон крыши
                <select
                  aria-label="Уклон крыши"
                  value={roof.rise}
                  onChange={(e) => adjust({ rise: +e.target.value })}
                >
                  <option value="500">500 мм/м</option>
                  <option value="800">800 мм/м</option>
                </select>
              </label>
            )}
            {limits && (
              <label>
                Свес
                <select
                  aria-label="Свес"
                  value={roof.overhang}
                  onChange={(e) => adjust({ overhang: +e.target.value })}
                >
                  {[0, 100, 200, 300, 450]
                    .filter((n) => a.styleId !== "barnhouse" || n <= 100)
                    .map((n) => (
                      <option key={n} value={n}>
                        {n} мм
                      </option>
                    ))}
                </select>
              </label>
            )}
            {a.styleId === "barnhouse" && <small>У барнхауса свес до 100 мм.</small>}
            {limits && Object.values(limits).some((n) => n < roof.overhang) && (
              <small>
                Свес уменьшен с учётом участка.{" "}
                {Object.entries(limits)
                  .map(([k, n]) => k + " " + n + " мм")
                  .join(", ")}
                .
              </small>
            )}
          </>
        )}
        {tab === 4 && (
          <label>
            Свет
            <select
              aria-label="Свет"
              value={current.light}
              onChange={(e) => edit({ ...current, light: +e.target.value })}
            >
              {lights.map((t, i) => (
                <option key={t} value={i}>
                  {t}
                </option>
              ))}
            </select>
          </label>
        )}
        {missed.length > 0 && <small>Не поместилось — {[...new Set(missed)].join(", ")}.</small>}
      </fieldset>
      {!read && (
        <>
          <div className="ap-row">
            <button disabled={busy || !history.past.length} onClick={() => edit("undo")}>
              Отменить
            </button>
            <button disabled={busy || !history.future.length} onClick={() => edit("redo")}>
              Вернуть
            </button>
            <button disabled={busy || !dirty(history)} onClick={() => edit("reset")}>
              Сбросить
            </button>
          </div>
          {children}
        </>
      )}
      <button onClick={walk}>Прогуляться</button>
    </aside>
  );
}
