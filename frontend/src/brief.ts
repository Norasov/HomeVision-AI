type Wish = { type: string; count: number; floor?: number | null };
const common = ["kitchenLiving", "living", "kitchenDining", "kitchen"];
/** Большой семье нужен второй санузел. В жильё меньше 60 м² он почти никогда не помещается. */
export const needsTwoBathrooms = (residents: number, area: number) =>
  residents >= 4 && area >= 60;
/** Комнаты выбраны, но второго санузла среди них нет. Пустой список сервер заполнит сам. */
export const lacksBathroom = (rooms: Wish[], residents: number, area: number) =>
  rooms.length > 0 &&
  needsTwoBathrooms(residents, area) &&
  rooms.reduce(
    (n, r) => n + (/^(bathroom|toilet)$/.test(r.type) ? r.count : 0),
    0,
  ) < 2;
/** Комнаты, которые бывают только на одном этаже и по одной. */
export const onlyFloor = (type: string) =>
  type === "hall" ? 2 : type === "hallway" || type === "boiler" ? 1 : null;
/** Этаж, на который сервер сам ставит комнату без указанного этажа. null — он выберет любой. */
export const usualFloor = (type: string) =>
  onlyFloor(type) ?? (type === "toilet" || common.includes(type) ? 1 : null);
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
    if (rooms.some((r) => /^(corridor|hall|boiler)$/.test(r.type)))
      return "Коридор, холл и котельная бывают только в доме, уберите их из списка.";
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
  /** Пустая строка — поле площади очищено, но ещё не заполнено. */
  areaM2?: number | null | "";
  totalAreaM2?: number | null;
  widthMm?: number | null;
  lengthMm?: number | null;
};
/** Задана площадь или обе стороны. */
export const hasSize = (part: Size) =>
  !!(
    part.areaM2 ||
    part.totalAreaM2 ||
    (part.widthMm && part.lengthMm)
  );
/** Сервер принимает либо площадь, либо стороны. Отправляется то, что видно в форме: площадь, если она есть. */
export const oneSize = <T extends Size>(part: T): T =>
  part.areaM2 || part.totalAreaM2
    ? { ...part, widthMm: null, lengthMm: null }
    : "areaM2" in part
      ? { ...part, areaM2: null }
      : part;
/** Анкета помощника поверх текущей. Размер, который он не назвал, остаётся таким, как в форме. */
export function mergeBrief(form: any, brief: any) {
  const given: any = Object.fromEntries(
    Object.entries(brief).filter(([, x]) => x != null),
  );
  for (const k of ["apartment", "site", "house"]) {
    const part: Size | undefined = given[k];
    if (!part || hasSize(part)) continue;
    given[k] = { ...part };
    for (const size of ["areaM2", "totalAreaM2", "widthMm", "lengthMm"])
      if (form[k]?.[size] !== undefined) given[k][size] = form[k][size];
  }
  // Стороны с окнами человек отметил в форме, помощник о них обычно молчит.
  if (given.apartment)
    given.apartment = {
      ...given.apartment,
      windowSides: given.apartment.windowSides ?? form.apartment?.windowSides,
    };
  // «Санузел внизу и санузел наверху» помощник иногда записывает как два без этажа, и оба могут оказаться внизу.
  if (given.mode === "house" && (given.house || form.house)?.floors > 1)
    given.rooms = given.rooms?.flatMap((r: Wish) =>
      r.type === "bathroom" && !r.floor && r.count > 1
        ? [
            { ...r, count: Math.ceil(r.count / 2), floor: 1 },
            { ...r, count: Math.floor(r.count / 2), floor: 2 },
          ]
        : [r],
    );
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
/** Те же постройки, но по возможности. null — на участке ничего не просили, сад помещается всегда. */
export function asWishes(outdoor: any) {
  const objects = Object.entries<any>(outdoor || {}).filter(
    ([k, v]) => v && k !== "garden" && v.value !== 0,
  );
  return objects.length
    ? Object.fromEntries(
        objects.map(([k, v]) => [k, { ...v, required: false }]),
      )
    : null;
}
/** Стороны комнаты в метрах. Серверу уходит только площадь: форму комнаты выбирает генератор. */
type Sides = { width?: number; length?: number };
export const roomArea = ({ width, length }: Sides) =>
  width && length ? Math.round(width * length * 10) / 10 : null;
/** Сохранённые стороны, если площадь с тех пор не изменили другим способом. */
export function roomSides(sides: Sides = {}, area?: number | null): Sides {
  const own = roomArea(sides);
  return own && own !== area ? {} : sides;
}
const compass = ["north", "east", "south", "west"];
/** Стороны квартиры с окнами. Пока человек не выбирал, это все стороны, кроме входа: так же считает сервер. */
export const windowSides = (space: {
  entranceSide?: string;
  windowSides?: string[] | null;
}) =>
  space.windowSides ??
  compass.filter((s) => s !== (space.entranceSide || "south"));
/** Где эта сторона для человека, который вошёл в квартиру. */
export const sideFromEntrance = (side: string, entrance = "south") =>
  ["сторона входа", "слева от входа", "напротив входа", "справа от входа"][
    (compass.indexOf(side) - compass.indexOf(entrance) + 4) % 4
  ];
