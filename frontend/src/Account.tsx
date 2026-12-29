import { useState, useEffect } from "react";
import { AuthField } from "./AuthField";
import {
  date,
  api,
  base,
  session,
  login,
  signedIn,
  Data,
  Action,
  go,
  notice,
  useData,
} from "./api";
const titles: Record<string, string> = {
  login: "Вход",
  register: "Регистрация",
  forgot: "Сброс пароля",
  "reset-password": "Новый пароль",
  "external-login": "Вход через Google",
  profile: "Мой профиль",
};
export function Account({
  page,
  destination = "projects",
  done,
  user,
}: {
  page: string;
  destination?: string;
  done?: () => void;
  user?: any;
}) {
  const [error, warn] = useState(""),
    [ready, allowSubmit] = useState(false),
    [busy, set] = useState(false),
    [info, tell] = useState("");
  const profile = page === "profile",
    reg = page === "register",
    feedback = reg || page === "login",
    forgot = page === "forgot",
    reset = page === "reset-password",
    external = page === "external-login";
  const query = new URLSearchParams(location.search);
  async function submit(data: Record<string, string>) {
    set(true);
    warn("");
    try {
      if (profile) {
        const u = await api("auth/me/profile", data, "PUT");
        login({ ...session(), user: u });
        notice("Профиль сохранён");
        return;
      }
      if (forgot) {
        await api("auth/forgot-password", data);
        tell(
          "Если аккаунт существует, на почту придёт ссылка для сброса пароля.",
        );
        return;
      }
      if (reset) {
        await api("auth/reset-password", {
          userId: query.get("userId"),
          token: query.get("token"),
          newPassword: data.password,
        });
        history.replaceState(null, "", "/");
        go("login");
        notice("Пароль изменён");
        return;
      }
      if (reg) await api("auth/register", data);
      if (external && !query.get("code"))
        throw Error(
          query.get("error") === "email-taken"
            ? "Эта почта уже занята. Войдите по паролю."
            : "Google недоступен или вход отменён. Войдите по паролю.",
        );
      await signedIn(
        external
          ? await api("auth/external/exchange", { code: query.get("code") })
          : await api("auth/login", {
              email: data.email,
              password: data.password,
            }),
      );
      if (external) history.replaceState(null, "", "/");
      if (done) done();
      else go(destination || "projects");
    } catch (e) {
      warn((e as Error).message);
    } finally {
      set(false);
    }
  }
  const [google, offer] = useState(false);
  useEffect(() => {
    if (page !== "login") return;
    // Настроенный вход отвечает переадресацией на Google, ненастроенный — ошибкой 503: тогда кнопки нет.
    fetch(base + "/auth/external/google", { redirect: "manual" })
      .then((r) => offer(r.type === "opaqueredirect"))
      .catch(() => offer(false));
  }, [page]);
  useEffect(() => {
    if (external) submit({});
  }, []);
  return (
    <main className="account">
      <section>
        <h1>{titles[page]}</h1>
        {info ? (
          <p role="status">{info}</p>
        ) : external ? (
          <p>{busy ? "Завершаем вход…" : ""}</p>
        ) : (
          <form
            className={feedback ? "authFeedback" : undefined}
            onChange={(e) => {
              if (!feedback) return;
              warn("");
              allowSubmit(e.currentTarget.matches(":valid"));
            }}
            onSubmit={(e) => {
              e.preventDefault();
              submit(
                Object.fromEntries(new FormData(e.currentTarget)) as Record<
                  string,
                  string
                >,
              );
            }}
          >
            {feedback && (
              <>
                {reg && <AuthField name="fullName" register />}
                <AuthField name="email" register={reg} />
                <AuthField name="password" register={reg} />
              </>
            )}
            {profile && (
              <label>
                Имя и фамилия
                <input
                  required
                  name="fullName"
                  autoComplete="name"
                  defaultValue={user?.fullName}
                  maxLength={100}
                />
              </label>
            )}
            {profile ? (
              <>
                <p>
                  {user.email} ·{" "}
                  {user.isVerified ? "Подтверждённый автор" : "Пользователь"}
                </p>
                <label>
                  Имя автора
                  <input name="displayName" defaultValue={user.displayName} />
                </label>
                <label>
                  О себе
                  <textarea name="bio" defaultValue={user.bio} />
                </label>
              </>
            ) : !feedback && (
              <>
                {!reset && (
                  <label>
                    Электронная почта
                    <input
                      name="email"
                      type="email"
                      autoComplete="email"
                      required
                    />
                  </label>
                )}
                {!forgot && (
                  <label>
                    Пароль
                    <input
                      type="password"
                      name="password"
                      autoComplete={
                        reg || reset ? "new-password" : "current-password"
                      }
                      required
                    />
                  </label>
                )}
              </>
            )}
            <button className="primary" disabled={busy || (feedback && !ready)}>
              {busy
                ? "Подождите…"
                : profile
                  ? "Сохранить"
                  : reg
                    ? "Создать аккаунт"
                    : forgot
                      ? "Отправить ссылку"
                      : reset
                        ? "Изменить пароль"
                        : "Войти"}
            </button>
          </form>
        )}
        {error && (
          <p className="alert" role="alert">
            {error}
          </p>
        )}
        {profile ? (
          <div className="row">
            {user.roles.some((r: string) =>
              ["Admin", "Manager"].includes(r),
            ) && <a href="#admin">Управление</a>}
            <button
              onClick={() => {
                login(null);
                go("home");
              }}
            >
              Выйти
            </button>
          </div>
        ) : page === "login" && !done ? (
          <>
            {google && (
              <a
                className="google"
                target="_blank"
                rel="noreferrer"
                href={base + "/auth/external/google"}
              >
                Войти через Google ↗
              </a>
            )}
            <div className="row spread">
              <a href="#forgot">Забыли пароль?</a>
              <a href={"#register/" + destination}>Регистрация</a>
            </div>
          </>
        ) : (
          !done && <a href={"#login/" + destination}>Вернуться ко входу</a>
        )}
      </section>
    </main>
  );
}
export function Admin() {
  const admin = session()?.user.roles.includes("Admin");
  const [tab, open] = useState("admin/reports"),
    [id, set] = useState("");
  return (
    <main className="page">
      <h1>Управление</h1>
      <div className="steps">
        {Object.entries({
          "admin/reports": "Статистика",
          ...(admin
            ? { "admin/users": "Пользователи", "room-types": "Типы комнат" }
            : {}),
        }).map(([k, t]) => (
          <button key={k} aria-pressed={k === tab} onClick={() => open(k)}>
            {t}
          </button>
        ))}
      </div>
      {tab === "admin/reports" && (
        <>
          <Totals admin={admin} />
          <Today />
        </>
      )}
      <Data
        key={tab}
        path={tab}
        empty={
          tab === "admin/reports"
            ? `Отчёт за прошедшие сутки сервер готовит ночью, в ${local("02:30")}. В это время он должен работать.`
            : undefined
        }
      >
        {(rows) =>
          tab === "admin/reports" ? (
            <Reports rows={rows} />
          ) : (
            rows.map((r: any) =>
              tab === "admin/users" ? (
                <details key={r.id}>
                  <summary>
                    <strong>{r.fullName}</strong> {r.email}
                    <span className="tags">
                      {r.roles.map((t: string) => (
                        <span key={t}>{t}</span>
                      ))}
                      {r.isVerified && <span>Подтверждённый автор</span>}
                    </span>
                  </summary>
                  <div className="row">
                    {["Customer", "Manager", "Admin"].map((role) => (
                      <Action
                        key={role}
                        run={async () => {
                          const roles = r.roles.includes(role)
                            ? r.roles.filter((a: string) => a !== role)
                            : [...r.roles, role];
                          if (confirm("Применить роли " + roles.join(", ") + "?"))
                            await api(
                              tab + "/" + r.id + "/roles",
                              { roles },
                              "PUT",
                            );
                        }}
                      >
                        {r.roles.includes(role) ? "Убрать " : "Дать "}
                        {role}
                      </Action>
                    ))}
                    <Action
                      run={() =>
                        api(
                          tab + "/" + r.id + "/verification",
                          { isVerified: !r.isVerified },
                          "PUT",
                        )
                      }
                    >
                      {r.isVerified
                        ? "Снять подтверждение"
                        : "Подтвердить автора"}
                    </Action>
                  </div>
                </details>
              ) : (
                <RoomSettings r={r} key={r.id} />
              ),
            )
          )
        }
      </Data>
      <form
        className="moderation"
        onSubmit={(e) => {
          e.preventDefault();
          go("listing/" + encodeURIComponent(id.trim()));
        }}
      >
        <label>
          Модерация публикации
          <input
            placeholder="Идентификатор из адреса страницы"
            value={id}
            onChange={(e) => set(e.target.value)}
          />
        </label>
        <button disabled={!id.trim()}>Открыть</button>
      </form>
    </main>
  );
}
/** Отчёты по дням: столбик показывает число запусков относительно самого загруженного дня. */
/** Сервер считает сутки по UTC, а человеку показываем его время. */
const local = (utc: string) =>
  new Date("2026-01-01T" + utc + "Z").toLocaleTimeString("ru", {
    hour: "2-digit",
    minute: "2-digit",
  });
const seconds = (ms: number) =>
  (ms / 1000).toLocaleString("ru", { maximumFractionDigits: 2 }) + " с";
function Today() {
  const q = useData("admin/reports/today"),
    r = q.data?.data;
  if (!r) return null;
  return (
    <>
      <h2>Сегодня, с {local("00:00")}</h2>
      <dl className="totals">
        {Object.entries({
          Запуски: r.runs,
          Успешно: r.succeeded,
          Конфликты: r.conflicts,
          "Не найдено": r.notFound,
          "Среднее время": seconds(r.averageDurationMs),
          "Новые проекты": r.newProjects,
        }).map(([name, value]) => (
          <div key={name}>
            <dt>{name}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>
      <h2>По дням</h2>
    </>
  );
}
/** Сколько всего записей сейчас. Скрытые публикации сервер в списке не считает. */
function Totals({ admin }: { admin: boolean }) {
  return (
    <dl className="totals">
      {admin && <Total name="Пользователи" path="admin/users?pageSize=1" />}
      <Total name="Публикации" path="listings?pageSize=1" />
      <Total name="Дома" path="listings?pageSize=1&mode=house" />
      <Total name="Квартиры" path="listings?pageSize=1&mode=apartment" />
      <Total name="Платные" path="listings?pageSize=1&isFree=false" />
    </dl>
  );
}
function Total({ name, path }: { name: string; path: string }) {
  const q = useData(path);
  return (
    <div>
      <dt>{name}</dt>
      <dd>{q.data?.totalRecords?.toLocaleString("ru") ?? "—"}</dd>
    </div>
  );
}
function Reports({ rows }: { rows: any[] }) {
  const most = Math.max(1, ...rows.map((r) => r.runs));
  return (
    <div className="scroll">
      <table>
        <thead>
          <tr>
            {["День", "Запуски", "Успешно", "Конфликты", "Не найдено", "Среднее время", "Новые проекты"].map((t) => (
              <th key={t}>{t}</th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((r) => (
            <tr key={r.date}>
              <th>{date(r.date)}</th>
              <td>
                <i style={{ width: (r.runs / most) * 90 }} />
                {r.runs}
              </td>
              <td>{r.succeeded}</td>
              <td>{r.conflicts}</td>
              <td>{r.notFound}</td>
              <td>{seconds(r.averageDurationMs)}</td>
              <td>{r.newProjects}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
/** Человек вводит метры, сервер хранит миллиметры. */
const sizes = [
  ["minAreaMm2", "Мин. площадь, м²", 1e6],
  ["minWidthMm", "Мин. ширина, м", 1e3],
  ["defaultAreaMm2", "Типовая площадь, м²", 1e6],
] as const;
function RoomSettings({ r }: { r: any }) {
  const [data, set] = useState<Record<string, number>>(
    Object.fromEntries(sizes.map(([k, , unit]) => [k, r[k] / unit])),
  );
  return (
    <details>
      <summary>{r.name}</summary>
      <div className="row">
        {sizes.map(([k, name]) => (
          <label key={k}>
            {name}
            <input
              type="number"
              min="0"
              step="any"
              value={data[k]}
              onChange={(e) => set({ ...data, [k]: +e.target.value })}
            />
          </label>
        ))}
        <Action
          run={() =>
            api(
              "room-types/" + r.id,
              Object.fromEntries(
                sizes.map(([k, , unit]) => [k, Math.round(data[k] * unit)]),
              ),
              "PUT",
            )
          }
        >
          Сохранить
        </Action>
      </div>
    </details>
  );
}
