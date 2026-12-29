import { flushSync } from "react-dom";
import { Moon, Sun } from "lucide-react";
import "./theme-switch.css";

export function ThemeSwitch({
  dark,
  change,
}: {
  dark: boolean;
  change: () => void;
}) {
  function toggle(button: HTMLButtonElement) {
    const root = document.documentElement;
    if (root.hasAttribute("data-theme-wave")) return;
    if (
      !document.startViewTransition ||
      matchMedia("(prefers-reduced-motion: reduce)").matches
    ) {
      change();
      return;
    }

    // Круг начинается у переключателя и доходит до самого дальнего угла.
    const rect = button.getBoundingClientRect();
    const x = rect.left + rect.width / 2;
    const y = rect.top + rect.height / 2;
    const radius = Math.hypot(
      Math.max(x, innerWidth - x),
      Math.max(y, innerHeight - y),
    );
    root.style.setProperty("--wave-origin", x + "px " + y + "px");
    root.style.setProperty("--wave-radius", Math.ceil(radius) + "px");
    root.dataset.themeWave = "";
    const wave = document.startViewTransition(() => flushSync(change));
    wave.finished.finally(() => {
      delete root.dataset.themeWave;
      root.style.removeProperty("--wave-origin");
      root.style.removeProperty("--wave-radius");
    });
  }

  return (
    <button
      className="themeSwitch"
      aria-label="Сменить тему"
      aria-pressed={dark}
      title={dark ? "Включить светлую тему" : "Включить тёмную тему"}
      onClick={(event) => toggle(event.currentTarget)}
    >
      <span className="themeTrack">
        <span className="themeKnob">
          <Sun />
          <Moon />
        </span>
      </span>
    </button>
  );
}
