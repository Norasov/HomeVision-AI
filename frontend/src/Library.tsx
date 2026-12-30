import { useRef, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Check, Plus, Search, SlidersHorizontal } from "lucide-react";
import {
  Action,
  api,
  cache,
  claim,
  Data,
  date,
  go,
  mode,
  notice,
  read,
  save,
  session,
  useData,
} from "./api";
import { Card, Facts, plural } from "./Cards";
import { Preview } from "./Create";
import { lookName } from "./appearance";
import type { Settings } from "./appearanceHistory";
import { toSaved } from "./savedAppearance";
import type { SaveLook } from "./Viewer";
import type { Plan } from "./geometry";
import { ReadyCards } from "./Ready";
import { ProjectStack } from "./ProjectStack";
import { DeleteProjects } from "./DeleteProjects";
import "./market-loading.css";
const links = {
  projects: "Мои проекты",
  published: "Публикации",
  incoming: "Входящие",
  outgoing: "Исходящие",
};
export function Library({ page }: { page: string }) {
  const user = session()?.user;
  const [drafts, setDrafts] = useState(() => read("drafts", {}));
  return (
    <main className="page">
      <div className="row spread">
        <h1>{links[page as keyof typeof links]}</h1>
        <a href="#create" className="primary">
          <Plus />
          Новый проект
        </a>
      </div>
      <nav className="steps">
        {Object.entries(links).map(([k, t]) => (
          <a
            aria-current={k === page ? "page" : undefined}
            key={k}
            href={"#" + k}
          >
            {t}
          </a>
        ))}
      </nav>
      {page === "projects" && Object.keys(drafts).length > 0 && (
        <ProjectStack
          owner="drafts"
          refreshDrafts={() => setDrafts(read("drafts", {}))}
          items={Object.keys(drafts).map((id) => ({
            id,
            title: drafts[id].title,
            card: <Draft id={id} title={drafts[id].title} mine={!!user} />,
          }))}
        />
      )}
      {!user ? (
        <div className="empty">
          <h2>Ваши проекты на всех устройствах</h2>
          <p>
            Войдите, чтобы открыть сохранённые планировки, публикации и заявки.
          </p>
          <a className="primary" href={"#login/" + page}>
            Войти
          </a>{" "}
          <a href="#demo">Посмотреть пример</a>
        </div>
      ) : page === "projects" ? (
        <Data
          path="projects"
          empty="Сохраните первый вариант из результатов генерации."
        >
          {(list) => (
            <ProjectStack
              key={user.id + ":" + list[0]?.id}
              owner={user.id}
              items={list.map((p: any) => ({
                id: p.id,
                title: p.title,
                card: <Card
                  href={"#project/" + p.id}
                  path={"projects/" + p.id + "/versions/" + p.currentVersionNumber}
                  title={p.title}
                  facts={[
                    mode(p.mode),
                    lookName(p),
                    "Версия " + p.currentVersionNumber,
                    date(p.updatedAt),
                  ]}
                />,
              }))}
            />
          )}
        </Data>
      ) : page === "published" ? (
        <Mine id={user.id} />
      ) : (
        <Data key={page} path={"requests/" + page} empty="Заявок пока нет">
          {(list) =>
            list.map((r: any) => (
              <article className="request" key={r.listingId + r.buyerId}>
                <span className={"status " + r.status.toLowerCase()}>
                  {
                    (
                      {
                        pending: "На рассмотрении",
                        approved: "Одобрено",
                        rejected: "Отклонено",
                      } as Record<string, string>
                    )[r.status.toLowerCase()]
                  }
                </span>
                <a href={"#listing/" + r.listingId}>
                  <h2>{r.listingTitle}</h2>
                </a>
                <Facts list={[r.buyerName, date(r.createdAt)]} />
                {r.message && <p>{r.message}</p>}
                {page === "incoming" &&
                  r.status.toLowerCase() === "pending" && (
                    <div className="row">
                      {[true, false].map((isApproved) => (
                        <Action
                          key={String(isApproved)}
                          className={isApproved ? "primary" : ""}
                          run={() =>
                            api(
                              "listings/" +
                                r.listingId +
                                "/requests/" +
                                encodeURIComponent(r.buyerId),
                              { isApproved },
                              "PUT",
                            )
                          }
                        >
                          {isApproved ? "Одобрить" : "Отклонить"}
                        </Action>
                      ))}
                    </div>
                  )}
              </article>
            ))
          }
        </Data>
      )}
    </main>
  );
}
/** Черновик гостя: ключ доступа лежит только в этом браузере. */
function Draft({ id, title, mine }: { id: string; title: string; mine: boolean }) {
  const p = useData("projects/" + id).data?.data;
  return (
    <Card
      href={"#project/" + id}
      path={p ? "projects/" + id + "/versions/" + p.currentVersionNumber : ""}
      title={p?.title || title}
      badge="Черновик"
      facts={[lookName(p?.appearance), "Сохранён в этом браузере"]}
    >
      {mine && (
        <Action
          run={async () => {
            await claim(id);
            go("project/" + id, "Проект перенесён");
          }}
        >
          Перенести в аккаунт
        </Action>
      )}
    </Card>
  );
}
/**
 * Свои публикации. Список с сервера автора не называет, поэтому он проверяется по самой публикации.
 * Скрытых в списке нет: их добавляют номера, запомненные в этом браузере.
 * shortcut: проверяются 50 последних публикаций сайта; когда их станет больше, нужен метод API «мои публикации».
 */
async function ownListings(userId: string) {
  const ids: string[] = [
    ...read("mine." + userId, []),
    ...(await api("listings?pageSize=50")).map((l: any) => l.id),
  ];
  const all = await Promise.all(
    // Снятая публикация отвечает ошибкой: её просто нет в списке.
    [...new Set(ids)].map((i) => api("listings/" + i).catch(() => null)),
  );
  return all.filter((l) => l?.authorId === userId);
}
function Mine({ id }: { id: string }) {
  const q = useQuery({
    queryKey: ["mine", id],
    queryFn: () => ownListings(id),
  });
  if (q.isPending) return <p role="status">Загружаем…</p>;
  if (q.error)
    return (
      <div className="alert" role="alert">
        {q.error.message} <button onClick={() => q.refetch()}>Повторить</button>
      </div>
    );
  if (!q.data.length)
    return (
      <div className="empty">
        <h2>Публикаций пока нет</h2>
        <p>Откройте сохранённый проект и выберите «Опубликовать».</p>
        <a className="primary" href="#projects">
          Мои проекты
        </a>
      </div>
    );
  return (
    <div className="cards">
      {q.data.map((l) => (
        <Offer key={l.id} l={l} />
      ))}
    </div>
  );
}
/** Карточка публикации в каталоге и в списке своих работ. */
function Offer({ l }: { l: any }) {
  return (
    <Card
      href={"#listing/" + l.id}
      path={"listings/" + l.id}
      title={l.title || ""}
      badge={l.mode && price(l)}
      facts={
        l.mode
          ? [
              l.totalAreaM2 + " м²",
              plural(l.floors, "этаж", "этажа", "этажей"),
              l.bedrooms > 0 && plural(l.bedrooms, "спальня", "спальни", "спален"),
              l.hasGarage && "гараж",
              l.hasPool && "бассейн",
              lookName(l),
            ]
          : []
      }
    >
      {l.authorName && <p className="author">{l.authorName}</p>}
      {l.tags?.length > 0 && (
        <p className="tags">
          {l.tags.map((t: string) => (
            <span key={t}>{t}</span>
          ))}
        </p>
      )}
    </Card>
  );
}
function remember(id: string) {
  const k = "mine." + session().user.id;
  save(k, Array.from(new Set([id, ...read(k, [])])));
}
export function Project({ p }: { p: any }) {
  const [title, name] = useState(p.title),
    [version, set] = useState(p.currentVersionNumber);
  const path = "projects/" + p.id;
  // После 409 здесь ревизия, которую человек увидел, загрузив свежую версию
  const seen = useRef(0);
  const saveLook = (plan: Plan): SaveLook => ({
    label: "Сохранить оформление",
    hint: `Сохранение создаст новую версию, версия № ${version} останется.`,
    run: async (v: Settings) => {
      const fresh = await api(path + "/appearance-versions", {
        sourceVersionNumber: version,
        revision: Math.max(p.revision, seen.current),
        appearance: toSaved(plan, v),
      });
      notice("Оформление сохранено: версия № " + fresh.currentVersionNumber);
      await cache.invalidateQueries();    // с новой версией страница откроется заново
    },
    refresh: async () => {
      const fresh = await api(path);
      seen.current = fresh.revision;
      return { number: fresh.currentVersionNumber, plan: fresh.plan, appearance: fresh.appearance };
    },
  });
  return (
    <main className="page">
      <h1>{p.title}</h1>
      <div className="split">
        <section>
          <Data key={version} path={path + "/versions/" + version}>
            {(v) => <Preview plan={v.plan} source={{ key: `project:${p.id}:${version}`, access: "local", saved: v.appearance }} save={saveLook(v.plan)} />}
          </Data>
        </section>
        <aside>
          <h2>Версии</h2>
          <Data path={path + "/versions"}>
            {(a) => (
              <div className="row">
                {a.map((v: any) => (
                  <button
                    aria-pressed={version === v.number}
                    key={v.number}
                    onClick={() => set(v.number)}
                  >
                    {["№ " + v.number, date(v.createdAt), lookName(v)].filter(Boolean).join(" · ")}
                  </button>
                ))}
              </div>
            )}
          </Data>
          <a href={"#create/" + p.id}>＋ Новая версия</a>
          <label>
            Название
            <input value={title} onChange={(e) => name(e.target.value)} />
          </label>
          <div className="row">
            <Action
              disabled={!title.trim() || title === p.title}
              run={async () => {
                await api(path, { title, revision: p.revision }, "PUT");
                notice("Название обновлено");
              }}
            >
              Переименовать
            </Action>
            <DeleteProjects projects={[p]} />
          </div>
          {session() ? (
            <details>
              <summary>Опубликовать версию № {version}</summary>
              <Publish projectId={p.id} versionNumber={version} title={title} />
            </details>
          ) : (
            <a href={"#login/project/" + p.id}>Войти для публикации →</a>
          )}
        </aside>
      </div>
    </main>
  );
}
function Publish({ listing, projectId, versionNumber, title }: any) {
  const [t, name] = useState(title),
    [description, describe] = useState(listing?.description || ""),
    [terms, termsSet] = useState(listing?.terms || ""),
    [tags, tag] = useState(listing?.tags.join(", ") || "");
  return (
    <div className="stack">
      <label>
        Заголовок
        <input value={t} onChange={(e) => name(e.target.value)} />
      </label>
      <label>
        Описание
        <textarea
          value={description}
          onChange={(e) => describe(e.target.value)}
        />
      </label>
      <label>
        Условия
        <textarea value={terms} onChange={(e) => termsSet(e.target.value)} />
      </label>
      <label>
        Метки через запятую
        <input value={tags} onChange={(e) => tag(e.target.value)} />
      </label>
      <Action
        className="primary"
        disabled={!t.trim()}
        run={async () => {
          const a = await api(
            listing ? "listings/" + listing.id : "listings",
            {
              title: t,
              description,
              terms,
              tags: tags
                .split(",")
                .map((s: string) => s.trim())
                .filter(Boolean),
              projectId,
              versionNumber,
            },
            listing ? "PUT" : "POST",
          );
          remember(a.id);
          notice(listing ? "Сохранено" : "Опубликовано");
          go("listing/" + a.id);
        }}
      >
        {listing ? "Сохранить" : "Опубликовать бесплатно"}
      </Action>
    </div>
  );
}
const price = (l: any) =>
  l.price ? l.price.toLocaleString("ru") + " " + l.currency : "Бесплатно";
function MarketSkeleton() {
  return (
    <div className="cards marketSkeleton" role="status" aria-label="Загружаем проекты">
      {Array.from({ length: 6 }, (_, i) => (
        <div className="listing" key={i} aria-hidden="true">
          <div className="thumb" />
          <div className="placeholderLine" />
          <div className="placeholderLine" />
        </div>
      ))}
    </div>
  );
}
export function Market() {
  const [filters, set] = useState<Record<string, string>>({}),
    [query, search] = useState("");
  const tags = useData("tags");
  function field(k: string) {
    return {
      value: filters[k] || "",
      onChange: (e: any) => set({ ...filters, [k]: e.target.value }),
    };
  }
  function apply(next: Record<string, string>) {
    set(next);
    search(
      new URLSearchParams(
        Object.entries(next).filter(([, v]) => v !== ""),
      ).toString(),
    );
  }
  const path = "listings?" + query,
    chosen = Object.values(filters).some(Boolean);
  return (
    <main className="page">
      <div className="lead">
        <h1>Маркетплейс</h1>
        <p>
          Готовые планировки домов и квартир. Каждую можно посмотреть в 3D,
          пройти изнутри и скопировать в свои проекты.
        </p>
      </div>
      <form
        className="filters"
        onSubmit={(e) => {
          e.preventDefault();
          apply(filters);
        }}
      >
        <div className="searchbar">
          <label>
            <Search />
            <input
              aria-label="Название"
              placeholder="Поиск по названию"
              {...field("title")}
            />
          </label>
          <select aria-label="Тип" {...field("mode")}>
            <option value="">Дома и квартиры</option>
            <option value="house">Дома</option>
            <option value="apartment">Квартиры</option>
          </select>
          <select aria-label="Стоимость" {...field("isFree")}>
            <option value="">Любая цена</option>
            <option value="true">Бесплатно</option>
            <option value="false">Платно</option>
          </select>
          <button className="primary">Найти</button>
        </div>
        <details>
          <summary>
            <SlidersHorizontal /> Размеры, гараж, бассейн и метки
          </summary>
          <div className="row">
            {Object.entries({
              minAreaM2: "От, м²",
              maxAreaM2: "До, м²",
              minBedrooms: "Спален от",
              floors: "Этажи",
              maxWidthMm: "Ширина до, мм",
              maxLengthMm: "Длина до, мм",
            }).map(([k, t]) => (
              <label key={k}>
                {t}
                <input type="number" min={1} {...field(k)} />
              </label>
            ))}
            <label>
              Метка
              <input list="tags" {...field("tag")} />
              <datalist id="tags">
                {tags.data?.data?.map((s: string) => (
                  <option key={s}>{s}</option>
                ))}
              </datalist>
            </label>
            {["hasGarage", "hasPool"].map((k, i) => (
              <label key={k} className="check">
                <input
                  type="checkbox"
                  checked={!!filters[k]}
                  onChange={(e) =>
                    set({ ...filters, [k]: e.target.checked ? "true" : "" })
                  }
                />
                {i ? "Бассейн" : "Гараж"}
              </label>
            ))}
          </div>
        </details>
        {(chosen || query) && (
          <button type="button" className="link" onClick={() => apply({})}>
            Сбросить фильтры
          </button>
        )}
      </form>
      <Data
        key={path}
        path={path}
        loading={<MarketSkeleton />}
        empty="По этим параметрам пока нет проектов. Попробуйте сбросить фильтры."
      >
        {(list) => (
          <div className="cards marketOffers">
            {list.map((l: any) => (
              <Offer key={l.id} l={l} />
            ))}
          </div>
        )}
      </Data>
      {!query && (
        <section className="ready">
          <h2>Готовые проекты HomeVision</h2>
          <ReadyCards />
        </section>
      )}
    </main>
  );
}
export function Listing({ l }: { l: any }) {
  const [w, width] = useState(20),
    [h, height] = useState(30),
    [fit, show] = useState(""),
    [message, set] = useState(""),
    [cost, charge] = useState(l.price),
    [currency, unit] = useState(l.currency);
  const user = session()?.user,
    path = "listings/" + l.id,
    owner = user && user.id === l.authorId;
  return (
    <main className="page">
      <a href="#market">← Маркетплейс</a>
      <h1>{l.title}</h1>
      <Facts
        list={[
          mode(l.mode),
          l.totalAreaM2 && l.totalAreaM2 + " м²",
          l.floors && plural(l.floors, "этаж", "этажа", "этажей"),
          l.bedrooms > 0 && plural(l.bedrooms, "спальня", "спальни", "спален"),
          l.hasGarage && "гараж",
          l.hasPool && "бассейн",
          lookName(l),
        ]}
      />
      <div className="split">
        <section>
          {l.plan?.floors?.length ? (
            <Preview plan={l.plan} source={{ key: `listing:${l.id}`, access: "read", saved: l.appearance }} />
          ) : (
            <p>План недоступен</p>
          )}
        </section>
        <aside>
          <h2 className="price">{price(l)}</h2>
          {l.authorName && <p className="author">Автор — {l.authorName}</p>}
          {l.description && <p>{l.description}</p>}
          {l.terms && (
            <p className="terms">
              <Check /> {l.terms}
            </p>
          )}
          {l.tags.length > 0 && (
            <p className="tags">
              {l.tags.map((t: string) => (
                <span key={t}>{t}</span>
              ))}
            </p>
          )}
          {!user ? (
            <a className="primary" href={"#login/listing/" + l.id}>
              Войти для копирования
            </a>
          ) : (
            <Action
              className="primary"
              run={async () => {
                const p = await api(path + "/copy", undefined, "POST");
                go("project/" + p.id);
              }}
            >
              Скопировать в проекты
            </Action>
          )}
          {user && !owner && !!l.price && (
            <details>
              <summary>Запросить доступ</summary>
              <textarea
                placeholder="Сообщение автору"
                value={message}
                onChange={(e) => set(e.target.value)}
              />
              <Action
                run={async () => {
                  await api(path + "/requests", { message });
                  go("outgoing");
                }}
              >
                Отправить заявку
              </Action>
            </details>
          )}
          {l.mode.toLowerCase() === "house" && (
            <details>
              <summary>Поместится ли на мой участок?</summary>
              <div className="pair">
                <label>
                  Ширина, м
                  <input
                    type="number"
                    value={w}
                    onChange={(e) => {
                      width(+e.target.value);
                      show("");
                    }}
                  />
                </label>
                <label>
                  Длина, м
                  <input
                    type="number"
                    value={h}
                    onChange={(e) => {
                      height(+e.target.value);
                      show("");
                    }}
                  />
                </label>
              </div>
              <Action
                run={async () => {
                  const r = await api(path + "/fit-check", {
                    widthMm: Math.round(w * 1000),
                    lengthMm: Math.round(h * 1000),
                  });
                  show(
                    r.fits
                      ? r.isRotated
                        ? "Да, с поворотом"
                        : "Да, поместится"
                      : "Не поместится",
                  );
                }}
              >
                Проверить
              </Action>
              <p role="status">{fit}</p>
            </details>
          )}
          {owner && (
            <details
              onToggle={(e) => {
                if (e.currentTarget.open) remember(l.id);
              }}
            >
              <summary>Управление публикацией</summary>
              <Publish listing={l} title={l.title} />
              {user.isVerified && (
                <>
                  <div className="pair">
                    <label>
                      Цена
                      <input
                        type="number"
                        min={0}
                        value={cost}
                        onChange={(e) => charge(+e.target.value)}
                      />
                    </label>
                    <label>
                      Валюта
                      <input
                        maxLength={3}
                        value={currency}
                        onChange={(e) => unit(e.target.value.toUpperCase())}
                      />
                    </label>
                  </div>
                  <Action
                    run={() =>
                      api(path + "/price", { price: cost, currency }, "PUT")
                    }
                  >
                    Обновить цену
                  </Action>
                </>
              )}
              <Action
                run={async () => {
                  if (confirm("Снять публикацию?")) {
                    await api(path, undefined, "DELETE");
                    const k = "mine." + user.id;
                    save(
                      k,
                      read(k, []).filter((id: string) => id !== l.id),
                    );
                    go("published");
                  }
                }}
              >
                Снять публикацию
              </Action>
            </details>
          )}
          {user?.roles.some((r: string) =>
            ["Admin", "Manager"].includes(r),
          ) && (
            <Action
              run={() =>
                api(
                  path + "/visibility",
                  { isVisible: l.status.toLowerCase() !== "published" },
                  "PUT",
                )
              }
            >
              {l.status.toLowerCase() === "published" ? "Скрыть" : "Показать"}
            </Action>
          )}
        </aside>
      </div>
    </main>
  );
}
