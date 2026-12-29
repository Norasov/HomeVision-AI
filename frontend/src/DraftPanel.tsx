import { useState } from "react";
import { ChevronDown, Scan } from "lucide-react";
import { sketch } from "./sketch";

export function Sketch({
  plan,
  names,
  automatic,
}: {
  plan: ReturnType<typeof sketch>;
  names: Record<string, string>;
  automatic: boolean;
}) {
  const [expanded, expand] = useState(false);
  const [level, select] = useState(0);
  const index = plan?.levels[level] ? level : 0;
  const rooms = plan?.levels[index] ?? [];
  const area =
    plan &&
    plan.area.toLocaleString("ru-RU", { maximumFractionDigits: 2 }) + " м²";
  const title = (
    <>
      <Scan /> Эскиз <b>{area}</b>
    </>
  );
  return (
    <aside className="sketch">
      <button
        className="sketchToggle"
        aria-expanded={expanded}
        aria-controls="drawing"
        onClick={() => expand(!expanded)}
      >
        {title}
        <ChevronDown />
      </button>
      <div id="drawing" className={expanded ? "drawing expanded" : "drawing"}>
        <h2>{title}</h2>
        {!plan ? (
          <p>Укажите площадь или обе стороны, чтобы увидеть эскиз.</p>
        ) : (
          <>
            {plan.levels.length > 1 && (
              <div className="floorChoice">
                {plan.levels.map((_, i) => (
                  <button
                    key={i}
                    aria-pressed={index === i}
                    onClick={() => select(i)}
                  >
                    {i + 1} этаж
                  </button>
                ))}
              </div>
            )}
            <div className="draftGrid">
              <div
                className="draftPlan"
                style={{ aspectRatio: plan.ratio, maxWidth: 280 * plan.ratio }}
              >
                {rooms.map((r, i) => (
                  <div
                    className="zone"
                    key={i}
                    data-type={r.type}
                    title={names[r.type] || r.type}
                    style={{
                      left: r.x * 100 + "%",
                      top: r.y * 100 + "%",
                      width: r.w * 100 + "%",
                      height: r.h * 100 + "%",
                    }}
                  >
                    <span>{i + 1}</span>
                  </div>
                ))}
              </div>
            </div>
            <ol>
              {rooms.map((r, i) => (
                <li key={i}>{names[r.type] || r.type}</li>
              ))}
            </ol>
            <small>
              {automatic ? "Комнаты подобраны автоматически. " : ""}Расположение
              условное. Стены и точные площади появятся после генерации.
            </small>
          </>
        )}
      </div>
    </aside>
  );
}
