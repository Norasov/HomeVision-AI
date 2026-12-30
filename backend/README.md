# HomeVision AI — бэкенд

API, которое по анкете предлагает планировки квартир и домов, хранит проекты и ведёт маркетплейс готовых планов.
C#, .NET 10, ASP.NET Core, EF Core, PostgreSQL, Redis.

Адрес опубликованного API: пока не опубликован.

## Запуск

Нужен Docker.

1. Скопировать `.env.example` в `.env` и заполнить `POSTGRES_PASSWORD`, `JWT_KEY`, `ADMIN_EMAIL`, `ADMIN_PASSWORD`.
2. Запустить:

```powershell
docker compose up --build
```

Swagger: <http://localhost:5000/swagger>. Таблицы и справочник комнат создаются при запуске.

**Вход для проверки.** Администратор — почта и пароль из `ADMIN_EMAIL` и `ADMIN_PASSWORD`. Выполнить `POST /auth/login`,
скопировать `token` и вставить его в Swagger через кнопку Authorize. Обычный пользователь создаётся через `POST /auth/register`.
Квартиру и дом можно сгенерировать без входа: `POST /runs`.

**Если контейнеры остались от версии до этапа 9**, один раз выполнить `docker compose down` (без `-v`, данные сохранятся).
Сеть Docker изменилась, и без этого API не найдёт базу.

## Настройки

Все настройки с пояснениями — в [.env.example](.env.example). Необязательные части выключаются сами:

| Нет настройки | Что происходит |
|---|---|
| `SMTP_HOST` | Письма ждут в очереди |
| `GEMINI_API_KEY` | Помощник отвечает 503 |
| `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET` | Вход через Google отвечает 503, вход по паролю работает |

### Вход через Google

1. В [Google Cloud Console](https://console.cloud.google.com/apis/credentials) создать OAuth client ID типа Web application.
2. В Authorized redirect URIs добавить `https://ДОМЕН_API/signin-google`, для разработки — `http://localhost:5000/signin-google`.
3. Записать ID и секрет в `.env`.

Сайт открывает `GET /api/v1/auth/external/google` обычной ссылкой. После Google браузер возвращается на страницу сайта:

| Адрес | Что делать сайту |
|---|---|
| `/external-login?code=…` | За минуту отправить код в `POST /auth/external/exchange` и получить JWT |
| `/external-login?error=email-taken` | Почта занята учётной записью с паролем: предложить войти по паролю |
| `/external-login?error=failed` | Человек отказался, Google не ответил или не подтвердил почту |
| `/external-login?error=unavailable` | Redis недоступен: предложить повторить позже |

## Тесты и покрытие

```powershell
dotnet test
```

Тесты на PostgreSQL пропускаются, пока не задана `HOMEVISION_TEST_DB` — строка подключения к серверу.

Отчёт о покрытии (сбор замедляет тесты, это около трёх минут):

```powershell
Remove-Item -Recurse -Force TestResults -ErrorAction Ignore
dotnet tool restore
dotnet test --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet reportgenerator "-reports:TestResults/*/coverage.cobertura.xml" "-targetdir:TestResults/report" "-reporttypes:Html;TextSummary" "-classfilters:-*.Migrations.*"
```

Отчёт — `TestResults/report/index.html`. Созданный инструментом код миграций не учитывается.

Результат на 27.12.2026: 620 тестов, все пройдены, вместе с тестами на PostgreSQL.

| Проект | Покрыто строк |
|---|---|
| `Domain` | 98,8 % (цель — 80 %) |
| `Application`, включая генератор | 99,1 % (цель для генератора — 80 %) |
| `Infrastructure` | 91,6 % |
| `WebApi` | 98,5 % |

## Публикация на сервере

Нужны VPS с Ubuntu 24.04 и домен. Дальше `api.example.com` — ваш домен.

1. Добавить у регистратора домена A-запись `api.example.com` с адресом сервера.
2. Подключиться по SSH, установить программы и открыть только SSH и сайт:

   ```bash
   sudo apt update && sudo apt install -y docker.io docker-compose-v2 nginx certbot python3-certbot-nginx
   sudo ufw allow OpenSSH && sudo ufw allow 'Nginx Full' && sudo ufw enable
   ```

3. Получить код через `git clone`, перейти в `backend`, создать `.env` из `.env.example`. Кроме обязательных значений задать:

   ```text
   ASPNETCORE_ENVIRONMENT=Production
   HTTPS_PORT=443
   CORS_ORIGIN=https://АДРЕС_САЙТА
   FRONTEND_BASE_URL=https://АДРЕС_САЙТА
   ```

4. Закрыть файл от других пользователей сервера и запустить:

   ```bash
   chmod 600 .env
   sudo docker compose up -d --build
   sudo docker compose ps
   ```

5. Подключить Nginx и получить сертификат. Certbot сам допишет HTTPS и переадресацию и будет продлевать сертификат:

   ```bash
   sudo cp deploy/nginx.conf /etc/nginx/sites-available/homevision
   sudo sed -i 's/api.example.com/ВАШ_ДОМЕН/' /etc/nginx/sites-available/homevision
   sudo ln -s /etc/nginx/sites-available/homevision /etc/nginx/sites-enabled/
   sudo nginx -t && sudo systemctl reload nginx
   sudo certbot --nginx --redirect -d ВАШ_ДОМЕН
   ```

6. Проверить (ПТ-37): первая команда — 200 после одной переадресации, вторая — 404:

   ```bash
   curl -sL -o /dev/null -w '%{http_code} %{num_redirects} %{url_effective}\n' http://ВАШ_ДОМЕН/api/v1/demo/apartment
   curl -s -o /dev/null -w '%{http_code}\n' https://ВАШ_ДОМЕН/swagger/index.html
   ```

### Обновление

Сначала копия базы, затем новая версия:

```bash
sudo docker compose exec -T postgres pg_dump -U homevision -Fc homevision > ~/homevision-$(date +%F).dump
git pull
sudo docker compose up -d --build
```

Восстановить копию:

```bash
sudo docker compose exec -T postgres pg_restore -U homevision -d homevision --clean --if-exists < ФАЙЛ.dump
```

### Возврат на прежнюю версию после этапа 14

Миграция `Appearance` только добавляет столбцы, поэтому прежний API работает с новой базой, а сохранённые виды остаются. Столбцы не удалять.

Прежний API не знает, что перекрашенную копию нельзя публиковать, поэтому:

1. Закрыть публикацию на время возврата. В `/etc/nginx/sites-available/homevision` внутри `server` добавить блок и выполнить `sudo nginx -t && sudo systemctl reload nginx`:

   ```nginx
   # ~*: API не различает большие и маленькие буквы и принимает косую черту в конце
   location ~* ^/api/v1/listings/?$ {
       limit_except GET { deny all; }
       proxy_pass http://127.0.0.1:5000;
   }
   ```

2. После возвращения новой версии пометить копии, созданные прежним API, и только затем убрать блок:

   ```bash
   sudo docker compose exec -T postgres psql -U homevision -d homevision -c "UPDATE project_versions v SET is_derived_from_listing = true FROM projects p WHERE p.id = v.project_id AND p.source_listing_id IS NOT NULL AND v.number = 1"
   ```

## Где в коде показана каждая тема

| № | Лекция | Где смотреть |
|---|---|---|
| Л-01 | Dependency Injection | [Application](src/HomeVision.Application/DependencyInjection.cs), [Infrastructure](src/HomeVision.Infrastructure/DependencyInjection.cs) |
| Л-02 | DTO | [DTOs](src/HomeVision.Application/DTOs) |
| Л-03 | AutoMapper | [Mapping](src/HomeVision.Application/Mapping) |
| Л-04 | Logging in .NET | [RequestLoggingMiddleware](src/HomeVision.WebApi/Middleware/RequestLoggingMiddleware.cs), [уровни](src/HomeVision.WebApi/appsettings.json) |
| Л-05 | Middleware | [Middleware](src/HomeVision.WebApi/Middleware), [порядок](src/HomeVision.WebApi/Program.cs) |
| Л-06 | EF Core Basics | [AppDbContext](src/HomeVision.Infrastructure/Data/AppDbContext.cs), [миграции](src/HomeVision.Infrastructure/Data/Migrations) |
| Л-07 | Entity Relationships | [Entities](src/HomeVision.Domain/Entities), [ListingConfiguration](src/HomeVision.Infrastructure/Data/Configurations/ListingConfiguration.cs) |
| Л-08 | EF Configurations | [Configurations](src/HomeVision.Infrastructure/Data/Configurations) |
| Л-09 | LINQ Basics | [ProjectRepository](src/HomeVision.Infrastructure/Repositories/ProjectRepository.cs) |
| Л-10 | Joining in LINQ | Join — [AccessRequestRepository](src/HomeVision.Infrastructure/Repositories/AccessRequestRepository.cs), left join — [ListingRepository](src/HomeVision.Infrastructure/Repositories/ListingRepository.cs), `SelectMany` — [PlanSummary](src/HomeVision.Domain/Planning/PlanSummary.cs), PLINQ — [PlanGenerator](src/HomeVision.Application/Generation/PlanGenerator.cs) |
| Л-11 | Generic Response, Pagination, Filtering | [Responses](src/HomeVision.Application/Responses), [QueryExtensions](src/HomeVision.Infrastructure/Data/QueryExtensions.cs) |
| Л-12 | Authentication vs Authorization | [JwtTokenService](src/HomeVision.Infrastructure/Identity/JwtTokenService.cs), [ответы 401 и 403](src/HomeVision.WebApi/Extensions/WebApiRegistration.cs) |
| Л-13 | ASP.NET Core Identity | [AuthService](src/HomeVision.Infrastructure/Identity/AuthService.cs) |
| Л-14 | Role-Based Authorization | [AdminController](src/HomeVision.WebApi/Controllers/V1/AdminController.cs), политика `VerifiedAuthor` — [ListingsController](src/HomeVision.WebApi/Controllers/V1/ListingsController.cs) |
| Л-15 | Extended Identity Features | [PasswordResetService](src/HomeVision.Infrastructure/Identity/PasswordResetService.cs), [ExternalLoginService](src/HomeVision.Infrastructure/Identity/ExternalLoginService.cs), [ExternalCodeService](src/HomeVision.Infrastructure/Identity/ExternalCodeService.cs) |
| Л-16 | Caching Strategies | `IMemoryCache` — [RoomTypeRepository](src/HomeVision.Infrastructure/Repositories/RoomTypeRepository.cs), Redis — [ListingCache](src/HomeVision.Infrastructure/Caching/ListingCache.cs) |
| Л-17 | Background Tasks | [StartupSeedService](src/HomeVision.Infrastructure/Identity/StartupSeedService.cs), [EmailSenderWorker](src/HomeVision.Infrastructure/Email/EmailSenderWorker.cs), [Quartz](src/HomeVision.Infrastructure/Jobs) |
| Л-18 | CORS & API Versioning | [WebApiRegistration](src/HomeVision.WebApi/Extensions/WebApiRegistration.cs) |
| Л-19 | SOLID, DRY, KISS | [IPlanRule и правила](src/HomeVision.Domain/Rules), [ILayoutStrategy](src/HomeVision.Application/Generation/ILayoutStrategy.cs) |
| Л-20 | Unit Tests | [tests](tests), раздел «Тесты и покрытие» |
| Л-21 | DevOps | Разработка и сервер различаются настройками: [.env.example](.env.example), [Program.cs](src/HomeVision.WebApi/Program.cs) |
| Л-22 | Docker Basics | [Dockerfile](Dockerfile) |
| Л-23 | Dockerizing a Project | [Dockerfile](Dockerfile), [.dockerignore](.dockerignore) |
| Л-24 | Docker Compose | [docker-compose.yml](docker-compose.yml) |
| Л-25 | Deploying to a Server | [nginx.conf](deploy/nginx.conf), раздел «Публикация на сервере» |
