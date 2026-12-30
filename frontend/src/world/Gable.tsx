import { useEffect, useMemo } from "react";
import * as T from "three";
import { bounds, type Plan } from "../geometry";
import { Boxes, type Solid } from "./Boxes";
import type { Materials } from "./materials";
import { entrance } from "./site";
import { gableProfile } from "../roof";
const thick = 0.14;
/**
 * Двускатная крыша с обшитыми рейкой фронтонами.
 * Конёк идёт вдоль x, начало координат — середина дома на верху стен.
 */
export function Gable({
  l,
  d,
  kit,
  lamp,
  slope = 0.5,
  over = 0.55,
  gap,
  eaves,
}: {
  /** Длина вдоль конька и ширина поперёк, м. */
  l: number;
  d: number;
  kit: Materials;
  lamp: number;
  /** Подъём ската на метр. */
  slope?: number;
  /** Свес, м. */
  over?: number;
  /** Место, где свес со стороны +z прерывается щипцом над входом. */
  gap?: [number, number];
  /** Боковой свес начинается с этого x: ближе он прошёл бы сквозь потолок. */
  eaves?: number;
}) {
  const metal = kit.get("dark", { color: "#3a332d", roughness: 0.55 });
  const { rise: r, angle: a, length: wall } = gableProfile(d, slope),
    edge = wall + over,
    L = l + over * 2;
  const wedge = useMemo(() => {
    const g = new T.ExtrudeGeometry(
      new T.Shape([
        new T.Vector2(-d / 2, 0),
        new T.Vector2(d / 2, 0),
        new T.Vector2(0, r),
      ]),
      { depth: 0.2, bevelEnabled: false },
    );
    return g.rotateY(Math.PI / 2);
  }, [d, r]);
  useEffect(() => () => wedge.dispose(), [wedge]);
  const slats = useMemo(() => {
    const out: Solid[] = [],
      n = Math.floor(d / 0.095);
    for (let i = 0; i < n; i++) {
      const z = -d / 2 + ((i + 0.5) * d) / n,
        h = r - Math.abs(z) * slope - 0.03;
      if (h > 0.05)
        for (const k of [-1, 1])
          out.push([k * (l / 2 + 0.03), h / 2, z, 0.045, h, 0.06]);
    }
    return out;
  }, [l, d, r, slope]);
  return (
    <group>
      {[-1, 1].map((s) => {
        // Куски ската: от конька до стены и свес, у входа с разрывом.
        const parts = [[-L / 2, L / 2, 0, wall]];
        if (s > 0 && gap)
          parts.push([-L / 2, gap[0], wall, edge], [gap[1], L / 2, wall, edge]);
        else parts.push([eaves ?? -L / 2, L / 2, wall, edge]);
        return (
          <group key={s} position-y={r} rotation-x={s * a}>
            <Boxes
              m={metal}
              list={parts.map(([x0, x1, u0, u1]): Solid => [
                (x0 + x1) / 2,
                thick / 2 + 0.02,
                (s * (u0 + u1)) / 2,
                x1 - x0,
                thick,
                u1 - u0,
              ])}
            />
            <Boxes
              m={kit.get("walnut")}
              along="x"
              cast={false}
              list={parts.map(([x0, x1, u0, u1]): Solid => [
                (x0 + x1) / 2,
                0.01,
                (s * (u0 + u1)) / 2,
                x1 - x0 - 0.06,
                0.02,
                u1 - u0 - 0.03,
              ])}
            />
            {/* Фальцы металлической кровли. */}
            <Boxes
              m={metal}
              list={Array.from({ length: Math.round(L / 0.5) + 1 }, (_, i) => {
                const x = -L / 2 + (i * L) / Math.round(L / 0.5),
                  end =
                    (s > 0 && gap && x > gap[0] && x < gap[1]) ||
                    (eaves !== undefined && x < eaves)
                      ? wall
                      : edge;
                return [x, thick + 0.04, (s * end) / 2, 0.03, 0.05, end];
              })}
            />
          </group>
        );
      })}
      <Boxes
        m={metal}
        list={[[0, r + thick * 1.15 + 0.05, 0, L, 0.08, 0.34]]}
      />
      {[-l / 2, l / 2 - 0.2].map((x) => (
        <mesh
          key={x}
          geometry={wedge}
          position-x={x}
          material={kit.get("dark", { color: "#2a231e" })}
          castShadow
          receiveShadow
        />
      ))}
      <Boxes m={kit.get("walnut")} list={slats} />
      {/* Окно под коньком: вечером в нём горит свет. */}
      {r > 1.15 && (
        <>
          <Boxes
            m={metal}
            list={[-1, 1].map((k): Solid => [
              k * (l / 2 + 0.05),
              r * 0.4,
              0,
              0.1,
              r * 0.5 + 0.12,
              0.92,
            ])}
          />
          <Boxes
            cast={false}
            m={kit.get("matte", {
              color: "#4a4038",
              roughness: 0.15,
              emissive: new T.Color("#ffac5e"),
              emissiveIntensity: lamp * 0.9 + 0.02,
            })}
            list={[-1, 1].flatMap((k) =>
              [-0.21, 0.21].map((z): Solid => [
                k * (l / 2 + 0.095),
                r * 0.4,
                z,
                0.02,
                r * 0.5,
                0.38,
              ]),
            )}
          />
        </>
      )}
    </group>
  );
}
/** Крыша дома: конёк вдоль длинной стороны и щипец над входом. */
export function HouseRoof({
  plan,
  kit,
  lamp,
}: {
  plan: Plan;
  kit: Materials;
  lamp: number;
}) {
  const f = plan.floors[plan.floors.length - 1],
    b = bounds(f.nodes),
    e = entrance(plan),
    o = plan.site!.houseOffset;
  // Стены выступают за свои оси на половину толщины.
  const w = b.w / 1000 + 0.3,
    h = b.h / 1000 + 0.3,
    wide = w >= h,
    l = wide ? w : h,
    d = wide ? h : w,
    rise = (d / 2) * 0.5;
  // Крыша поворачивается так, чтобы вход оказался со стороны +z.
  const front = e && (wide ? e.dy : e.dx),
    turn = wide
      ? front === -1
        ? Math.PI
        : 0
      : front === -1
        ? -Math.PI / 2
        : Math.PI / 2;
  const cx = b.x + b.w / 2,
    cy = b.y + b.h / 2;
  const size = Math.min(4.4, l * 0.42),
    slope = Math.min(0.8, ((rise - 0.35) * 2) / size),
    limit = l / 2 - size / 2 - 0.5;
  let at = 0;
  if (e && front) {
    const x = (e.x - o.x - cx) / 1000,
      z = (e.y - o.y - cy) / 1000;
    at = T.MathUtils.clamp(
      Math.cos(turn) * x - Math.sin(turn) * z,
      -limit,
      limit,
    );
  }
  const metal = kit.get("dark", { color: "#3a332d", roughness: 0.55 }),
    side = at > 0 ? -1 : 1;
  return (
    <group
      position={[cx / 1000, f.heightMm / 1000, cy / 1000]}
      rotation-y={turn}
    >
      <Gable
        l={l}
        d={d}
        kit={kit}
        lamp={lamp}
        gap={front ? [at - size / 2 - 0.3, at + size / 2 + 0.3] : undefined}
      />
      {!!front && (
        // Второй скат пересекает первый: торец щипца стоит в плоскости фасада, хвост спрятан под коньком.
        <group position={[at, 0, d / 4]} rotation-y={-Math.PI / 2}>
          <Gable
            l={d / 2}
            d={size}
            kit={kit}
            lamp={lamp}
            slope={slope}
            over={0.4}
            eaves={d / 4}
          />
        </group>
      )}
      <group position-y={rise} rotation-x={Math.atan(0.5)}>
        {[0.2, 0.36].map((k) => (
          <group key={k} position={[side * l * k, thick + 0.06, d * 0.3]}>
            <Boxes m={metal} list={[[0, 0, 0, 0.86, 0.1, 1.26]]} />
            <Boxes
              m={kit.get("black", { color: "#2b3a45", roughness: 0.06 })}
              list={[[0, 0.055, 0, 0.72, 0.02, 1.12]]}
            />
          </group>
        ))}
      </group>
      <Boxes
        m={kit.get("darkStone")}
        list={[
          [side * l * 0.27, (rise + 0.8) / 2, -d * 0.14, 0.8, rise + 0.8, 0.6],
        ]}
      />
      <Boxes
        m={metal}
        list={[[side * l * 0.27, rise + 0.85, -d * 0.14, 0.94, 0.07, 0.74]]}
      />
    </group>
  );
}
