/** Столько же символов принимает API помощника. */
export const speechLimit = 2000;
/** В TypeScript нет типа SpeechRecognition, поэтому здесь описано только то, чем пользуется кнопка. */
export interface Recognition {
  lang: string;
  continuous: boolean;
  interimResults: boolean;
  onresult: ((e: SpeechRecognitionEvent) => void) | null;
  onerror: ((e: SpeechRecognitionErrorEvent) => void) | null;
  onend: (() => void) | null;
  start(): void;
  stop(): void;
  abort(): void;
}
/** Распознавание речи браузера. undefined — браузер его не поддерживает. */
export function recognizer(): (new () => Recognition) | undefined {
  const w = window as unknown as Record<
    string,
    (new () => Recognition) | undefined
  >;
  return w.SpeechRecognition || w.webkitSpeechRecognition;
}
/** Текст поля: то, что было до записи, и всё распознанное с её начала. */
export const joinSpeech = (before: string, parts: string[]) =>
  [before, ...parts]
    .map((s) => s.trim())
    .filter(Boolean)
    .join(" ")
    .slice(0, speechLimit);
const unsupported =
  "Этот браузер не распознаёт русскую речь. Напишите текст или откройте сайт в Chrome или Edge.";
const errors: Record<string, string> = {
  "not-allowed":
    "Нет доступа к микрофону. Разрешите его в настройках сайта в браузере и нажмите ещё раз.",
  "service-not-allowed": unsupported,
  "language-not-supported": unsupported,
  "audio-capture": "Микрофон не найден. Проверьте, подключён ли он.",
  "no-speech":
    "Ничего не слышно. Нажмите на микрофон и говорите чуть громче.",
  network:
    "Служба распознавания браузера не ответила. В Edge так бывает и с работающим интернетом: откройте сайт в Chrome или напишите текст.",
  // Запись прервали намеренно, объяснять нечего.
  aborted: "",
};
export const voiceError = (code: string) =>
  errors[code] ??
  "Не удалось распознать речь. Попробуйте ещё раз или напишите текст.";
