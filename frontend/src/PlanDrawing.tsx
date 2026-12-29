import { useMemo, type ReactNode } from "react";
import {
  bounds,
  pieces,
  roomSize,
  type Floor,
  type Plan,
  type Point,
  type Room,
} from "./geometry";
import { furnish, outOf, swingOf, type Obstacle } from "./layout";
import { footprint, parking, pathway, planting } from "./world/site";
const m2 = (r: Room) => +(r.areaMm2 / 1e6).toFixed(1) + " м²";
const line = "#8b7862";
/** Условное изображение предмета сверху. Спинка смотрит вверх, размеры в мм. */
function Symbol({ s }: { s: Obstacle }) {
  const w = s.width * 1000,
    d = s.depth * 1000,
    x = -w / 2,
    y = -d / 2;
  const box = (
    a: number,
    b: number,
    c: number,
    e: number,
    rx = 30,
    fill = "#fffdf8",
  ) => <rect x={a} y={b} width={c} height={e} rx={rx} fill={fill} />;
  const body = (): ReactNode => {
    switch (s.tag) {
      case "bed": {
        const two = w > 1200,
          p = two ? w * 0.38 : w * 0.66;
        return (
          <>
            {box(x, y, w, d, 50)}
            {(two ? [-0.24, 0.24] : [0]).map((k) => (
              <rect key={k} x={k * w - p / 2} y={y + 110} width={p} height={330} rx={90} fill="#f1e7d7" />
            ))}
            {box(x, y + d * 0.34, w, d * 0.66, 50, "#e2c9a6")}
            <path d={`M${x} ${y + d * 0.45}H${-x}`} />
          </>
        );
      }
      case "sofa": {
        const n = w > 1900 ? 3 : 2;
        return (
          <>
            {box(x, y, w, d, 110, "#efe3d0")}
            {Array.from({ length: n }, (_, i) => (
              <rect key={i} x={x + 150 + ((w - 300) / n) * i} y={y + d * 0.28} width={(w - 300) / n} height={d * 0.68} rx={70} fill="#fffdf8" />
            ))}
          </>
        );
      }
      case "armchair":
        return (
          <>
            {box(x, y, w, d, 130, "#e2c9a6")}
            {box(x + w * 0.17, y + d * 0.26, w * 0.66, d * 0.68, 80)}
          </>
        );
      case "kitchen":
        return (
          <>
            {box(x, y, w, d, 10)}
            {box(x, y, 600, d, 10, "#e6e2da")}
            {box(x + w * 0.42, y + d * 0.2, 480, d * 0.56, 60, "#dfe6e4")}
            {[0, 1, 2, 3].map((i) => (
              <circle key={i} cx={x + w * 0.8 + (i % 2) * 230} cy={y + d * 0.32 + (i > 1 ? 215 : 0)} r={i % 3 ? 70 : 90} />
            ))}
          </>
        );
      case "table":
      case "coffee":
        return Math.abs(w - d) < 60 ? (
          <circle r={w / 2} fill="#e2c9a6" />
        ) : (
          box(x, y, w, d, 40, "#e2c9a6")
        );
      case "chair":
        return (
          <>
            {box(x, y, w, d, 90)}
            <path d={`M${x + 50} ${y + 70}H${-x - 50}`} strokeWidth={34} />
          </>
        );
      case "tv":
        return (
          <>
            {box(x, y, w, d, 10, "#e2c9a6")}
            {box(x * 0.72, y + 25, w * 0.72, 70, 10, "#4b4038")}
          </>
        );
      case "wardrobe":
        return (
          <>
            {box(x, y, w, d, 10, "#e2c9a6")}
            <path d={`M${x + 60} 0H${-x - 60}M${x} ${y}L${-x} ${-y}M${-x} ${y}L${x} ${-y}`} opacity={0.6} />
          </>
        );
      case "nightstand":
        return (
          <>
            {box(x, y, w, d, 20)}
            <circle r={Math.min(w, d) * 0.3} fill="#f7dfae" />
          </>
        );
      case "bath":
        return (
          <>
            {box(x, y, w, d, 120)}
            <ellipse rx={w * 0.43} ry={d * 0.37} fill="#e4eceb" />
            <circle cx={w * 0.3} r={32} />
          </>
        );
      case "shower":
        return (
          <>
            {box(x, y, w, d, 10, "#e4eceb")}
            <path d={`M${x} ${y}L${-x} ${-y}M${-x} ${y}L${x} ${-y}`} opacity={0.5} />
            <circle r={55} fill="#fffdf8" />
          </>
        );
      case "vanity":
        return (
          <>
            {box(x, y, w, d, 20, "#e2c9a6")}
            <ellipse rx={Math.min(230, w * 0.3)} ry={d * 0.32} fill="#fffdf8" />
          </>
        );
      case "toilet":
        return (
          <>
            {box(x + 20, y, w - 40, d * 0.28, 40)}
            <ellipse cy={d * 0.14} rx={w * 0.42} ry={d * 0.35} fill="#fffdf8" />
          </>
        );
      case "boiler":
        return (
          <>
            {box(x, y, w, d, 20, "#e6e2da")}
            <circle cy={-d * 0.2} r={90} fill="#fffdf8" />
            <path d={`M${x + 80} ${-y - 90}H${-x - 80}`} />
          </>
        );
      case "tank":
        return (
          <>
            <circle r={w / 2} fill="#e4eceb" />
            <circle r={w * 0.12} />
          </>
        );
      case "plant":
        return (
          <>
            {[0, 1, 2, 3, 4, 5].map((i) => (
              <ellipse key={i} cy={-w * 0.27} rx={w * 0.15} ry={w * 0.3} transform={`rotate(${i * 60})`} fill="#b9c4a0" />
            ))}
          </>
        );
      default:
        return box(x, y, w, d, 20, "#efe3d0");
    }
  };
  return (
    <g
      transform={`translate(${s.x} ${s.y}) rotate(${(-s.turn * 180) / Math.PI})`}
      stroke={line}
      strokeWidth={16}
      fill="none"
    >
      {body()}
    </g>
  );
}
/** Дверь открывается туда же, куда и в 3D. */
function DoorMark({ p, f, spots, mid }: { p: ReturnType<typeof pieces>[number]; f: Floor; spots: Obstacle[]; mid: Point }) {
  const out = outOf(p, mid),
    { side, swing } = swingOf(p, f, spots, out),
    w = p.horizontal ? p.w : p.d,
    t = p.horizontal ? p.d : p.w,
    leaf = w - 60;
  const at = (x: number, z: number) => ({
    x: p.x + out * (p.horizontal ? x : z),
    y: p.y + out * (p.horizontal ? z : -x),
  });
  const hinge = at(side * (w / 2 - 30), (swing * t) / 2),
    tip = at(side * (w / 2 - 30), swing * (t / 2 + leaf)),
    shut = at(-side * (w / 2 - 30), (swing * t) / 2);
  const clockwise =
    (tip.x - hinge.x) * (shut.y - hinge.y) - (tip.y - hinge.y) * (shut.x - hinge.x) > 0;
  return (
    <g fill="none" stroke="#8b6a48">
      <rect x={p.x - p.w / 2} y={p.y - p.d / 2} width={p.w} height={p.d} fill="#efe3d0" stroke="none" />
      <path strokeWidth={14} opacity={0.75} d={`M${tip.x} ${tip.y}A${leaf} ${leaf} 0 0 ${+clockwise} ${shut.x} ${shut.y}`} />
      <path strokeWidth={42} d={`M${hinge.x} ${hinge.y}L${tip.x} ${tip.y}`} />
    </g>
  );
}
/** Подпись ставится там, где она меньше всего закрывает мебель. */
function labelAt(r: Room, spots: Obstacle[], w: number, h: number) {
  const b = bounds(r.contour);
  let best = r.anchor,
    least = Infinity;
  for (let i = 0; i <= 8; i++)
    for (let j = 0; j <= 10; j++) {
      const x = b.x + w / 2 + 60 + ((b.w - w - 120) * i) / 8,
        y = b.y + h / 2 + 60 + ((b.h - h - 120) * j) / 10;
      let cost = Math.hypot(x - r.anchor.x, y - r.anchor.y) * 90;
      for (const s of spots)
        cost +=
          Math.max(0, Math.min(x + w / 2, s.x + s.w / 2) - Math.max(x - w / 2, s.x - s.w / 2)) *
          Math.max(0, Math.min(y + h / 2, s.y + s.d / 2) - Math.max(y - h / 2, s.y - s.d / 2));
      if (cost < least) {
        least = cost;
        best = { x, y };
      }
    }
  return best;
}
/** Чертёж этажа: полы, мебель, стены, проёмы и подписи. */
function Drawing({ f, labels = true }: { f: Floor; labels?: boolean }) {
  const { parts, spots, mid } = useMemo(() => {
    const b = bounds(f.nodes);
    return {
      parts: pieces(f),
      spots: f.rooms.map((r) => furnish(f, r).spots),
      mid: { x: b.x + b.w / 2, y: b.y + b.h / 2 },
    };
  }, [f]);
  const all = spots.flat();
  return (
    <>
      <defs>
        <pattern id="planWood" width="1400" height="360" patternUnits="userSpaceOnUse">
          <rect width="1400" height="360" fill="#ecdcc3" />
          <path d="M0 0H1400M0 180H1400M420 0V180M1120 180V360" stroke="#d9c19d" strokeWidth="12" />
        </pattern>
        <pattern id="planTile" width="600" height="600" patternUnits="userSpaceOnUse">
          <rect width="600" height="600" fill="#e6e8e2" />
          <path d="M0 0H600M0 0V600" stroke="#cbd0c8" strokeWidth="14" />
        </pattern>
        <pattern id="planStone" width="1200" height="600" patternUnits="userSpaceOnUse">
          <rect width="1200" height="600" fill="#f0eadf" />
          <path d="M0 0H1200M0 0V600" stroke="#dcd2c1" strokeWidth="14" />
        </pattern>
      </defs>
      {f.rooms.map((r) => (
        <polygon
          key={r.id}
          points={r.contour.map((p) => p.x + "," + p.y).join(" ")}
          fill={
            /bath|toilet/i.test(r.type)
              ? "url(#planTile)"
              : /hall|corridor|stairs|storage|boiler/i.test(r.type)
                ? "url(#planStone)"
                : "url(#planWood)"
          }
        />
      ))}
      {f.stairs.map((s, i) => {
        const wide = s.widthMm > s.lengthMm,
          n = 12;
        return (
          <g key={i} fill="#fffdf8" stroke={line} strokeWidth={16}>
            {Array.from({ length: n }, (_, j) => (
              <rect
                key={j}
                x={s.x + (wide ? (j * s.widthMm) / n : 0)}
                y={s.y + (wide ? 0 : (j * s.lengthMm) / n)}
                width={wide ? s.widthMm / n : s.widthMm}
                height={wide ? s.lengthMm : s.lengthMm / n}
              />
            ))}
            <path
              strokeWidth={50}
              stroke="#efe3d0"
              d={
                wide
                  ? `M${s.x} ${s.y + s.lengthMm / 2}h${s.widthMm * 0.8}`
                  : `M${s.x + s.widthMm / 2} ${s.y}v${s.lengthMm * 0.8}`
              }
            />
          </g>
        );
      })}
      {all.map((s, i) => (
        <Symbol key={i} s={s} />
      ))}
      {parts
        .filter((p) => p.low === 0 && p.kind === "wall")
        .map((p, i) => (
          <rect key={i} x={p.x - p.w / 2} y={p.y - p.d / 2} width={p.w} height={p.d} fill="#3a312a" />
        ))}
      {/* Стены сходятся осями, поэтому угол дополняется квадратом. */}
      {f.nodes.map((n) => {
        const t = Math.max(
          ...f.walls
            .filter((w) => w.from === n.id || w.to === n.id)
            .map((w) => w.thicknessMm),
        );
        return <rect key={n.id} x={n.x - t / 2} y={n.y - t / 2} width={t} height={t} fill="#3a312a" />;
      })}
      {parts
        .filter((p) => p.kind === "window")
        .map((p) => (
          <g key={p.id} stroke="#3a312a" strokeWidth={18}>
            <rect x={p.x - p.w / 2} y={p.y - p.d / 2} width={p.w} height={p.d} fill="#fbfaf6" />
            <path
              stroke="#6f98a6"
              strokeWidth={34}
              d={p.horizontal ? `M${p.x - p.w / 2} ${p.y}h${p.w}` : `M${p.x} ${p.y - p.d / 2}v${p.d}`}
            />
          </g>
        ))}
      {parts
        .filter((p) => p.kind === "door")
        .map((p) => (
          <DoorMark key={p.id} p={p} f={f} spots={all} mid={mid} />
        ))}
      {labels &&
        f.rooms.map((r, i) => {
          const b = bounds(r.contour),
            fit = ((b.w - 200) * 1.6) / r.name.length,
            size = Math.min(250, fit),
            look = {
              pointerEvents: "none",
              textAnchor: "middle",
              fontWeight: 500,
              fill: "#2f2620",
              stroke: "#fbf6ec",
              strokeWidth: 90,
              strokeLinejoin: "round",
              style: { paintOrder: "stroke" },
            } as const,
            sides = roomSize(r),
            at = labelAt(r, spots[i], Math.max(r.name.length * size * 0.58, sides.length * 105), 800);
          return (
            <g key={r.id}>
              {/* На карточке в телефоне видно только крупное название. */}
              <text {...look} className="roomLabel short" x={b.x + b.w / 2} y={at.y} fontSize={Math.min(460, fit)}>
                {r.name}
              </text>
              <text {...look} className="roomLabel" x={at.x} y={at.y - 180} fontSize={size}>
                {r.name}
                <tspan x={at.x} dy={270} fontSize={215} fontWeight={400} fill="#6b5a49">
                  {m2(r)}
                </tspan>
                {sides && (
                  <tspan x={at.x} dy={240} fontSize={190} fontWeight={400} fill="#6b5a49">
                    {sides}
                  </tspan>
                )}
              </text>
            </g>
          );
        })}
    </>
  );
}
/** Стрелка на север: он всегда сверху чертежа. */
function North({ x, y, size }: { x: number; y: number; size: number }) {
  return (
    <g className="north" transform={`translate(${x} ${y}) scale(${size / 100})`} fill="#6b5a49">
      <title>Север</title>
      <path d="M0 -10L26 60L0 44L-26 60Z" />
      <text y={-18} textAnchor="middle" fontSize={44}>
        С
      </text>
    </g>
  );
}
const metres = (mm: number) => (mm / 1000).toLocaleString("ru") + " м";
export function MapView({
  floor: f,
  choose,
  mini = false,
  bare = false,
  pos,
}: {
  floor: Floor;
  choose?: (r: Room) => void;
  mini?: boolean;
  /** Без подписей и размеров: для маленьких превью. */
  bare?: boolean;
  pos?: Point;
}) {
  // Размеры внутренние, от стены до стены.
  const { x, y, w, h } = bounds(mini ? f.nodes : f.rooms.flatMap((r) => r.contour)),
    pad = mini ? 250 : bare ? 520 : 1120;
  return (
    <svg
      className="map"
      aria-label="План этажа"
      viewBox={[x - pad, y - pad, w + pad * 2, h + pad * 2].join(" ")}
    >
      {mini ? <MiniDrawing f={f} /> : <Drawing f={f} labels={!bare} />}
      {!mini && !bare && (
        <g fontSize="230" fill="#6b5a49" stroke="#a89680" strokeWidth={14}>
          <path fill="none" d={`M${x} ${y - 640}h${w}M${x} ${y - 730}v180M${x + w} ${y - 730}v180M${x - 640} ${y}v${h}M${x - 730} ${y}h180M${x - 730} ${y + h}h180`} />
          <g stroke="none" textAnchor="middle">
            <text x={x + w / 2} y={y - 720}>
              {metres(w)}
            </text>
            <text transform={`translate(${x - 720} ${y + h / 2}) rotate(-90)`}>{metres(h)}</text>
          </g>
        </g>
      )}
      {!mini && !bare && <North x={x - 680} y={y - 620} size={600} />}
      {choose &&
        f.rooms.map((r) => (
          <g
            key={r.id}
            className="clickroom"
            tabIndex={0}
            role="button"
            aria-label={r.name}
            onKeyDown={(e) => {
              if (e.key === "Enter") choose(r);
            }}
            onClick={() => choose(r)}
          >
            <polygon points={r.contour.map((p) => p.x + "," + p.y).join(" ")} fill="transparent" />
          </g>
        ))}
      {pos && (
        <g pointerEvents="none">
          <circle cx={pos.x} cy={pos.y} r="520" fill="#ffbe4722" />
          <circle cx={pos.x} cy={pos.y} r="245" fill="#ffc665" />
        </g>
      )}
    </svg>
  );
}
/** Белая схема для мини-карты поверх фотографии и 3D. */
function MiniDrawing({ f }: { f: Floor }) {
  const parts = pieces(f);
  return (
    <>
      {f.rooms.map((r) => (
        <polygon key={r.id} points={r.contour.map((p) => p.x + "," + p.y).join(" ")} fill="#ffffff06" />
      ))}
      {parts
        .filter((b) => b.low === 0 && b.kind === "wall")
        .map((b, i) => (
          <rect key={i} x={b.x - b.w / 2} y={b.y - b.d / 2} width={b.w} height={b.d} fill="white" />
        ))}
      {parts
        .filter((b) => b.kind !== "wall")
        .map((b) => {
          const l = b.horizontal ? b.w : b.d;
          return (
            <g
              key={b.id}
              transform={`translate(${b.x} ${b.y}) rotate(${b.horizontal ? 0 : 90})`}
              fill="none"
              stroke="white"
              opacity={0.7}
              strokeWidth={45}
            >
              {b.kind === "door" ? (
                <path d={`M${-l / 2} 0 v${-l} a${l} ${l} 0 0 1 ${l} ${l}`} />
              ) : (
                <rect x={-l / 2} y={-60} width={l} height={120} fill="#92c3ce" />
              )}
            </g>
          );
        })}
      {f.stairs.map((s, i) =>
        Array.from({ length: 12 }, (_, j) => (
          <rect
            key={i + "." + j}
            x={s.x + (s.widthMm > s.lengthMm ? (j * s.widthMm) / 12 : 0)}
            y={s.y + (s.widthMm > s.lengthMm ? 0 : (j * s.lengthMm) / 12)}
            width={s.widthMm > s.lengthMm ? s.widthMm / 12 : s.widthMm}
            height={s.widthMm > s.lengthMm ? s.lengthMm : s.lengthMm / 12}
            stroke="#766"
            strokeWidth="22"
            fill="#ddd"
          />
        )),
      )}
      {f.rooms.map((r) => {
          const a = bounds(r.contour);
          return (
            <g
              pointerEvents="none"
              key={r.id}
              transform={"translate(" + a.x + " " + a.y + ")"}
              fill="none"
              stroke="#fffe"
              strokeWidth="24"
            >
              {/bedroom|children/i.test(r.type) && (
                <>
                  <rect
                    x={a.w * 0.24}
                    y={130}
                    width={a.w * 0.52}
                    height={a.h * 0.42}
                    rx={55}
                  />
                  <path d={"M" + a.w * 0.24 + " 580h" + a.w * 0.52} />
                </>
              )}
              {/living/i.test(r.type) && (
                <>
                  <rect
                    x={170}
                    y={a.h * 0.51}
                    width={a.w * 0.22}
                    height={a.h * 0.33}
                    rx={95}
                  />
                  <circle cx={a.w / 2} cy={a.h * 0.25} r={a.w * 0.16} />
                  {[-1, 1].map((s) => (
                    <circle
                      key={s}
                      cx={a.w * (0.5 + s * 0.23)}
                      cy={a.h * 0.25}
                      r={a.w * 0.06}
                    />
                  ))}
                </>
              )}
              {/bathroom/i.test(r.type) && (
                <rect
                  x={a.w * 0.62}
                  y={110}
                  width={a.w * 0.28}
                  height={a.h * 0.8}
                  rx={110}
                />
              )}
            </g>
          );
        })}
    </>
  );
}
/** Генплан: дом, гараж, бассейн, терраса, дорожка и зелень на участке. */
export function SiteView({ plan, bare = false }: { plan: Plan; bare?: boolean }) {
  const s = plan.site!,
    green = useMemo(() => planting(plan), [plan]),
    home = footprint(plan),
    car = parking(plan),
    pad = 1400,
    // На карточке дом в середине, а вокруг видно ближнюю часть участка.
    frame = Math.max(home.w * 1.85, home.h * 2.5);
  const looks: Record<string, [string, string]> = {
    pool: ["#a9d3da", "Бассейн"],
    garage: ["#cfc4b4", "Гараж"],
    canopy: ["#ddd3c4", "Навес"],
    driveway: ["#d8cdbd", ""],
    terrace: ["#d2ab7e", "Терраса"],
  };
  return (
    <svg
      className="map"
      aria-label="План участка"
      viewBox={(bare
        ? [home.x + home.w / 2 - frame / 2, home.y + home.h / 2 - frame * 0.375, frame, frame * 0.75]
        : [-pad, -pad, s.widthMm + pad * 2, s.lengthMm + pad * 2]
      ).join(" ")}
      preserveAspectRatio={bare ? "xMidYMid slice" : undefined}
    >
      <rect x={-60000} y={-60000} width={160000} height={160000} fill={bare ? "#cfd2b2" : "none"} />
      <rect width={s.widthMm} height={s.lengthMm} rx={bare ? 0 : 250} fill="#cfd2b2" />
      {pathway(plan).map((p, i) => (
        <rect key={i} x={p.x - 600} y={p.y - 260} width={1200} height={520} rx={40} fill="#f0eadf" />
      ))}
      {[...s.objects]
        .sort((a) => (/driveway/i.test(a.type) ? -1 : 1))
        .map((o, i) => {
          const look = looks[o.type.toLowerCase()];
          if (!look) return null;
          const pool = /pool/i.test(o.type);
          return (
            <g key={i}>
              <rect x={o.x} y={o.y} width={o.widthMm} height={o.lengthMm} rx={pool ? 300 : 40} fill={look[0]} stroke={pool ? "#f6f1e6" : "#a89680"} strokeWidth={pool ? 260 : 30} />
              {!bare && look[1] && (
                <text x={o.x + o.widthMm / 2} y={o.y + o.lengthMm / 2 + 220} textAnchor="middle" fontSize={Math.min(700, (o.widthMm * 1.6) / look[1].length)} fill="#2f2620">
                  {look[1]}
                </text>
              )}
            </g>
          );
        })}
      {car && (
        <g transform={`translate(${car.x} ${car.y}) rotate(${car.across ? 90 : 0})`} stroke="#8b7862" strokeWidth={30} fill="#fffdf8">
          <rect x={-960} y={-2300} width={1920} height={4600} rx={520} />
          <rect x={-760} y={-900} width={1520} height={2500} rx={300} fill="#c9d3d4" />
        </g>
      )}
      {[...green.shrubs.map((p) => ({ ...p, r: 430 * p.k })), ...green.trees.map((p) => ({ ...p, r: 1900 * p.k }))].map((p, i) => (
        <g key={i}>
          <circle cx={p.x} cy={p.y} r={p.r} fill="#a3ad7f" opacity={0.85} />
          <circle cx={p.x - p.r * 0.2} cy={p.y - p.r * 0.2} r={p.r * 0.6} fill="#b7c092" />
        </g>
      ))}
      <rect x={home.x - 250} y={home.y - 250} width={home.w + 500} height={home.h + 500} fill="#fbf6ec" />
      <g transform={`translate(${s.houseOffset.x} ${s.houseOffset.y})`}>
        <Drawing f={plan.floors[0]} labels={false} />
      </g>
      {!bare && (
        <g fontSize={560} fill="#6b5a49" textAnchor="middle">
          <text x={s.widthMm / 2} y={-300}>
            {metres(s.widthMm)}
          </text>
          <text transform={`translate(-300 ${s.lengthMm / 2}) rotate(-90)`}>{metres(s.lengthMm)}</text>
        </g>
      )}
      {!bare && <North x={-700} y={-700} size={1200} />}
    </svg>
  );
}
/** Картинка проекта для карточки: у дома участок, у квартиры план. */
export function Cover({ plan }: { plan: Plan }) {
  return plan.site ? <SiteView plan={plan} bare /> : <MapView floor={plan.floors[0]} bare />;
}
