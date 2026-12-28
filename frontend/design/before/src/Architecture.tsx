import { useMemo } from "react";
import { bounds, pieces, type Floor, type Plan } from "./geometry";
import { Finish } from "./Finishes";
type XYZ = [number, number, number];
function Solid({ p, s, c }: { p: XYZ; s: XYZ; c: string }) {
  return (
    <mesh position={p} castShadow receiveShadow>
      <boxGeometry args={s} />
      <Finish tone={c} />
    </mesh>
  );
}
function Facade({
  floor,
  evening,
  walk,
}: {
  floor: Floor;
  evening: boolean;
  walk: boolean;
}) {
  const parts = useMemo(() => pieces(floor), [floor]);
  const b = bounds(floor.nodes),
    x = (b.x + b.w / 2) / 1000,
    z = (b.y + b.h / 2) / 1000,
    h = floor.heightMm / 1000;
  return (
    <group>
      {(!walk || floor.number === 1) && (
        <Solid
          p={[x, 0.045, z]}
          s={[b.w / 1000 + 0.38, 0.09, b.h / 1000 + 0.38]}
          c="#524d49"
        />
      )}
      {parts
        .filter((part) => part.external)
        .map((part, i) => {
          const px = part.x / 1000,
            pz = part.y / 1000,
            width = (part.horizontal ? part.w : part.d) / 1000,
            thick = (part.horizontal ? part.d : part.w) / 1000,
            height = (part.high - part.low) / 1000;
          const sign = part.horizontal ? Math.sign(pz - z) : Math.sign(px - x);
          const accent =
            (part.horizontal ? px > x : pz < z) &&
            width > 1.1 &&
            floor.number === 2 &&
            height > h * 0.85;
          const count = Math.min(50, Math.floor(width / 0.127));
          return (
            <group
              key={i}
              position={[px, (part.high + part.low) / 2000, pz]}
              rotation-y={part.horizontal ? 0 : Math.PI / 2}
            >
              {part.kind === "wall" ? (
                <>
                  <Solid
                    p={[0, 0, 0]}
                    s={[width, height, thick]}
                    c={accent ? "#393029" : "#f7efe3"}
                  />
                  {accent &&
                    Array.from({ length: count }, (_, n) => (
                      <Solid
                        key={n}
                        p={[
                          ((n + 0.5) * width) / count - width / 2,
                          0,
                          sign * (thick / 2 + 0.035),
                        ]}
                        s={[(width / count) * 0.81, height - 0.22, 0.072]}
                        c={n % 3 ? "#795139" : "#45332a"}
                      />
                    ))}{" "}
                </>
              ) : part.kind === "window" ? (
                <>
                  <mesh position-z={sign * 0.032}>
                    <boxGeometry args={[width, height, 0.018]} />
                    <meshPhysicalMaterial
                      color={evening ? "#eeb97a" : "#627584"}
                      roughness={0.17}
                      metalness={0.45}
                      clearcoat={0.9}
                      emissive={evening ? "#ff9a3d" : "#223042"}
                      emissiveIntensity={evening ? 0.35 : 0.06}
                    />
                  </mesh>
                  {[-1, 0, 1].map((k) => (
                    <Solid
                      key={k}
                      p={[k * (width / 2 - 0.023), 0, sign * 0.077]}
                      s={[0.046, height, 0.105]}
                      c="#2f2d2c"
                    />
                  ))}
                  {[-1, 1].map((k) => (
                    <Solid
                      key={k}
                      p={[0, (k * height) / 2, sign * 0.087]}
                      s={[width, 0.064, 0.19]}
                      c="#302d29"
                    />
                  ))}
                </>
              ) : (
                <>
                  <Solid
                    p={[0, 0, sign * 0.056]}
                    s={[width, height, 0.085]}
                    c="#795139"
                  />
                  <Solid
                    p={[width * 0.32, 0, sign * 0.143]}
                    s={[0.036, 0.62, 0.055]}
                    c="#282725"
                  />
                  <Solid
                    p={[0, height / 2 + 0.17, sign * 0.71]}
                    s={[width + 1.4, 0.137, 1.73]}
                    c="#453c35"
                  />
                  <Solid
                    p={[0, -height / 2 + 0.059, sign * 0.62]}
                    s={[width + 0.85, 0.12, 1.19]}
                    c="#e7d8c5"
                  />
                  {[-1, 1].map((k) => (
                    <group
                      key={k}
                      position={[k * (width / 2 + 0.48), 0, sign * 0.29]}
                    >
                      <Solid
                        p={[0, 0.04, 0]}
                        s={[0.35, height + 0.31, 0.184]}
                        c="#795139"
                      />
                      <Solid
                        p={[0, -height / 2 + 0.28, sign * 0.32]}
                        s={[0.44, 0.55, 0.46]}
                        c="#524d49"
                      />
                      <mesh
                        position={[0, -height / 2 + 0.722, sign * 0.32]}
                        castShadow
                      >
                        <icosahedronGeometry args={[0.344, 2]} />
                        <meshStandardMaterial color="#46582d" flatShading />
                      </mesh>
                    </group>
                  ))}
                  {[-1, 1].map((k) => (
                    <mesh
                      key={k}
                      position={[k * (width / 2 + 0.48), 0.43, sign * 0.405]}
                    >
                      <boxGeometry args={[0.1, 0.48, 0.07]} />
                      <meshStandardMaterial
                        color="#514638"
                        emissive="#ffcd86"
                        emissiveIntensity={evening ? 2 : 0}
                      />
                    </mesh>
                  ))}
                </>
              )}
            </group>
          );
        })}
      {[-1, 1].flatMap((a) =>
        [-1, 1].map((c) => (
          <Solid
            key={a + "," + c}
            p={[x + (a * b.w) / 2000, h / 2, z + (c * b.h) / 2000]}
            s={[0.304, h, 0.304]}
            c="#f7efe3"
          />
        )),
      )}
      <Solid
        p={[x, h - 0.097, z]}
        s={[b.w / 1000 + 0.64, 0.208, b.h / 1000 + 0.64]}
        c="#39342f"
      />
    </group>
  );
}
export function Approach({ plan }: { plan: Plan }) {
  const f = plan.floors[0],
    site = plan.site;
  if (!site) return null;
  const door = pieces(f).find((b) => b.kind === "door" && b.external);
  if (!door) return null;
  const b = bounds(f.nodes);
  const axis = door.horizontal ? "y" : "x";
  const sign = Math.sign(
    door[axis] - b[axis] - (door.horizontal ? b.h : b.w) * 0.5,
  );
  const length =
    (((sign > 0 ? (door.horizontal ? site.lengthMm : site.widthMm) : 0) -
      door[axis] -
      site.houseOffset[axis]) *
      sign) /
    1000;
  const n = Math.min(Math.floor((length - 1.3) / 0.62), 32);
  return (
    <group
      position={[door.x / 1000, 0, door.y / 1000]}
      rotation-y={
        (door.horizontal ? 0 : Math.PI / 2) + (sign < 0 ? Math.PI : 0)
      }
    >
      {Array.from({ length: Math.max(n, 0) }, (_, i) => {
        const z = 1.52 + i * 0.62;
        const x =
          door.x + site.houseOffset.x + (door.horizontal ? 0 : z * sign * 1000);
        const y =
          door.y + site.houseOffset.y + (door.horizontal ? z * sign * 1000 : 0);
        if (
          site.objects.some(
            (s) =>
              x > s.x - 720 &&
              x < s.x + s.widthMm + 720 &&
              y > s.y - 720 &&
              y < s.y + s.lengthMm + 720,
          )
        )
          return null;
        return (
          <group key={i}>
            <Solid p={[0, 0.001, z]} s={[1.48, 0.056, 0.515]} c="#e7d8c5" />
            {i % 4 === 0 &&
              [-1, 1].map((u) => (
                <group key={u} position={[u * 0.91, 0.176, z]}>
                  <Solid p={[0, 0, 0]} s={[0.084, 0.395, 0.084]} c="#302d29" />
                  <mesh position-y={0.177}>
                    <boxGeometry args={[0.089, 0.084, 0.089]} />
                    <meshStandardMaterial
                      emissive="#ffd294"
                      emissiveIntensity={2}
                    />
                  </mesh>
                </group>
              ))}
          </group>
        );
      })}
    </group>
  );
}
export function Roof({ f }: { f: Floor }) {
  const b = bounds(f.nodes),
    w = b.w / 1000 + 0.86,
    d = b.h / 1000 + 0.86;
  return (
    <group
      position={[
        (b.x + b.w / 2) / 1000,
        f.heightMm / 1000,
        (b.y + b.h / 2) / 1000,
      ]}
    >
      <Solid p={[0, 0.052, 0]} s={[w, 0.15, d]} c="#755539" />
      <Solid p={[0, 0.154, 0]} s={[w + 0.06, 0.09, d + 0.06]} c="#52504c" />
      {[-1, 1].map((k) => (
        <group key={k}>
          <Solid
            p={[(k * (w - 0.08)) / 2, 0.256, 0]}
            s={[0.133, 0.16, d]}
            c="#34302e"
          />
          <Solid
            p={[0, 0.256, (k * (d - 0.08)) / 2]}
            s={[w, 0.16, 0.133]}
            c="#34302e"
          />
        </group>
      ))}
      <group position={[-w * 0.23, 0.264, -d * 0.23]}>
        <Solid p={[0, 0.03, 0]} s={[w * 0.26, 0.135, d * 0.21]} c="#343536" />
        <mesh position-y={0.115}>
          <boxGeometry args={[w * 0.25, 0.025, d * 0.2]} />
          <meshPhysicalMaterial
            color="#465d72"
            metalness={0.5}
            roughness={0.13}
            clearcoat={1}
          />
        </mesh>
        <Solid p={[0, 0.14, 0]} s={[0.053, 0.032, d * 0.21]} c="#393938" />
      </group>
    </group>
  );
}
export function Envelope({
  plan,
  level,
  full,
  walk,
  evening,
}: {
  plan: Plan;
  level: number;
  full: boolean;
  walk: boolean;
  evening: boolean;
}) {
  const y = plan.floors[level].elevationMm;
  return (
    <>
      {plan.floors.map(
        (f, i) =>
          (full || i < level || (walk && i > level)) && (
            <group key={f.number} position-y={(f.elevationMm - y) / 1000}>
              <Facade walk={walk} floor={f} evening={evening} />
              {i === plan.floors.length - 1 && <Roof f={f} />}
            </group>
          ),
      )}
    </>
  );
}
