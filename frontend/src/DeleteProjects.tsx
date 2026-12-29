import { useEffect, useRef, useState } from "react";
import { Trash2 } from "lucide-react";
import { api, cache, go, notice, read, save, session } from "./api";
import "./delete-projects.css";

type Project = { id: string; title: string };
const holdMs = 1500;

export function DeleteProjects({
  projects,
  onDeleted,
}: {
  projects: Project[];
  onDeleted?: (ids: string[]) => void;
}) {
  // Состав группы фиксируется при открытии подтверждения.
  const [targets, setTargets] = useState<Project[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const dialog = useRef<HTMLDialogElement>(null);
  const button = useRef<HTMLButtonElement>(null);
  const active = useRef<number | string | null>(null);
  const frame = useRef(0);
  const compact = !!onDeleted;

  function reset() {
    active.current = null;
    cancelAnimationFrame(frame.current);
    button.current?.style.setProperty("--held", "0");
  }
  useEffect(() => {
    if (!targets.length) return;
    dialog.current?.showModal();
    window.addEventListener("blur", reset);
    document.addEventListener("visibilitychange", reset);
    window.addEventListener("hashchange", reset);
    return () => {
      reset();
      window.removeEventListener("blur", reset);
      document.removeEventListener("visibilitychange", reset);
      window.removeEventListener("hashchange", reset);
    };
  }, [targets]);

  async function remove() {
    setBusy(true);
    setError("");
    const deleted: string[] = [];
    const owner = session()?.user?.id;
    let failure = "";
    for (const project of targets) {
      try {
        await api("projects/" + project.id, undefined, "DELETE");
        deleted.push(project.id);
      } catch (e) {
        failure =
          "Не удалось удалить «" + project.title + "». " + (e as Error).message;
        break;
      }
    }
    if (!deleted.length) {
      reset();
      setError(failure);
      setBusy(false);
      return;
    }
    const drafts = read("drafts", {});
    for (const id of deleted) delete drafts[id];
    save("drafts", drafts);
    for (const scope of ["drafts", owner].filter(Boolean)) {
      const key = "favorites." + scope;
      const favorites: string[] = read(key, []);
      save(
        key,
        favorites.filter((id) => !deleted.includes(id)),
      );
    }
    const message =
      targets.length === 1
        ? "Проект удалён"
        : `Удалено ${deleted.length} из ${targets.length}. ${failure}`;
    const current = dialog.current?.open;
    dialog.current?.close();
    setBusy(false);
    if (current) {
      if (onDeleted) {
        onDeleted(deleted);
        notice(message);
      } else go("projects", message);
    }
    await cache.invalidateQueries({
      predicate: (q) =>
        deleted.includes(String(q.queryKey[0]).split("/")[1]) &&
        String(q.queryKey[0]).startsWith("projects/"),
      refetchType: "none",
    });
    await cache.invalidateQueries({
      predicate: (q) => String(q.queryKey[0]).startsWith("projects?"),
    });
  }

  function start(input: number | string) {
    if (busy || active.current !== null || !dialog.current?.open) return;
    active.current = input;
    const began = performance.now();
    function advance() {
      if (active.current !== input || !dialog.current?.open || document.hidden)
        return reset();
      const fraction = Math.min((performance.now() - began) / holdMs, 1);
      button.current?.style.setProperty("--held", String(fraction));
      if (fraction < 1) frame.current = requestAnimationFrame(advance);
      else {
        active.current = null;
        void remove();
      }
    }
    frame.current = requestAnimationFrame(advance);
  }
  const label = (
    <>
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <circle cx="12" cy="12" r="10" opacity=".25" />
        <circle cx="12" cy="12" r="10" pathLength="1" strokeDasharray="1" />
      </svg>
      {busy ? "Удаляем…" : "Удерживайте 1,5 с"}
      <Trash2 aria-hidden="true" />
    </>
  );
  return (
    <>
      <button
        type="button"
        className="deleteProjects"
        title="Удалить"
        aria-label={compact ? "Удалить выбранные проекты" : "Удалить проект"}
        disabled={!projects.length}
        onClick={() => {
          setError("");
          setTargets(projects);
        }}
      >
        <Trash2 />
        {!compact && "Удалить"}
      </button>
      {!!targets.length && (
        <dialog
          ref={dialog}
          className="deleteDialog"
          aria-labelledby="deleteTitle"
          onCancel={(e) => {
            reset();
            if (busy) e.preventDefault();
          }}
          onClose={() => {
            reset();
            setTargets([]);
          }}
        >
          <h2 id="deleteTitle">
            {targets.length === 1 ? "Удалить проект?" : "Удалить проекты?"}
          </h2>
          <ul>
            {targets.map((p) => (
              <li key={p.id}>{p.title}</li>
            ))}
          </ul>
          <p>Все версии будут удалены без возможности восстановления.</p>
          <button
            ref={button}
            type="button"
            className="deleteHold"
            disabled={busy}
            onPointerDown={(e) => {
              if (!e.isPrimary || e.button !== 0) return;
              e.currentTarget.setPointerCapture(e.pointerId);
              start(e.pointerId);
            }}
            onPointerMove={(e) => {
              if (active.current !== e.pointerId) return;
              const r = e.currentTarget.getBoundingClientRect();
              if (
                !e.buttons ||
                e.clientX < r.left ||
                e.clientX > r.right ||
                e.clientY < r.top ||
                e.clientY > r.bottom
              )
                reset();
            }}
            onPointerUp={reset}
            onPointerCancel={reset}
            onLostPointerCapture={reset}
            onContextMenu={(e) => e.preventDefault()}
            onKeyDown={(e) => {
              if (e.key === " " || e.key === "Enter") {
                e.preventDefault();
                if (!e.repeat) start(e.key);
              }
            }}
            onKeyUp={(e) => {
              if (active.current === e.key) reset();
            }}
            onBlur={reset}
          >
            <span>{label}</span>
            <span aria-hidden="true">{label}</span>
          </button>
          {error && <p role="alert">{error}</p>}
          <button
            type="button"
            className="deleteCancel"
            disabled={busy}
            onClick={() => dialog.current?.close()}
          >
            Отмена
          </button>
        </dialog>
      )}
    </>
  );
}
