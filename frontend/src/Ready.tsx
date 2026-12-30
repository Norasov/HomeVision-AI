import { api, go, save, Action } from "./api";
import { Card, Facts, plural } from "./Cards";
import { ChosenLook, initial, Preview, storeProject, useLook } from "./Create";
import { roomSize, type Plan } from "./geometry";
import { toSaved } from "./savedAppearance";
import list from "./ready.json";
type Item = {
  id: string;
  title: string;
  text: string;
  /** Анкета вместе с seed: по ней сервер строит точно такой же план. */
  brief: any;
  plan: Plan;
};
/** Планы построены генератором проекта и сохранены в файл, поэтому открываются и без сервера. */
const items = list as unknown as Item[];
function facts({ brief, plan }: Item) {
  const a = brief.apartment || brief.house,
    beds = plan.floors
      .flatMap((f) => f.rooms)
      .filter((r) => /bedroom|children/.test(r.type)).length,
    out = brief.outdoor || {};
  return [
    brief.apartment ? "квартира" : "дом",
    Math.round(a.totalAreaM2 || (a.widthMm * a.lengthMm) / 1e6) + " м²",
    a.floors && plural(a.floors, "этаж", "этажа", "этажей"),
    beds > 0 && plural(beds, "спальня", "спальни", "спален"),
    out.garageSpaces && "гараж",
    out.canopySpaces && "навес",
    out.terrace && "терраса",
    out.pool && "бассейн",
  ];
}
export function ReadyCards() {
  return (
    <div className="cards">
      {items.map((v) => (
        <Card
          key={v.id}
          href={"#ready/" + v.id}
          plan={v.plan}
          title={v.title}
          facts={facts(v)}
        />
      ))}
    </div>
  );
}
export function Ready({ id }: { id?: string }) {
  const v = items.find((x) => x.id === id);
  const look = useLook(id ?? "");
  if (!v)
    return (
      <main className="page">
        <div className="lead">
          <h1>Готовые проекты</h1>
          <p>
            Дома и квартиры, которые можно сразу пройти в 3D, сохранить к себе
            или изменить под свои пожелания.
          </p>
        </div>
        <ReadyCards />
      </main>
    );
  async function keep({ brief, plan, title }: Item) {
    const run = await api("runs", brief),
      same = run.variants?.find(
        (x: any) => JSON.stringify(x.plan) === JSON.stringify(plan),
      );
    if (same)
      return storeProject({
        runId: run.id,
        variantNumber: same.number,
        title,
        appearance: look.initial ? toSaved(plan, look.initial) : null,
      });
    // Генератор на сервере обновился: молча сохранить другой план или перенести на него фасад нельзя.
    if (!run.variants?.length)
      throw Error("Сервер не смог повторить эту планировку.");
    sessionStorage.setItem("run." + run.id, JSON.stringify(run));
    go(
      "result/" + run.id,
      "Сервер построил новые варианты. Выберите подходящий" + (look.initial ? " и оформите его заново." : "."),
    );
  }
  return (
    <main className="page">
      <a href="#ready">← Готовые проекты</a>
      <h1>{v.title}</h1>
      <Facts list={facts(v)} />
      <div className="split">
        <section>
          <Preview plan={v.plan} source={{ key: `ready:${v.id}`, access: "local", initial: look.initial }} save={look.save} />
          <ChosenLook plan={v.plan} look={look.initial} />
        </section>
        <aside>
          <p>{v.text}</p>
          {v.plan.floors.map((f) => (
            <div className="rooms" key={f.number}>
              {v.plan.floors.length > 1 && <h3>{f.number} этаж</h3>}
              {f.rooms.map((r) => (
                <div className="line" key={r.id}>
                  {r.name}
                  <span>
                    <small>{roomSize(r)}</small>
                    {+(r.areaMm2 / 1e6).toFixed(1)} м²
                  </span>
                </div>
              ))}
            </div>
          ))}
          <Action className="primary" run={() => keep(v)}>
            Сохранить в мои проекты
          </Action>
          <button
            type="button"
            onClick={() => {
              // Без seed: иначе изменённая анкета повторяла бы те же случайные числа.
              save("form", { ...initial, ...v.brief, seed: "" });
              go("create");
            }}
          >
            Изменить под себя
          </button>
        </aside>
      </div>
    </main>
  );
}
