import { useEffect, useRef, useState } from "react";
import { Mic, Square } from "lucide-react";
import {
  joinSpeech,
  recognizer,
  speechLimit,
  voiceError,
  type Recognition,
} from "./voice";
/** Дольше одна запись не длится, даже если человек забыл её остановить. */
const maxRecordingMs = 60_000;
/** Микрофон у поля сообщения: дописывает в него распознанную речь. Сам ничего не отправляет. */
export function VoiceButton({
  text,
  disabled,
  change,
  listen,
}: {
  text: string;
  disabled: boolean;
  change: (text: string) => void;
  /** true, пока идёт запись: в это время поле и отправка закрыты. */
  listen: (on: boolean) => void;
}) {
  const [state, set] = useState<"ready" | "listening" | "finishing">("ready"),
    [problem, explain] = useState("");
  const current = useRef<Recognition | null>(null);
  const Speech = recognizer();
  useEffect(() => {
    // Микрофон не должен остаться включённым, когда человек ушёл отсюда.
    const cancel = () => current.current?.abort();
    const hide = () => document.hidden && cancel();
    document.addEventListener("visibilitychange", hide);
    return () => {
      document.removeEventListener("visibilitychange", hide);
      cancel();
    };
  }, []);
  if (!Speech)
    return <small>Голосовой ввод работает в Chrome, Edge и Safari.</small>;
  function stop() {
    set("finishing");
    current.current?.stop();
  }
  function start() {
    const speech = new Speech!();
    speech.lang = "ru-RU";
    speech.continuous = true;
    speech.interimResults = true;
    const timer = setTimeout(stop, maxRecordingMs);
    speech.onresult = (e) => {
      // e.results — всё с начала записи: если дописывать по частям, слова повторятся.
      const all = joinSpeech(
        text,
        Array.from(e.results, (r) => r[0].transcript),
      );
      change(all);
      if (all.length === speechLimit) stop();
    };
    speech.onerror = (e) => explain(voiceError(e.error));
    speech.onend = () => {
      clearTimeout(timer);
      current.current = null;
      set("ready");
      listen(false);
    };
    current.current = speech;
    explain("");
    set("listening");
    listen(true);
    speech.start();
  }
  const on = state !== "ready";
  return (
    <div className="voice">
      <button
        type="button"
        disabled={disabled}
        className={on ? "on" : ""}
        // aria-disabled, а не disabled: иначе кнопка потеряла бы фокус клавиатуры.
        aria-disabled={state === "finishing"}
        onClick={() =>
          state === "ready" ? start() : state === "listening" && stop()
        }
      >
        {on ? <Square /> : <Mic />}
        {on ? "Остановить" : "Сказать голосом"}
      </button>
      <span role="status">{on ? "Слушаю…" : problem}</span>
      <small>
        Речь распознаёт браузер, звук может передаваться его производителю.
      </small>
    </div>
  );
}
