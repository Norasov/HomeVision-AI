import { useEffect, useState } from "react";
import { createRoot } from "react-dom/client";
import { QueryClientProvider } from "@tanstack/react-query";
import { Menu, X } from "lucide-react";
import { ThemeSwitch } from "./ThemeSwitch";
import "@fontsource-variable/geologica";
import "@fontsource/cormorant-garamond/cyrillic-500.css";
import "@fontsource/cormorant-garamond/cyrillic-500-italic.css";
import "@fontsource/cormorant-garamond/latin-500.css";
import "./style.css";
import { cache, read, save, session, Data, useData } from "./api";
import { Create, Result, Preview } from "./Create";
import { Home, Viewer } from "./Viewer";
import { demo, type Room } from "./geometry";
import { Library, Project, Market, Listing } from "./Library";
import { Ready } from "./Ready";
import { Account, Admin } from "./Account";
const route = () =>
  location.hash.slice(1) || location.pathname.slice(1) || "home";
function App() {
  const [url, set] = useState(route),
    [dark, theme] = useState<boolean>(() => read("dark", false)),
    [menu, toggle] = useState(false),
    [user, account] = useState(() => session()?.user),
    [toast, say] = useState(""),
    [expired, ask] = useState(false);
  const [tour, open] = useState<{ view: number; room?: Room }>();
  const [page, id, target] = url.split("/");
  const home = page === "home";
  const query = useData(home || page === "demo" ? "demo/apartment" : "");
  const plan = query.data?.data || demo;
  useEffect(() => {
    let timer: number;
    function flash(e: Event) {
      say((e as CustomEvent).detail);
      clearTimeout(timer);
      timer = window.setTimeout(() => say(""), 6500);
    }
    function navigate(event: HashChangeEvent) {
      if (!window.dispatchEvent(new Event("leaveViewer", { cancelable: true }))) {
        history.replaceState(null, "", event.oldURL);
        return;
      }
      set(route());
      say("");
      toggle(false);
      open(undefined);
      window.scrollTo(0, 0);
    }
    function sync() {
      account(session()?.user);
    }
    function prompt() {
      ask(true);
    }
    function esc(e: KeyboardEvent) {
      if (e.key === "Escape") toggle(false);
    }
    window.addEventListener("hashchange", navigate);
    window.addEventListener("account", sync);
    window.addEventListener("notice", flash);
    window.addEventListener("expired", prompt);
    window.addEventListener("keydown", esc);
    return () => {
      clearTimeout(timer);
      window.removeEventListener("hashchange", navigate);
      window.removeEventListener("account", sync);
      window.removeEventListener("notice", flash);
      window.removeEventListener("expired", prompt);
      window.removeEventListener("keydown", esc);
    };
  }, []);
  function content() {
    switch (page) {
      case "home":
        return tour ? (
          <Viewer
            plan={plan}
            start={tour.view}
            room={tour.room}
            exit={() => open(undefined)}
          />
        ) : (
          <Home plan={plan} open={(view, room) => open({ view, room })} />
        );
      case "create":
        return <Create project={id} />;
      case "demo":
        return (
          <main className="page">
            <small>
              {query.isError ? "Локальный пример" : "Пример планировки"}
            </small>
            <h1>Квартира · 65 м²</h1>
            <Preview plan={plan} />
          </main>
        );
      case "result": {
        const run = sessionStorage.getItem("run." + id);
        return run ? (
          <Result run={JSON.parse(run)} project={target} />
        ) : (
          <Data path={"runs/" + id}>
            {(r) => <Result run={r} project={target} />}
          </Data>
        );
      }
      case "ready":
        return <Ready id={id} />;
      case "market":
        return <Market />;
      case "listing":
        return <Data path={"listings/" + id}>{(l) => <Listing l={l} />}</Data>;
      case "projects":
      case "published":
      case "incoming":
      case "outgoing":
        return <Library page={page} />;
      case "project":
        return (
          <Data path={"projects/" + id}>
            {(p) => <Project key={p.currentVersionNumber} p={p} />}
          </Data>
        );
      case "profile":
        return user ? (
          <Data path="auth/me">
            {(u) => <Account page="profile" user={u} />}
          </Data>
        ) : (
          <Account page="login" destination="profile" />
        );
      case "admin":
        if (user?.roles.some((r: string) => ["Admin", "Manager"].includes(r)))
          return <Admin />;
        break;
      case "login":
      case "register":
      case "forgot":
      case "reset-password":
      case "external-login":
        return (
          <Account
            page={page}
            destination={url.split("/").slice(1).join("/") || "projects"}
          />
        );
    }
    return (
      <div className="empty">
        <h2>Страница недоступна</h2>
        <a href="#home">На главную</a>
      </div>
    );
  }
  return (
    <div className={"app " + (dark ? "dark " : "") + (home ? "landing" : "")}>
      <header>
        <a className="logo" href="#home">
          <svg
            viewBox="0 0 44 40"
            fill="none"
            stroke="currentColor"
            strokeWidth="1.6"
          >
            <path d="M2 37V13L19 3V27L2 37M19 22L41 10V32L33 37V21" />
          </svg>
          HomeVision AI
        </a>
        <nav className={menu ? "expanded" : ""} onClick={() => toggle(false)}>
          <a href="#market">Маркетплейс</a>
          <a href="#projects">Мои проекты</a>
          {!home && <a href="#create">Создать</a>}
        </nav>
        <div className="right">
          <ThemeSwitch
            dark={dark}
            change={() => {
              theme(!dark);
              save("dark", !dark);
            }}
          />
          <a className="sign" href={user ? "#profile" : "#login"}>
            {user ? "Профиль" : "Войти"}
          </a>
          <button
            className="hamb"
            aria-label="Меню"
            aria-expanded={menu}
            onClick={() => toggle(!menu)}
          >
            {menu ? <X /> : <Menu />}
          </button>
        </div>
      </header>
      <div key={url}>{content()}</div>
      {expired && (
        <div className="modal">
          <button aria-label="Закрыть" onClick={() => ask(false)}>
            <X />
          </button>
          <Account page="login" done={() => ask(false)} />
        </div>
      )}
      {toast && (
        <button className="toast" role="status" onClick={() => say("")}>
          {toast}
          <X />
        </button>
      )}
    </div>
  );
}
createRoot(document.getElementById("root")!).render(
  <QueryClientProvider client={cache}>
    <App />
  </QueryClientProvider>,
);
