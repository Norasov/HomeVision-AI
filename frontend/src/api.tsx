import { QueryClient, useQuery } from "@tanstack/react-query";
import { useState, type ReactNode } from "react";
export const base = (
  import.meta.env.VITE_API_URL || "http://localhost:5000/api/v1"
).replace(/\/$/, "");
export const cache = new QueryClient({
  defaultOptions: {
    // После обрыва сети страница не обновляется сама: свежая версия проекта закрыла бы открытый редактор
    queries: { retry: false, staleTime: 30000, refetchOnWindowFocus: false, refetchOnReconnect: false },
  },
});
export const read = (k: string, fallback: any = null) => {
  try {
    return JSON.parse(localStorage.getItem("hv." + k) || "null") ?? fallback;
  } catch {
    return fallback;
  }
};
export function save(k: string, v: unknown) {
  localStorage.setItem("hv." + k, JSON.stringify(v));
}
export const session = () =>
  JSON.parse(sessionStorage.getItem("hv.login") || "null");
export function login(data: any) {
  if (data) sessionStorage.setItem("hv.login", JSON.stringify(data));
  else sessionStorage.removeItem("hv.login");
  cache.clear();
  window.dispatchEvent(new Event("account"));
}
/** message показывается уже на новой странице: сам переход прежнее сообщение убирает. */
export function go(path: string, message?: string) {
  if (message)
    window.addEventListener("hashchange", () => notice(message), {
      once: true,
    });
  location.hash = path;
}
export function notice(detail: string) {
  window.dispatchEvent(new CustomEvent("notice", { detail }));
}
/** Ошибка ответа. По status видно, что данные устарели (409). */
export class ApiError extends Error {
  status: number;
  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}
export async function request(
  path: string,
  payload?: unknown,
  method = payload === undefined ? "GET" : "POST",
) {
  const headers: Record<string, string> = {};
  const token = session()?.token;
  if (token) headers.Authorization = "Bearer " + token;
  if (payload !== undefined) headers["Content-Type"] = "application/json";
  const pid = path.match(/^projects\/([\w-]+)/)?.[1];
  const key = pid && read("drafts", {})[pid]?.key;
  if (key) headers["X-Draft-Key"] = key;
  const r = await fetch(base + "/" + path, {
    headers,
    method,
    body: JSON.stringify(payload),
    signal: AbortSignal.timeout(22000),
  }).catch(() => {
    throw Error(
      "Нет связи с сервером. Проверьте подключение к API и повторите попытку.",
    );
  });
  const body = await r.json().catch(() => null);
  if (r.status === 401) {
    if (token) {
      login(null);
      window.dispatchEvent(new Event("expired"));
    }
    throw Error("Войдите в аккаунт, чтобы продолжить.");
  }
  const errors = Object.values(body?.errors || {})
    .flat()
    .join(" ");
  if (!r.ok || !body?.success)
    throw new ApiError(
      r.status,
      [
        r.status === 409
          ? "Данные изменились. Обновите страницу."
          : r.status === 503
            ? "Сервис временно недоступен."
            : "",
        errors || body?.message || "Не удалось выполнить запрос.",
      ]
        .join(" ")
        .trim(),
    );
  return body;
}
export const api = async (...args: Parameters<typeof request>) =>
  (await request(...args)).data;
export function useData(path: string) {
  return useQuery({
    queryKey: [path],
    queryFn: () => request(path),
    enabled: !!path,
  });
}
export function Data({
  path,
  children,
  empty = "Здесь пока ничего нет",
  loading = <p role="status">Загружаем…</p>,
}: {
  path: string;
  children: (value: any) => ReactNode;
  empty?: ReactNode;
  loading?: ReactNode;
}) {
  const [page, set] = useState(1);
  const q = useData(
    path + (path.includes("?") ? "&" : "?") + "pageNumber=" + page,
  );
  if (q.isPending) return loading;
  if (q.error)
    return (
      <div className="alert" role="alert">
        {q.error.message} <button onClick={() => q.refetch()}>Повторить</button>{" "}
        {path.startsWith("listings?") && (
          <p>
            <a href="#demo">Открыть пример квартиры без сервера →</a>
          </p>
        )}
      </div>
    );
  return (
    <>
      {Array.isArray(q.data.data) && !q.data.data.length ? (
        <div className="empty">{empty}</div>
      ) : (
        children(q.data.data)
      )}
      {q.data.totalPages > 1 && (
        <div className="row">
          <button disabled={page <= 1} onClick={() => set(page - 1)}>
            Назад
          </button>
          {page} / {q.data.totalPages}
          <button
            disabled={page >= q.data.totalPages}
            onClick={() => set(page + 1)}
          >
            Далее
          </button>
        </div>
      )}
    </>
  );
}
export function Action({
  children,
  run,
  className = "",
  disabled = false,
}: {
  children: ReactNode;
  run: () => Promise<unknown>;
  className?: string;
  disabled?: boolean;
}) {
  const [busy, set] = useState(false);
  return (
    <button
      type="button"
      className={className}
      disabled={busy || disabled}
      onClick={async () => {
        set(true);
        try {
          await run();
          await cache.invalidateQueries();
        } catch (e) {
          notice((e as Error).message);
        } finally {
          set(false);
        }
      }}
    >
      {busy ? "Подождите…" : children}
    </button>
  );
}
export async function claim(id: string) {
  await api("projects/" + id + "/claim", undefined, "POST");
  const drafts = read("drafts", {});
  delete drafts[id];
  save("drafts", drafts);
}
export async function signedIn(data: any) {
  login(data);
  for (const id of Object.keys(read("drafts", {})))
    try {
      await claim(id);
    } catch {
      notice(
        "Черновик остался на устройстве. Повторите перенос в разделе проектов.",
      );
    }
}
export const date = (s: string) => new Date(s).toLocaleDateString("ru");
export const mode = (s: string) =>
  s.toLowerCase() === "house" ? "Дом" : "Квартира";
