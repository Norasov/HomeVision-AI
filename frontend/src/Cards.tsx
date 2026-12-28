import type { ReactNode } from "react";
import { useData } from "./api";
import { Cover } from "./PlanDrawing";
import type { Plan } from "./geometry";
/**
 * Карточка проекта с чертежом. В списках API плана нет, поэтому карточка запрашивает его сама.
 * shortcut: один запрос на карточку, при страницах больше десяти нужен план в самом списке.
 */
export function Card({
  href,
  path = "",
  plan: given,
  title,
  badge,
  facts,
  children,
}: {
  href: string;
  /** Адрес API, в ответе которого лежит plan. Не нужен, если план уже есть. */
  path?: string;
  plan?: Plan;
  title: string;
  badge?: string;
  facts: ReactNode[];
  children?: ReactNode;
}) {
  const q = useData(path),
    plan: Plan | undefined = given || q.data?.data?.plan;
  return (
    <article className="listing">
      <a href={href}>
        <div className={"thumb" + (q.isPending && path ? " waiting" : "")}>
          {plan?.floors?.length ? (
            <Cover plan={plan} />
          ) : (
            !q.isPending && <p>План недоступен</p>
          )}
          {badge && <span className="badge">{badge}</span>}
        </div>
        <h2>{title}</h2>
      </a>
      <Facts list={facts} />
      {children}
    </article>
  );
}
export function Facts({ list }: { list: ReactNode[] }) {
  return (
    <ul className="facts">
      {list.filter(Boolean).map((v, i) => (
        <li key={i}>{v}</li>
      ))}
    </ul>
  );
}
/** Русское число: 1 спальня, 2 спальни, 5 спален. */
export function plural(n: number, one: string, few: string, many: string) {
  const k = new Intl.PluralRules("ru").select(n);
  return n + " " + (k === "one" ? one : k === "few" ? few : many);
}
