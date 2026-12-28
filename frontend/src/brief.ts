type Wish = { type: string; count: number; floor?: number | null };
const common = ["kitchenLiving", "living", "kitchenDining", "kitchen"];
/** Этаж, на который сервер сам ставит комнату без указанного этажа. null — он выберет любой. */
export const usualFloor = (type: string) =>
  type === "hall" ? 2 : type === "hallway" || common.includes(type) ? 1 : null;
/**
 * Чего не хватает списку комнат, чтобы генератор вообще мог построить план.
 * Пустой список допустим: тогда набор подбирает сервер.
 */
export function roomsProblem(rooms: Wish[], house: boolean, floors: number) {
  if (!rooms.length) return "";
  if (!house) {
    if (
      rooms.reduce((n, r) => n + (r.type === "hallway" ? r.count : 0), 0) !== 1
    )
      return "Квартире нужна ровно одна прихожая.";
    if (!rooms.some((r) => common.includes(r.type)))
      return "Добавьте кухню, гостиную или кухню-гостиную.";
    if (rooms.some((r) => r.type === "corridor" || r.type === "hall"))
      return "Коридор и холл бывают только в доме, уберите их из списка.";
    return "";
  }
  // Прихожую, холл и лестницу сервер добавляет сам, комнатами этажа они не считаются.
  const real = rooms.filter((r) => r.type !== "hallway" && r.type !== "hall"),
    level = (r: Wish) => r.floor || usualFloor(r.type) || 0,
    free = real.reduce((n, r) => n + (level(r) ? 0 : r.count), 0),
    empty = Array.from({ length: floors }, (_, i) => i + 1).filter(
      (f) => !real.some((r) => level(r) === f),
    );
  return empty.length > free
    ? `На каждом этаже нужна хотя бы одна комната. Сейчас пустует этаж ${empty.at(-1)}: добавьте на него комнату.`
    : "";
}
/**
 * Прибавляет или убирает одну комнату. floor: null — любой этаж, без него берётся последняя запись этого типа.
 * Площадь и обязательность новая запись получает от уже выбранных комнат того же типа.
 */
export function changeCount<R extends Wish>(
  rooms: R[],
  type: string,
  delta: number,
  floor?: number | null,
): R[] {
  const i = rooms
    .map(
      (r) =>
        r.type === type && (floor === undefined || (r.floor || null) === floor),
    )
    .lastIndexOf(true);
  if (i < 0) {
    if (delta < 0) return rooms;
    const like = rooms.find((r) => r.type === type);
    return [
      ...rooms,
      {
        required: true,
        ...like,
        type,
        count: 1,
        floor: floor ?? null,
      } as unknown as R,
    ];
  }
  const count = rooms[i].count + delta;
  return count > 0
    ? rooms.map((r, n) => (n === i ? { ...r, count } : r))
    : rooms.filter((_, n) => n !== i);
}
type Size = {
  areaM2?: number | null;
  totalAreaM2?: number | null;
  widthMm?: number | null;
  lengthMm?: number | null;
};
/** Сервер принимает либо площадь, либо стороны. Отправляется то, что видно в форме: площадь, если она есть. */
export const oneSize = <T extends Size>(part: T): T =>
  part.areaM2 || part.totalAreaM2
    ? { ...part, widthMm: null, lengthMm: null }
    : part;
/** Анкета помощника поверх текущей. Размер, который он не назвал, остаётся таким, как в форме. */
export function mergeBrief(form: any, brief: any) {
  const given: any = Object.fromEntries(
    Object.entries(brief).filter(([, x]) => x != null),
  );
  for (const k of ["apartment", "site", "house"]) {
    const part: Size | undefined = given[k];
    if (
      !part ||
      part.areaM2 ||
      part.totalAreaM2 ||
      (part.widthMm && part.lengthMm)
    )
      continue;
    given[k] = { ...part };
    for (const size of ["areaM2", "totalAreaM2", "widthMm", "lengthMm"])
      if (form[k]?.[size] !== undefined) given[k][size] = form[k][size];
  }
  // Без прихожей квартиру не построить, а люди о ней в сообщении не пишут.
  const rooms: Wish[] = given.rooms || [];
  given.rooms =
    given.mode === "apartment" &&
    rooms.length &&
    !rooms.some((r) => r.type === "hallway")
      ? changeCount(rooms, "hallway", 1)
      : rooms;
  return given;
}
