/**
 * Наполняет сайт примерами: проекты, публикации, входящие и исходящие заявки у администратора и ещё одного пользователя.
 * Оба аккаунта уже должны быть зарегистрированы на сайте. Повторный запуск ничего не дублирует.
 * Запуск из папки frontend: node tools/demo-data.mjs
 */
import { readFileSync } from "node:fs";
import { createInterface } from "node:readline";
const base = process.env.VITE_API_URL || "http://localhost:5000/api/v1",
  ready = JSON.parse(readFileSync(new URL("../src/ready.json", import.meta.url), "utf8"));
if (!["localhost", "127.0.0.1"].includes(new URL(base).hostname))
  throw Error("Примеры добавляются только на этом компьютере.");
// Вместо следа ошибки — одна понятная строка.
process.on("uncaughtException", (e) => {
  console.error(
    e.status === 429
      ? "Слишком много попыток входа. Подождите минуту и запустите ещё раз."
      : e.cause
        ? "Сервер не отвечает. Запустите бэкенд и повторите."
        : e.message,
  );
  process.exit(1);
});

async function call(token, method, path, body) {
  const r = await fetch(base + path, {
    method,
    headers: {
      "Content-Type": "application/json",
      ...(token && { Authorization: "Bearer " + token }),
    },
    body: body && JSON.stringify(body),
  });
  const answer = await r.json().catch(() => ({}));
  if (r.ok) return answer.data;
  const text = [answer.errors, answer.message].flat().filter(Boolean).join(" ");
  throw Object.assign(Error(`${method} ${path}: ${r.status} ${text}`), { status: r.status });
}
/** Спрашивает почту и пароль двух аккаунтов. Пароли на экране не показываются. */
async function ask() {
  const line = createInterface({ input: process.stdin, output: process.stdout, terminal: process.stdin.isTTY });
  const print = line._writeToOutput?.bind(line),
    answers = line[Symbol.asyncIterator](),
    found = [];
  for (const who of ["администратора", "второго пользователя"]) {
    if (print) line._writeToOutput = print;
    process.stdout.write(`Почта ${who}: `);
    const email = (await answers.next()).value?.trim();
    if (print) line._writeToOutput = () => {};
    process.stdout.write("Пароль (при вводе не виден): ");
    found.push({ email, password: (await answers.next()).value });
    process.stdout.write("\n");
  }
  line.close();
  return found;
}
const login = async (email, password) => {
  const r = await call("", "POST", "/auth/login", { email, password });
  return { ...r.user, token: r.token ?? r.accessToken };
};

/** Сохраняет готовый проект из ready.json, если такого ещё нет. */
async function project(user, id) {
  const { title, brief } = ready.find((v) => v.id === id),
    mine = await call(user.token, "GET", "/projects?pageSize=50"),
    old = mine.find((p) => p.title === title);
  if (old) return old.id;
  const run = await call(user.token, "POST", "/runs", brief);
  if (!run.variants?.length) throw Error("Сервер не построил проект: " + title);
  const made = await call(user.token, "POST", "/projects", {
    runId: run.id,
    variantNumber: run.variants[0].number,
    title,
  });
  console.log("  проект:", title);
  return made.id;
}
async function listing(user, id, { title, description, price, tags }) {
  const projectId = await project(user, id),
    old = (await call(user.token, "GET", "/listings?pageSize=50")).find((l) => l.title === title);
  if (old) return old.id;
  const made = await call(user.token, "POST", "/listings", {
    projectId,
    versionNumber: 1,
    title,
    description,
    terms: "Для личного строительства. Перепродажа запрещена.",
    tags,
  });
  if (price) await call(user.token, "PUT", `/listings/${made.id}/price`, { price, currency: "USD" });
  console.log("  публикация:", title, price ? price + " USD" : "бесплатно");
  return made.id;
}
/** Повторная заявка отвечает 409: значит, она уже есть. */
const request = (user, id, message) =>
  call(user.token, "POST", `/listings/${id}/requests`, { message }).catch((e) => {
    if (e.status !== 409) throw e;
  });

const [first, second] = await ask();
let admin = await login(first.email, first.password),
  user = await login(second.email, second.password);
if (!admin.roles?.includes("Admin")) throw Error("Первым нужен аккаунт администратора.");
if (admin.id === user.id) throw Error("Вторым нужен другой аккаунт: заявку на свой проект отправить нельзя.");
// Цену может назначить только подтверждённый автор. Отметка попадает в токен, поэтому после неё — новый вход.
for (const u of [admin, user])
  if (!u.isVerified)
    await call(admin.token, "PUT", `/admin/users/${u.id}/verification`, { isVerified: true });
if (!admin.isVerified) admin = await login(first.email, first.password);
if (!user.isVerified) user = await login(second.email, second.password);

console.log("Администратор");
for (const id of ["family", "two", "three"]) await project(admin, id);
const bungalow = await listing(admin, "bungalow", {
    title: "Одноэтажный дом для семьи",
    description: "Дом 115 м² без лестниц: просторная общая зона, терраса и навес для машины.",
    price: 180,
    tags: ["дом", "один этаж", "терраса"],
  }),
  villa = await listing(admin, "villa", {
    title: "Большой дом с бассейном",
    description: "Два этажа, 260 м², гараж, терраса и бассейн. Подходит для большой семьи.",
    price: 450,
    tags: ["дом", "бассейн", "гараж"],
  });
await listing(admin, "two", {
  title: "Квартира с детской",
  description: "Квартира 66 м²: кухня-гостиная, спальня и детская. Можно скопировать бесплатно.",
  tags: ["квартира", "детская"],
});
console.log("Второй пользователь");
for (const id of ["studio", "family"]) await project(user, id);
const pool = await listing(user, "pool", {
    title: "Дом у воды",
    description: "Дом 200 м² с бассейном, террасой и гаражом.",
    price: 320,
    tags: ["дом", "бассейн"],
  }),
  flat = await listing(user, "one", {
    title: "Уютная квартира 46 м²",
    description: "Кухня-гостиная, спальня и санузел.",
    price: 60,
    tags: ["квартира"],
  });
await request(user, villa, "Здравствуйте! Хочу построить такой дом на своём участке 30 × 40 м.");
await request(user, bungalow, "Добрый день! Понравилась планировка. Можно получить доступ к проекту?");
await request(admin, pool, "Здравствуйте! Интересует этот дом, хочу сравнить со своим проектом.");
await request(admin, flat, "Добрый день! Нужна планировка для небольшой квартиры.");
// Одна заявка одобрена, остальные ждут ответа: видны оба состояния.
await call(user.token, "PUT", `/listings/${pool}/requests/${admin.id}`, { isApproved: true });
for (const [name, u] of [["Администратор", admin], ["Второй пользователь", user]]) {
  const count = async (path) => (await call(u.token, "GET", path)).length;
  console.log(
    `${name}: проектов ${await count("/projects?pageSize=50")}, входящих ${await count("/requests/incoming")}, исходящих ${await count("/requests/outgoing")}.`,
  );
}
