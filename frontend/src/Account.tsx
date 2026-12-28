import { useState, useEffect } from "react";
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
    [busy, set] = useState(false),
    [info, tell] = useState("");
  const profile = page === "profile",
    reg = page === "register",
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
            {(profile || reg) && (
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
            ) : (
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
            <button className="primary" disabled={busy}>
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
            <a
              className="google"
              target="_blank"
              rel="noreferrer"
              href={base + "/auth/external/google"}
            >
              Войти через Google ↗
            </a>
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
      <Data key={tab} path={tab}>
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
              <td>{(r.averageDurationMs / 1000).toLocaleString("ru", { maximumFractionDigits: 2 })} с</td>
              <td>{r.newProjects}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
function RoomSettings({ r }: { r: any }) {
  const [data, set] = useState<Record<string, number>>({
    minAreaMm2: r.minAreaMm2,
    minWidthMm: r.minWidthMm,
    defaultAreaMm2: r.defaultAreaMm2,
  });
  return (
    <details>
      <summary>{r.name}</summary>
      <div className="row">
        {Object.entries(data).map(([k, v], i) => (
          <label key={k}>
            {
              ["Мин. площадь, мм²", "Мин. ширина, мм", "Типовая площадь, мм²"][
                i
              ]
            }
            <input
              type="number"
              value={v}
              onChange={(e) => set({ ...data, [k]: +e.target.value })}
            />
          </label>
        ))}
        <Action run={() => api("room-types/" + r.id, data, "PUT")}>
          Сохранить
        </Action>
      </div>
    </details>
  );
}
