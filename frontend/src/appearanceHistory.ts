import type { Appearance } from "./appearance.ts";
import type { Plan } from "./geometry.ts";
import { fromSaved, match, toSaved, wrongField, type SavedAppearance, type Settings } from "./savedAppearance.ts";

export { match, roofSettings, type Settings } from "./savedAppearance.ts";

export type Source = {
  key: string;
  access: "local" | "read";
  /** Выбор, который страница уже запомнила. */
  initial?: Settings;
  /** Оформление с сервера. Пустое — прежний вид. */
  saved?: SavedAppearance | null;
};
export type History = {
  source: Source;
  /** Запись сделана в версии каталога, которой здесь нет. Менять её нельзя, чтобы не затереть. */
  unsupported: boolean;
  initial: Settings;
  current: Settings;
  past: Settings[];
  future: Settings[];
};

export function preset({ styleId, variantId }: Appearance, light: number): Settings {
  return { appearance: { styleId, variantId }, manualRoof: {}, light };
}
export function openHistory(plan: Plan, source: Source): History {
  const unsupported = !!source.saved && !!wrongField(source.saved);
  const given =
    source.initial ?? (source.saved && !unsupported ? { ...fromSaved(source.saved), light: 2 } : undefined);
  const a = match(plan, given?.appearance);
  const initial =
    given && a.variantId === given.appearance.variantId && a.styleId === given.appearance.styleId
      ? given
      : preset(a, 2);
  return {
    source: unsupported ? { ...source, access: "read" } : source,
    unsupported,
    initial,
    current: initial,
    past: [],
    future: [],
  };
}
export function switchSource(h: History, plan: Plan, source: Source) {
  return h.source.key === source.key && h.source.access === source.access ? h : openHistory(plan, source);
}
export function same(a: Settings, b: Settings) {
  return (
    a.appearance.styleId === b.appearance.styleId &&
    a.appearance.variantId === b.appearance.variantId &&
    a.light === b.light &&
    a.manualRoof.roofType === b.manualRoof.roofType &&
    a.manualRoof.rise === b.manualRoof.rise &&
    a.manualRoof.overhang === b.manualRoof.overhang
  );
}
export const dirty = (h: History) => !same(h.initial, h.current);
/** Есть что записать в проект. Свет в проекте не хранится, поэтому здесь не учитывается. */
export const unsaved = (plan: Plan, h: History) =>
  JSON.stringify(toSaved(plan, h.initial)) !== JSON.stringify(toSaved(plan, h.current));
/** Выбор записан: с этого момента он исходный. */
export const settle = (h: History): History => ({ ...h, initial: h.current });

export function editHistory(h: History, action: Settings | "undo" | "redo" | "reset"): History {
  if (h.source.access === "read") return h;
  const { past, current, future } = h;
  if (action === "undo")
    return !past.length
      ? h
      : {
          ...h,
          current: past[past.length - 1],
          past: past.slice(0, -1),
          future: [current, ...future],
        };
  if (action === "redo")
    return !future.length
      ? h
      : {
          ...h,
          current: future[0],
          past: [...past, current],
          future: future.slice(1),
        };
  const next = action === "reset" ? h.initial : action;
  return same(current, next) ? h : { ...h, current: next, past: [...past, current], future: [] };
}
