import { catalog, choicesFor, type AppearanceChoice, type Codes } from "./appearance.ts";
import type { Plan } from "./geometry.ts";
import type { RoofType } from "./roof.ts";

/** Выбор в редакторе. В manualRoof только то, что человек изменил сам. */
export type Settings = {
  appearance: AppearanceChoice;
  manualRoof: { roofType?: RoofType; overhang?: number; rise?: number };
  light: number;
};
/** Оформление в том виде, в котором его хранит сервер. Свет — настройка просмотра, его здесь нет. */
export type SavedAppearance = AppearanceChoice &
  Codes & {
    schemaVersion: number;
    catalogVersion: number;
    appearanceSeed: number;
    roofType: RoofType;
    risePer1000: number;
    overhangMm: number;
  };

export function match(plan: Plan, choice?: AppearanceChoice) {
  return (
    choicesFor(plan, choice?.styleId ?? "legacy").find((a) => a.variantId === choice?.variantId) ??
    choicesFor(plan, "legacy")[0]
  );
}
export function roofSettings(plan: Plan, { appearance, manualRoof }: Settings) {
  const roof = match(plan, appearance).look?.roof;
  const roofType = manualRoof.roofType ?? roof?.type;
  // Уклон берётся, только если он есть у этой крыши: у плоской и вальмовой он всегда один
  const rises = risesOf(roofType);
  const rise = [manualRoof.rise, roof?.rise].find((r) => r != null && rises.includes(r)) ?? rises[0];
  return { roofType, overhang: manualRoof.overhang ?? roof?.overhang ?? 450, rise };
}
const risesOf = (type?: RoofType) => catalog.roofTypes.find((t) => t.id === type)?.risesPer1000 ?? [500];
const variantOf = ({ styleId, variantId }: AppearanceChoice) => {
  const style = catalog.styles.find((s) => s.id === styleId);
  return { style, variant: style?.variants.find((v) => v.id === variantId) };
};
/** Коды вариант задаёт целиком. Поля перечислены в порядке проверки на сервере. */
const codesOf = (v: Codes): Codes => ({
  roofMaterialId: v.roofMaterialId,
  wallMaterialId: v.wallMaterialId,
  accentMaterialId: v.accentMaterialId,
  baseMaterialId: v.baseMaterialId,
  frameId: v.frameId,
  trimId: v.trimId,
  entranceId: v.entranceId,
  lightingId: v.lightingId,
  detailVariantId: v.detailVariantId,
});

/** Поле, из-за которого запись нельзя показать. Те же правила проверяет AppearanceCatalog на сервере. */
export function wrongField(saved: SavedAppearance): keyof SavedAppearance | undefined {
  if (saved.schemaVersion !== catalog.schemaVersion) return "schemaVersion";
  if (saved.catalogVersion !== catalog.catalogVersion) return "catalogVersion";
  const { style, variant } = variantOf(saved);
  if (!style) return "styleId";
  if (!variant) return "variantId";
  const seed = saved.appearanceSeed;
  if (!Number.isInteger(seed) || seed < 0 || seed > 2147483647) return "appearanceSeed";
  const roof = catalog.roofTypes.find((t) => t.id === saved.roofType);
  if (!roof) return "roofType";
  if (!roof.risesPer1000.includes(saved.risePer1000)) return "risePer1000";
  if (!catalog.overhangsMm.includes(saved.overhangMm) || saved.overhangMm > style.maxOverhangMm)
    return "overhangMm";
  const codes = codesOf(variant);
  return (Object.keys(codes) as (keyof Codes)[]).find((k) => saved[k] !== codes[k]);
}

/** Что отправить на сервер. null — прежний вид: у квартиры и у дома, где ничего не выбрано. */
export function toSaved(plan: Plan, settings: Settings): SavedAppearance | null {
  const { styleId, variantId } = match(plan, settings.appearance);
  const { roofType, rise, overhang } = roofSettings(plan, settings);
  const { style, variant } = variantOf({ styleId, variantId });
  if (!roofType || !style || !variant || plan.mode !== "house" || !plan.site) return null;
  return {
    schemaVersion: catalog.schemaVersion,
    catalogVersion: catalog.catalogVersion,
    styleId,
    variantId,
    appearanceSeed: style.variants.indexOf(variant),
    roofType,
    risePer1000: rise,
    overhangMm: overhang,
    ...codesOf(variant),
  };
}

/** Обратно в настройки редактора. Вызывать только для записи, которую принял wrongField. */
export function fromSaved(saved: SavedAppearance): Omit<Settings, "light"> {
  const { styleId, variantId, roofType, risePer1000, overhangMm } = saved;
  const variant = variantOf(saved).variant!;
  const rises = risesOf(roofType);
  const usual = rises.includes(variant.risePer1000 ?? -1) ? variant.risePer1000 : rises[0];
  return {
    appearance: { styleId, variantId },
    manualRoof: {
      ...(roofType !== variant.roofType && { roofType }),
      ...(risePer1000 !== usual && { rise: risePer1000 }),
      ...(overhangMm !== (variant.overhangMm ?? 450) && { overhang: overhangMm }),
    },
  };
}
