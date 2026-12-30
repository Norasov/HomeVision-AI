import file from "./catalog.v1.json" with { type: "json" };
import type { Scheme } from "./facade.ts";
import type { Plan } from "./geometry.ts";
import type { RoofType } from "./roof.ts";
import type { Recipe } from "./world/materials.ts";

export type StyleId = "legacy" | "modern" | "brick" | "classic" | "scandinavian" | "american" | "barnhouse";

export type AppearanceChoice = { styleId: StyleId; variantId: string };

/** Материал из общего набора и его оттенок. */
export type Finish = { material: Recipe; color?: string; roughness?: number };

/** Всё, что нужно сцене, чтобы нарисовать дом снаружи. */
export type Look = {
  scheme: Scheme;
  /** Стены. ground — отдельная отделка первого этажа двухэтажного дома, gable — торцов крыши. */
  wall: Finish;
  ground?: Finish;
  gable?: Finish;
  base: Finish;
  trim: Finish;
  /** Рейки, ставни, вставки и дерево у входа. */
  accent: Finish;
  door: Finish;
  /** Ворота гаража. Без них — как входная дверь. */
  gate?: Finish;
  /** Рамы и сколько частей по ширине и высоте даёт раскладка окна. */
  frame: string;
  grid?: [number, number];
  roof: {
    type: RoofType; rise: number; overhang: number;
    cover: Finish; edge: string; soffit: Finish;
  };
  lamp: "bar" | "lantern";
};
export type Appearance = AppearanceChoice & {
  name: string;
  /** У прежнего вида настроек нет: его рисует старая ветвь сцены. */
  look?: Look;
};

/** Коды частей фасада. По ним сохранённый дом рисуется так же, как при выборе. */
export type Codes = {
  roofMaterialId: string;
  wallMaterialId: string;
  accentMaterialId: string;
  baseMaterialId: string;
  frameId: string;
  trimId: string;
  entranceId: string;
  lightingId: string;
  detailVariantId: string;
};
type Variant = Codes & {
  id: string;
  name: string;
  /** У прежнего вида своей крыши нет. */
  roofType: RoofType | null;
  risePer1000: number | null;
  overhangMm: number | null;
};
/** Каталог общий с сервером, правится в backend/src/HomeVision.Application/Appearance. */
type Catalog = {
  schemaVersion: number;
  catalogVersion: number;
  roofTypes: { id: RoofType; name: string; risesPer1000: number[] }[];
  overhangsMm: number[];
  styles: { id: StyleId; name: string; maxOverhangMm: number; variants: Variant[] }[];
  wallMaterials: Record<string, Pick<Look, "wall" | "ground" | "gable">>;
  accentMaterials: Record<string, Finish>;
  baseMaterials: Record<string, Finish>;
  roofMaterials: Record<string, Pick<Look["roof"], "cover" | "edge" | "soffit">>;
  frames: Record<string, { color: string; grid?: [number, number] }>;
  trims: Record<string, Finish>;
  entrances: Record<string, Scheme["entrance"] & Pick<Look, "door" | "gate">>;
  lightings: Record<string, Pick<Look, "lamp">>;
  details: Record<string, Omit<Scheme, "entrance">>;
};
export const catalog = file as unknown as Catalog;

export const styles = Object.fromEntries(catalog.styles.map((s) => [s.id, s.name])) as Record<StyleId, string>;

function lookOf(v: Variant): Look | undefined {
  if (!v.roofType) return undefined;
  const { door, gate, ...entrance } = catalog.entrances[v.entranceId];
  const { color, grid } = catalog.frames[v.frameId];
  return {
    scheme: { ...catalog.details[v.detailVariantId], entrance },
    ...catalog.wallMaterials[v.wallMaterialId],
    base: catalog.baseMaterials[v.baseMaterialId],
    trim: catalog.trims[v.trimId],
    accent: catalog.accentMaterials[v.accentMaterialId],
    door,
    gate,
    frame: color,
    grid,
    roof: {
      type: v.roofType,
      rise: v.risePer1000!,
      overhang: v.overhangMm!,
      ...catalog.roofMaterials[v.roofMaterialId],
    },
    ...catalog.lightings[v.lightingId],
  };
}

/** Упорядоченный список допустимых сочетаний. Порядок определяет начальный вариант и «Другой вариант». */
const variants: Appearance[] = catalog.styles.flatMap((s) =>
  s.variants.map((v) => ({ styleId: s.id, variantId: v.id, name: v.name, look: lookOf(v) })),
);

/** Подпись по кодам из списка или версии. У прежнего вида её нет. */
export function lookName(codes?: { styleId?: string | null; variantId?: string | null } | null) {
  if (!codes?.styleId) return "";
  const v = variants.find((a) => a.styleId === codes.styleId && a.variantId === codes.variantId);
  return v ? styles[v.styleId] + " · " + v.name : "Неизвестное оформление";
}

export function choicesFor(plan: Plan, styleId: StyleId) {
  if (styleId !== "legacy" && (plan.mode !== "house" || !plan.site)) return [];
  return variants.filter(a => a.styleId === styleId);
}

export function choose(choices: Appearance[], appearanceSeed: number) {
  if (!choices.length) return undefined;
  return choices[appearanceSeed % choices.length];
}

export function nextChoice(choices: Appearance[], current: AppearanceChoice) {
  const index = choices.findIndex(a => a.variantId === current.variantId);
  for (let step = 1; step < choices.length; step++) {
    const candidate = choices[(index + step) % choices.length];
    if (candidate.variantId !== current.variantId) return candidate;
  }
  return choices[index];
}
