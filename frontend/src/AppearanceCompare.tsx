import { useState } from "react";
import { styles } from "./appearance";
import { match, roofSettings, type Settings } from "./appearanceHistory";
import type { Plan } from "./geometry";
import { houseRoof, roofNames, type RoofModel } from "./roof";

export type Series = {
  id: number;
  angle: number;
  items: Settings[];
  images: string[];
  bounds: RoofModel["bounds"];
  light: number;
};
export type Capture = {
  series: Series;
  finish: (image?: string) => void;
};

export function seriesFor(plan: Plan, items: Settings[], id: number, angle: number, light: number): Series {
  const roofs = items.map((item) => {
    const r = roofSettings(plan, item);
    // Для прежнего вида берём верхнюю оценку высоты.
    return houseRoof(
      plan,
      r.roofType ?? "gable",
      r.overhang,
      r.roofType ? r.rise : 800,
      item.appearance.styleId === "barnhouse",
    )!.bounds;
  });
  const bounds = roofs.reduce((a, b) => ({
    west: Math.min(a.west, b.west),
    east: Math.max(a.east, b.east),
    north: Math.min(a.north, b.north),
    south: Math.max(a.south, b.south),
    top: Math.max(a.top, b.top),
    bottom: Math.min(a.bottom, b.bottom),
  }));
  return { id, angle, items, light, bounds, images: [] };
}
export function caption(plan: Plan, s: Settings) {
  const a = match(plan, s.appearance),
    r = roofSettings(plan, s);
  return [styles[a.styleId], a.name, r.roofType && roofNames[r.roofType]].filter(Boolean).join(" · ");
}
export function AppearanceCompare({
  plan,
  series,
  turn,
  choose,
  close,
}: {
  plan: Plan;
  series: Series;
  turn: () => void;
  choose: (v: Settings) => void;
  close: () => void;
}) {
  const [index, set] = useState(0);
  return (
    <dialog
      ref={(node) => {
        if (node && !node.open) node.showModal();
      }}
      onCancel={close}
      className="comparisons"
      aria-label="Сравнение фасадов"
    >
      <header>
        <strong>Сравнение фасадов</strong>
        <button onClick={turn}>Сменить ракурс</button>
        <button onClick={close}>К редактору</button>
      </header>
      <div>
        {series.items.map((v, i) => (
          <article key={i} className={index === i ? "active" : ""}>
            <img src={series.images[i]} alt={caption(plan, v)} />
            <p>{caption(plan, v)}</p>
            <button onClick={() => choose(v)}>Выбрать</button>
          </article>
        ))}
      </div>
      <footer>
        <button disabled={!index} onClick={() => set(index - 1)}>
          Предыдущий
        </button>
        {index + 1} / {series.items.length}
        <button disabled={index === series.items.length - 1} onClick={() => set(index + 1)}>
          Следующий
        </button>
      </footer>
    </dialog>
  );
}
