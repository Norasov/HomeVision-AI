import test from "node:test";
import assert from "node:assert/strict";
import { joinSpeech, speechLimit, voiceError } from "../src/voice.ts";
test("ПТ-39: speech is added to the typed text", () => {
  assert.equal(
    joinSpeech("Дом 200 м²", ["с гаражом"]),
    "Дом 200 м² с гаражом",
  );
  assert.equal(joinSpeech("", [" дом ", "", " с садом"]), "дом с садом");
  assert.equal(joinSpeech("Дом 200 м² ", []), "Дом 200 м²");
});
test("ПТ-40: a final phrase replaces the interim one", () => {
  // Браузер каждый раз отдаёт весь список, поэтому текст собирается заново.
  assert.equal(joinSpeech("", ["дом на"]), "дом на");
  assert.equal(joinSpeech("", ["дом на участке"]), "дом на участке");
});
test("ПТ-41: the text never exceeds the API limit", () => {
  const full = joinSpeech("а".repeat(1990), ["б".repeat(50)]);
  assert.equal(full.length, speechLimit);
  assert.equal(speechLimit, 2000);
});
test("Every recognition error has its own explanation", () => {
  assert.match(voiceError("not-allowed"), /настройках сайта/);
  assert.match(voiceError("audio-capture"), /Микрофон не найден/);
  assert.match(voiceError("no-speech"), /Ничего не слышно/);
  assert.match(voiceError("network"), /Edge.*откройте сайт в Chrome/);
  assert.equal(
    voiceError("service-not-allowed"),
    voiceError("language-not-supported"),
  );
  assert.equal(voiceError("aborted"), "");
  assert.match(voiceError("something-new"), /Не удалось распознать/);
});
