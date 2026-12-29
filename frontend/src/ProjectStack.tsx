import {
  useEffect,
  useRef,
  useState,
  type ReactNode,
  type PointerEvent,
} from "react";
import { Check, Folder, Star, X } from "lucide-react";
import { notice, read, save } from "./api";
import { DeleteProjects } from "./DeleteProjects";
import "./project-stack.css";

type Item = { id: string; title: string; card: ReactNode };

export function ProjectStack({
  items,
  owner,
  refreshDrafts,
}: {
  items: Item[];
  owner: string;
  refreshDrafts?: () => void;
}) {
  const key = "favorites." + owner;
  const [favorites, setFavorites] = useState<string[]>(() => read(key, []));
  const [selected, select] = useState<string[]>([]);
  const [lifted, lift] = useState("");
  const [over, highlight] = useState(false);
  const [dropping, drop] = useState(false);
  const grid = useRef<HTMLDivElement>(null);
  const folder = useRef<HTMLButtonElement>(null);
  const start = useRef<{ x: number; y: number; pointer: number } | null>(null);
  const remove = selected.every((id) => favorites.includes(id));

  function cancel() {
    start.current = null;
    drop(false);
    lift("");
    highlight(false);
  }
  function clear() {
    cancel();
    select([]);
  }
  useEffect(() => {
    if (!selected.length) return;
    function escape(e: KeyboardEvent) {
      if (e.key === "Escape" && !grid.current?.querySelector("dialog[open]")) clear();
    }
    function outside(e: globalThis.PointerEvent) {
      if (!grid.current?.contains(e.target as Node)) clear();
    }
    document.addEventListener("keydown", escape);
    document.addEventListener("pointerdown", outside);
    window.addEventListener("blur", cancel);
    return () => {
      document.removeEventListener("keydown", escape);
      document.removeEventListener("pointerdown", outside);
      window.removeEventListener("blur", cancel);
    };
  }, [selected]);

  function toggle(id: string) {
    select(
      selected.includes(id)
        ? selected.filter((k) => k !== id)
        : [...selected, id],
    );
  }
  function apply() {
    const next = remove
      ? favorites.filter((id) => !selected.includes(id))
      : [...new Set([...favorites, ...selected])];
    save(key, next);
    setFavorites(next);
    clear();
    notice(
      remove ? "Убрано из избранного" : "Добавлено в избранное в этом браузере",
    );
  }
  function onFolder(e: PointerEvent) {
    const rect = folder.current?.getBoundingClientRect();
    return (
      !!rect &&
      e.clientX >= rect.left &&
      e.clientX <= rect.right &&
      e.clientY >= rect.top &&
      e.clientY <= rect.bottom
    );
  }
  function begin(e: PointerEvent<HTMLDivElement>) {
    const target = (e.target as Element).closest("a,.projectPick");
    if (dropping || !e.isPrimary || e.button !== 0 || !target) return;
    target.setPointerCapture(e.pointerId);
    start.current = { x: e.clientX, y: e.clientY, pointer: e.pointerId };
  }
  function move(e: PointerEvent<HTMLDivElement>, id: string) {
    const down = start.current;
    if (!down || down.pointer !== e.pointerId || !grid.current || !e.buttons)
      return;
    if (!lifted) {
      if (Math.hypot(e.clientX - down.x, e.clientY - down.y) < 7) return;
      e.currentTarget.setPointerCapture(e.pointerId);
      const group = selected.includes(id) ? selected : [id];
      if (!selected.includes(id)) select(group);
      lift(id);
      // Двигаем сами карточки. Их места в сетке остаются свободными.
      const order = [id, ...group.filter((k) => k !== id)];
      for (const tile of grid.current.querySelectorAll<HTMLElement>(
        ".projectTile",
      )) {
        const i = order.indexOf(tile.dataset.project!);
        if (i < 0) continue;
        const box = tile.getBoundingClientRect();
        const depth = Math.min(i, 4);
        tile.style.setProperty(
          "--origin-x",
          box.left + scrollX + box.width / 2 - depth * 5 + "px",
        );
        tile.style.setProperty(
          "--origin-y",
          box.top + scrollY + box.height / 2 + depth * 10 + "px",
        );
        tile.style.setProperty("--turn", [-5, 7, -10, 12, -15][depth] + "deg");
        tile.style.setProperty("--scale", String(140 / box.width));
        tile.style.setProperty("--order", String(12 - depth));
      }
    }
    grid.current.style.setProperty("--stack-x", e.pageX + "px");
    grid.current.style.setProperty("--stack-y", e.pageY + "px");
    highlight(onFolder(e));
  }
  const pinned = items.filter((p) => favorites.includes(p.id));
  const rest = items.filter((p) => !favorites.includes(p.id));
  function tile({ id, title, card }: Item) {
    const picked = selected.includes(id);
    const favorite = favorites.includes(id);
    return (
      <div
        key={id}
        data-project={id}
        className={[
          "projectTile",
          favorite && "isFavorite",
          picked && "isPicked",
          picked && lifted && "isLifted",
        ]
          .filter(Boolean)
          .join(" ")}
        onDragStart={(e) => e.preventDefault()}
        onPointerDown={begin}
        onPointerMove={(e) => move(e, id)}
        onPointerCancel={cancel}
        onPointerUp={(e) => {
          if (e.pointerId !== start.current?.pointer) return;
          start.current = null;
          if (!lifted || !onFolder(e)) return cancel();
          if (matchMedia("(prefers-reduced-motion: reduce)").matches)
            return apply();
          drop(true);
        }}
        onClickCapture={(e) => {
          if (selected.length && (e.target as Element).closest("a")) {
            e.preventDefault();
            toggle(id);
          }
        }}
      >
        <div
          className="projectFace"
          onAnimationEnd={(e) => {
            if (
              e.animationName === "file-projects" &&
              lifted === id &&
              dropping
            )
              apply();
          }}
        >
          {card}
          <button
            className="projectPick"
            aria-label={"Выбрать проект «" + title + "»"}
            aria-pressed={picked}
            onClick={() => toggle(id)}
          >
            {picked ? <Check /> : favorite ? <Star /> : null}
          </button>
        </div>
        {lifted === id && <span className="stackCount">{selected.length}</span>}
      </div>
    );
  }
  return (
    <div className="cards projectStack" ref={grid} data-dropping={dropping}>
      {!!pinned.length && (
        <h2>
          <Folder />
          Избранное <small>{pinned.length}</small>
        </h2>
      )}
      {pinned.map(tile)}
      {!!pinned.length && !!rest.length && <h2>Остальные проекты</h2>}
      {rest.map(tile)}
      {!!selected.length && (
        <div className="stackBar">
          <span role="status">Выбрано {selected.length}</span>
          <button
            className="stackDrop"
            data-over={over}
            ref={folder}
            onClick={apply}
          >
            <Folder />
            {remove ? "Из избранного" : "В избранное"}
          </button>
          <DeleteProjects
            projects={items.filter(item => selected.includes(item.id))}
            onDeleted={ids => {
              setFavorites(favorites.filter(id => !ids.includes(id)));
              clear();
              refreshDrafts?.();
            }}
          />
          <button
            className="stackClear"
            aria-label="Снять выделение"
            onClick={clear}
          >
            <X />
          </button>
        </div>
      )}
    </div>
  );
}
