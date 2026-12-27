# HomeVision AI — бэкенд

Учебный проект на C# и .NET 10. Автор работает один и сам защищает код, поэтому код должен легко объясняться.
Главный документ — [HomeVision-AI-Backend-TZ.md](HomeVision-AI-Backend-TZ.md). Если в нём что-то противоречиво, спросить, а не додумывать.

## Текущий этап

**Этапы 1 (геометрия), 2 (каркас API), 3 (база и Docker), 4 (квартира), 5 (пользователи), 6 (дом) и 7 (помощник и фон) готовы: ПТ-01 — ПТ-30 проходят.** Этап 8 начинать только по команде автора.
Этапы и критерии готовности — раздел 13 ТЗ. Следующий этап не начинать, пока не прошли тесты предыдущего.

## Команды

Из папки `backend`:

```powershell
dotnet build
dotnet test
dotnet test --filter "FullyQualifiedName~ControlApartmentTests"
dotnet test --collect:"XPlat Code Coverage"
dotnet format --verify-no-changes
dotnet tool restore
dotnet ef migrations add ИмяМиграции --project src/HomeVision.Infrastructure --output-dir Data/Migrations
```

### Запуск

Скопировать `.env.example` в `.env`, задать `POSTGRES_PASSWORD`, `JWT_KEY` (не короче 32 байт), `ADMIN_EMAIL` и `ADMIN_PASSWORD`, затем:

```powershell
docker compose up --build
```

Swagger: http://localhost:5000/swagger. Миграции применяются при запуске.
Без контейнера API: поднять только базу через `docker-compose.dev.yml` (порт 55432) и записать строку подключения в User Secrets:

```powershell
docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d postgres
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=55432;Database=homevision;Username=homevision;Password=ПАРОЛЬ" --project src/HomeVision.WebApi
dotnet user-secrets set "Database:MigrateOnStartup" "true" --project src/HomeVision.WebApi
dotnet user-secrets set "Jwt:Key" "СЛУЧАЙНАЯ_СТРОКА_НЕ_КОРОЧЕ_32_БАЙТ" --project src/HomeVision.WebApi
dotnet user-secrets set "Admin:Email" "ПОЧТА" --project src/HomeVision.WebApi
dotnet user-secrets set "Admin:Password" "ПАРОЛЬ" --project src/HomeVision.WebApi
dotnet user-secrets set "Gemini:ApiKey" "КЛЮЧ" --project src/HomeVision.WebApi
dotnet user-secrets set "Smtp:Host" "СЕРВЕР" --project src/HomeVision.WebApi
dotnet user-secrets set "Smtp:From" "АДРЕС_ОТПРАВИТЕЛЯ" --project src/HomeVision.WebApi
dotnet run --project src/HomeVision.WebApi --launch-profile http
```

`Gemini` и `Smtp` необязательны: без ключа помощник отвечает 503, без сервера письма ждут в очереди. Ещё есть `Smtp:Port` (587), `Smtp:UseTls` (true), `Smtp:UserName` и `Smtp:Password`.
`App:FrontendBaseUrl` обязателен, для разработки он задан в `appsettings.Development.json`.

### Тесты на PostgreSQL

`PostgresTests` пропускаются, пока не задана переменная `HOMEVISION_TEST_DB` со строкой подключения к серверу.
Тесты создают отдельную базу `homevision_test_…` и удаляют её.

## Структура

```text
backend/
├─ HomeVision.sln, Dockerfile, docker-compose.yml, docker-compose.dev.yml, .env.example
├─ src/
│  ├─ HomeVision.Domain/
│  │  ├─ Entities/   сущности базы, без ссылок на EF Core
│  │  ├─ Planning/   план, этаж, стены, проёмы, помещения, участок, Result, контрольная квартира, анкета, настройки генератора
│  │  ├─ Rules/      проверки П-01 — П-09, каждая — свой класс IPlanRule
│  │  └─ Geometry/   пересечение стен, поиск областей, контуры и площади, прямоугольники участка
│  ├─ HomeVision.Application/     DTOs, Responses, Interfaces, Mapping, Services, AddApplication()
│  │  ├─ Security/    имена ролей и claim
│  │  └─ Generation/  анкета, противоречия, шаблоны квартиры, деление дома, участок, построение плана, отбор вариантов
│  ├─ HomeVision.Infrastructure/
│  │  ├─ Data/          AppDbContext, Configurations, Migrations, PlanSerializer, JsonColumnConverter, QueryExtensions (страницы)
│  │  ├─ Repositories/
│  │  ├─ Identity/      AppUser, AuthService, PasswordResetService, UserAdminService, JwtTokenService, StartupSeedService
│  │  ├─ Ai/            GeminiService, правила и схема ответа модели
│  │  ├─ Email/         очередь писем, фоновая служба, отправка через MailKit
│  │  └─ Jobs/          ночные задачи Quartz и ежедневный отчёт
│  └─ HomeVision.WebApi/
│     ├─ Controllers/  ApiControllerBase и контроллеры по версиям (V1)
│     ├─ Middleware/   журнал запросов и обработка ошибок
│     ├─ Extensions/   AddWebApi(): CORS, JWT, лимиты, версии, Swagger, формат ошибок
│     └─ Program.cs    порядок конвейера из раздела 5.5 ТЗ
└─ tests/   Domain.Tests, Application.Tests, Infrastructure.Tests, WebApi.Tests
```

`Domain` ни на что не ссылается, `Application` — только на `Domain`, `Infrastructure` — на `Application`.
`WebApi.Tests` запускают настоящий конвейер через `ApiFactory`, вместо PostgreSQL там EF InMemory.

## Правила

- `Domain` не зависит от EF Core, ASP.NET и других проектов. Журнала в нём тоже нет.
- Длины — `int` в мм, площади — `long` в мм². Без `double` и округления, округляет только вывод.
- X растёт вправо, Y — вниз. Начало координат — левый верхний угол внутреннего контура.
- Площади вычисляет `AreaCalculator` по стенам. Готовые площади могут быть только в тестах.
- Ожидаемые ошибки возвращаются через `Result<T>` с кодом правила («Г-07»), а не исключением.
- Операция над `Floor` при отказе ничего не меняет.
- Тесты: `Метод_Сценарий_Результат`, внутри Arrange, Act, Assert. Сначала падающий тест, потом код.
- Если тест не проходит, исправлять код. Ожидаемые значения из ТЗ не менять.
- Ответ API с телом — всегда `GenericResponse`, HTTP-статус берётся из `Code`. Контроллеры наследуют `ApiControllerBase`.
- Схема базы меняется только миграциями, правила задаются только через Fluent API. Готовые миграции не править.
- SOLID и KISS, без классов «на будущее».
- Ключи и пароли не попадают в код и Git. На GitHub ничего не отправлять без просьбы автора.

## Решения, которых нет в ТЗ (согласованы с автором)

- При делении стены первый отрезок сохраняет Id, остальные получают следующий свободный номер (`W17`). Узлы — так же.
- Параллельные стены, перекрывающиеся толщиной, считаются наложенными (Г-10).
- Новая стена не может задеть проём и своей толщиной, а не только осью (Г-11 вместе с Г-13).
- Стены этажа, не связанные между собой, — ошибка Г-14.
- Операции «сдвинуть стену» нет: ПТ-03 сравнивает два плана.
- Сдвиг дома на участке — `Plan.HouseOffset`, у квартиры он пустой.
- Проёмы контрольной квартиры: `D1`–`D5` — двери, `O1`–`O3` — окна.

Добавлено при разработке: стена, у которой обе стороны снаружи помещений, — ошибка Г-14.

- Коды типов помещений: `kitchenLiving`, `bedroom`, `children`, `hallway`, `bathroom`, а также `living` из ТЗ. Они же пойдут в `room_types`.
- Желаемые площади контрольной квартиры: 26, 10, 15, 7 и 5 м².
- Остальные коды: `kitchenDining`, `kitchen`, `storage`, `wardrobe`, `corridor`, `hall`. У коридора и холла минимальная площадь 0: в ТЗ её нет.
- Площади по умолчанию в `room_types` взяты из приложений А и Б, для кухни и коридора — 10 и 6 м².
- Перечисления хранятся в базе словами. План в `jsonb` хранится без вычисленных площадей.

- Анкета квартиры — раздел `apartment`: `totalAreaM2` либо `widthMm` и `lengthMm`, `entranceSide` (по умолчанию юг), `windowSides` (по умолчанию все стороны, кроме входа).
- Прямоугольник 2:3 по площади: длинная сторона — ширина. 65 м² — это 9870 × 6580 мм.

Добавлено при разработке этапа 4:

- Площадь, которую человек не указал, в поиске противоречий считается по минимуму типа.
- Набор комнат по умолчанию требует минимум 36,5 м² (одна спальня) и 46,5 м² (две), поэтому квартиры меньше 36,5 м² и 45–46,5 м² без списка комнат дают `Conflict`.
- Шаблон — дерево делений прямоугольника (`LayoutNode`). Каждая часть получает свой минимум, случайно делится только лишнее место.
- Варианты сортируются по близости долей площадей к желаемым, сначала берутся планы с разными соседствами комнат.
- Комнаты — соседи, если общая стена не короче внутренней двери.
- При изменении шаблонов увеличить `TemplateLayoutStrategy.TemplatesVersion`, при изменении перебора — `PlanGenerator.Version`.
- Удаление проекта не требует `revision`.

Добавлено при разработке этапа 5:

- Подтверждение автора хранится как claim `IsVerified` в таблице Identity, отдельного столбца нет.
- Первый администратор задаётся в `Admin:Email` и `Admin:Password`. Без них приложение работает, но пишет предупреждение. Существующий пользователь с этой почтой администратором сам не становится.
- Занятая почта при регистрации — 400. Попытка убрать последнего администратора — тоже 400.
- `claim` увеличивает `revision`, поэтому из двух одновременных запросов проходит один.
- `PUT /auth/me/profile` без `displayName` не меняет профиль автора.
- Чужой запуск нельзя ни прочитать, ни сохранить в проект: ответ 404. Роль `Admin` не открывает чужие проекты.
- На открытых методах неверный или просроченный токен не даёт 401: запрос считается гостевым.
- Лимит входа — 5 в минуту с адреса (`RateLimits:LoginPerMinute`), поэтому шестая попытка за ту же минуту получает 429, а не 401. В тестах лимит поднят, а число попыток генератора (`Generator:MaxAttempts`) уменьшено до 1000.
- `Microsoft.Bcl.Cryptography` указан явно только ради версии без уязвимости.

Согласовано с автором для этапа 6:

- Въезд: если есть гараж или навес, он занимает не меньше 30 м² (`Generator:DrivewayAreaMm2`). Поля в анкете нет.
- Терраса — поле `outdoor.terrace` (`widthMm`, `lengthMm`, `required`), по умолчанию 6 × 3 м. Дверь на неё ведёт из кухни.
- Прихожую на первом этаже, холл на втором и лестницу 2 × 4 м сервер добавляет сам. В `room_types` лестницы нет.
- Участок, заданный площадью, выходит на улицу короткой стороной.

Добавлено при разработке этапа 6:

- Размеры и площадь дома — по наружным граням (как в приложении Б). `totalAreaM2` — сумма всех этажей.
- Дом, заданный площадью, стоит длинной стороной вдоль улицы, а если так не помещается — в глубину.
- Без площади дома: сумма желаемых площадей и 15 %. У двух этажей берётся более занятый этаж.
- Комната без `floor`: общие комнаты — на первом этаже, остальным этаж выбирает генератор.
- «Гостиная у входа» — правило генератора для каждого дома: `living` стоит рядом с прихожей у стены со входом.
- Лестница — помещение типа `stairs`, отдельно не хранится. `StackNode` — одно место схемы сразу на двух этажах, поэтому лестницы совпадают.
- Вход — наружная дверь прихожей. Дверь на террасу входом в П-04 не считается.
- Желательные объекты, которым не хватило места, — в `site.unmet`. Саду достаётся весь остаток, поэтому он выполнен всегда.
- `residents` только сохраняется, на расчёт не влияет.
- Дом считается по версии `PlanGenerator.Version`; при изменении `SlicingLayoutStrategy` или `SitePlanner` увеличить её.
- Вычисляемые свойства в `jsonb` не пишутся (`IgnoreReadOnlyProperties`). Записи прежних этапов читаются.

Согласовано с автором для этапа 7:

- Помощник возвращает всю анкету с изменениями (`brief`), следующий вопрос (`question`) и `problems` — чего не хватает для `POST /runs`. На сервере ничего не сохраняется.
- Паузы между пятью попытками отправить письмо — 1, 5, 30 и 30 минут.
- Успешный сброс пароля снимает блокировку входа.

Добавлено при разработке этапа 7:

- Gemini вызывается через Interactions API с `store: false`, модель — `Gemini:Model`. Имя и почта пользователя туда не отправляются, `seed` тоже.
- Недопустимое значение в ответе модели — 503, а не ошибка человеку: исправить его он не может. Незаполненные поля — это `problems`.
- При изменении `BriefDto` изменить и схему в `GeminiPrompt`: тест сравнивает их поля.
- В журнал пишется только причина сбоя Gemini или SMTP, без текста, адреса и ключа. Текст ошибки SMTP — в `email_messages.last_error`.
- Очередь писем рассчитана на один экземпляр API.
- `POST /auth/forgot-password` и `reset-password` делят с входом один лимит: 5 в минуту с адреса.
- Сброс пароля не отзывает выданные JWT: они действуют до 60 минут.
- `GET /admin/reports` — в `ReportsController`: `AdminController` целиком закрыт ролью `Admin`, а отчёты видит и `Manager`.
- В `ApiFactory` предел времени генератора поднят до 60 секунд, чтобы тесты не зависели от загрузки компьютера.

## Отложено

- Этап 8: Redis в Compose, политика `VerifiedAuthor`. Этап 9: вход через Google.
