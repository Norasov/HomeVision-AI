# Видео строительства дома: кадры и промпты для Runway

Ничего не запущено. Для генерации нужен платный план Runway (Standard или выше).

## Порядок

1. В Nano Banana Pro 2 (16:9, 2K, по одному изображению) сделать кадры K1–K7 по промптам ниже.
   Порядок: K7, K6, K5, K3, K4, K2, K1. K7 задаёт дом, остальные опираются на уже готовые кадры.
2. К каждому запросу приложить референсы, указанные у кадра.
3. Проверить, что на всех кадрах один и тот же дом. Плохой кадр переделать до запуска видео: это дешевле.
4. В Kling 4.0 выбрать режим с ключевыми кадрами: первый — K1, промежуточные — K2–K7 по порядку, последний — `frontend/public/drive.jpg`.
5. Настройки: 1080p, 10 секунд, HDR выключен, звук выключен (если не выключается, дорожку убрать потом).
   Формат видео берётся из первого кадра, поэтому K1 обязан быть 16:9.
6. Вставить промпт для видео. Перед запуском проверить цену на экране.

## Цена

| Что | Кредиты |
|---|---|
| 7 кадров по 11 | 77 |
| Видео Kling 4.0, 10 с, 1080p | 235 |
| **Одна попытка** | **312** |
| Повтор только видео | 235 |

235 — цена с экрана Runway 28.12.2026, 11 — из списка цен на сайте. Берут ли доплату за ключевые кадры, неизвестно.

## Кадры

`ref-1` … `ref-7` вырезаны из исходного ролика, подпись автора на них не попала.
Они маленькие (554 пикселя в ширину) и нужны только как образец композиции и материалов. В само видео они не идут.

| Кадр | Примерно в ролике | Приложить |
|---|---|---|
| K1 | 0 с | `ref-1-sky.jpg` |
| K2 | 1,3 с | `ref-2-foundation.jpg`, K3 |
| K3 | 2,3 с | `ref-3-window.jpg`, K5 |
| K4 | 3,3 с | `ref-4-inside.jpg`, K3 |
| K5 | 5 с | `ref-5-slabs.jpg`, K6, `drive.jpg` |
| K6 | 6,5 с | `ref-6-glass.jpg`, K7, `drive.jpg` |
| K7 | 8 с | `drive.jpg`, `ref-7-day.jpg` |
| Последний | 10 с | готов: `drive.jpg` |

Время каждого кадра в Kling 4.0 по документации не задаётся, только порядок. Темп описан словами в промпте.

### Общая часть, добавлять к каждому кадру

```text
Ultra-photorealistic architectural photograph, 16:9 horizontal, rectilinear 20mm wide-angle lens, natural perspective, no fisheye. Physically accurate light, realistic material imperfections, crisp edges, deep focus. Use the attached construction image only for subject, materials and mood; recompose it as a wide horizontal shot with more space around the subject. No people, no text, no logos, no watermark, no borders.
```

### K1. Кирпичи в небе

```text
Looking up into a clear blue midday sky with a few small white clouds. Dozens of red perforated clay bricks fall toward the camera at different depths, spread across the whole width. One large brick at right of centre is close to the lens and tack sharp, showing porous ceramic texture, chipped edges and fine dust trailing behind it. Distant bricks have slight motion blur.
```

### K2. Фундамент

```text
Wide elevated view of a construction site at midday. A fresh rectangular concrete strip foundation for a large two-storey villa sits on dry sandy soil, seen from the front-left corner. Hundreds of red clay bricks hang in the air above it, falling into place. The first courses of brick are already laid at the near corner. Small dust bursts where bricks land, hard sun shadows on the ground, blue sky.
```

### K3. Подлёт к окну

```text
The camera is about two metres from a newly built red brick ground-floor wall on a grey concrete base, flying toward a large rectangular window opening with no frame or glass. The whole opening is visible in the centre with brick wall on both sides. Through it: an unfinished interior with brick partitions, sunlight and floating dust. A few bricks are still flying into the top course. Blue sky above.
```

### K4. Внутри, замедленное время

```text
Inside the unfinished ground floor, in shade under a raw concrete ceiling slab. One red perforated clay brick floats in the centre-right foreground, tack sharp, frozen in time, lit by a warm sun shaft from a window opening on the left. Suspended dust particles glow in the light. Behind it: brick columns, bare window openings and a concrete floor, softly lit and clearly readable, not black.
```

### K5. Второй этаж и плиты

```text
Exterior three-quarter view from the front-left at second-floor height, camera far enough to show most of the building. The raw structure of the villa from the attached evening photo, same proportions and same openings: red brick walls on both floors, thick reinforced concrete floor slab, long cantilevered balcony slab. A heavy flat concrete roof slab hangs just above the second-floor walls, being lowered into position. Some bricks still fly into the last courses. No glass, no white facade yet. Midday sun, blue sky, light dust.
```

### K6. Стекло и белый фасад

```text
Exterior three-quarter view from the front-left, slightly lower than the balcony. The same villa as in the attached evening photo during fast final assembly. Large dark-framed floor-to-ceiling glass panels are sliding into the openings, some already installed and reflecting the blue sky. Smooth white facade panels cover about half of the red brick, the rest hover a short distance from the wall. Dark wood cladding is appearing under the roof overhang. Afternoon sun, blue sky, bare soil around the house.
```

### K7. Готовый дом, вид на угол

```text
The exact villa from the attached evening photo, same geometry, windows, balcony, garage and materials, seen from further around its left corner so the white side wall with narrow vertical windows is prominent and the front facade is seen at an angle. The attached daytime photo shows a different house: use it only for daylight and planting style, never for architecture. Everything is finished: white facade, dark wood cladding, glass balcony railing, closed dark wood garage door, large grey stone driveway slabs, ornamental grasses, boulders and trees. Late afternoon light just before dusk, lights still off. No car. The entire house and roofline fit in the frame with comfortable margins.
```

## Промпт для видео

```text
A 10-second ultra-photorealistic cinematic architectural commercial in one continuous immersive FPV camera take, passing smoothly through the supplied keyframes in order. No cuts and no dissolves: every transition is a real camera movement through the same space.

0-1 s: Thousands of individually textured red clay bricks rain from a blue sky. The camera flies between them with precise near-misses; one brick passes very close to the lens in bullet time, revealing its porous ceramic surface.
1-2 s: The camera dives toward a fresh concrete foundation. Bricks accelerate, slam into position and assemble into the ground-floor walls course by course, with dust bursts and subtle impact shockwaves.
2-4 s: The camera flies straight through a window opening into the unfinished interior. Time slows to extreme slow motion: dust hangs in a shaft of sunlight and a single brick drifts past the lens. Then the camera accelerates out through another opening.
4-6 s: Hyper-speed assembly outside. Second-floor brick walls rise, heavy reinforced concrete slabs descend with real weight and lock into place, forming the balcony and a flat roof.
6-8 s: Panoramic floor-to-ceiling glazing slides into its frames, smooth white facade panels cover the brick, dark wood cladding, glass balcony railings and the garage door snap into place, stone driveway slabs settle on the ground and the landscaping grows in.
8-10 s: The camera sweeps around the left corner of the completed villa to the front facade while daylight turns to a rich blue evening. A single white luxury SUV rolls in naturally and stops in front of the garage. Warm architectural lights and window lights turn on gradually. The camera pulls back, slows down and holds a perfectly stable wide hero shot that matches the last keyframe, with the entire villa, roofline, driveway, landscaping and car clearly visible.

Camera: rectilinear wide-angle lens, generous framing, controlled banking turns, enough distance to understand the construction at every moment, no shake in the last second.
Consistency: the same villa throughout, with fixed proportions and fixed window positions. Every component physically travels to its correct place; nothing morphs, melts or appears out of nothing.
Look: physically accurate global illumination, realistic reflections and contact shadows, natural material imperfections, cinematic dynamic range, subtle directional motion blur, sharp architectural edges.
Silent. No music, speech, text, captions, logos, interface elements, borders, duplicated objects, second car, distorted vehicle or fisheye distortion.
```

## Перед публикацией

В исходном ролике стоит подпись @aibyaish. Новое видео повторяет его идею и последовательность, поэтому лучше получить разрешение автора.
