import { useMemo, useEffect } from "react";
import { RoundedBox } from "@react-three/drei";
import * as T from "three";
import { Finish, useFinishes } from "./Finishes";
import type { Layout } from "./layout";
type XYZ = [number, number, number];
function Box({
  at,
  size,
  c,
  rad = 0.014,
}: {
  at: XYZ;
  size: XYZ;
  c: string;
  rad?: number;
}) {
  return (
    <RoundedBox
      position={at}
      args={size}
      radius={Math.min(rad, ...size.map((x) => x * 0.44))}
      smoothness={2}
      castShadow
      receiveShadow
    >
      <Finish tone={c} />
    </RoundedBox>
  );
}
function Quilt({ width, child }: { width: number; child: boolean }) {
  const [, fabric] = useFinishes();
  const geo = useMemo(() => {
    const g = new T.PlaneGeometry(width + 0.42, 1.71, 70, 55);
    g.rotateX(-Math.PI / 2);
    const pos = g.attributes.position;
    for (let i = 0; i < pos.count; i++) {
      const u = pos.getX(i),
        v = pos.getZ(i);
      const side = Math.max(0, Math.abs(u) - width * 0.48),
        edge = Math.max(0, v - 0.705);
      const crease =
        Math.sin(u * 21 + v * 2) * 0.009 +
        Math.sin(u * 46 - v * 6) * 0.005 +
        Math.sin(v * 8 + u * 6) * 0.012;
      pos.setXYZ(
        i,
        u - Math.sign(u) * side * 0.82,
        0.665 -
          (side + edge) * 0.88 +
          crease +
          Math.exp(-((v + 0.77) ** 2) * 120) * 0.051,
        v - edge * 0.8,
      );
    }
    g.computeVertexNormals();
    return g;
  }, [width]);
  useEffect(() => () => geo.dispose(), [geo]);
  return (
    <mesh geometry={geo} position-z={0.248} castShadow receiveShadow>
      <meshPhysicalMaterial
        map={fabric}
        bumpMap={fabric}
        bumpScale={0.004}
        color={child ? "#95a99f" : "#ddd0bb"}
        side={T.DoubleSide}
        roughness={0.92}
        sheen={0.4}
      />
    </mesh>
  );
}
function Bed({ a }: { a: Layout }) {
  const width = a.single ? 1.01 : 1.62;
  return (
    <group position={[0, 0, -a.d / 2 + 1.1]}>
      <Box at={[0, 0.17, 0]} size={[width - 0.12, 0.31, 1.93]} c="#70462e" />
      <Box at={[0, 0.32, 0]} size={[width, 0.23, 2]} c="#b4a493" rad={0.08} />
      <Box
        at={[0, 0.514, 0]}
        size={[width, 0.208, 2]}
        c="#fff6eb"
        rad={0.077}
      />
      <Box
        at={[0, 0.52, -1.023]}
        size={[width + 0.07, 0.78, 0.125]}
        c="#b4a493"
        rad={0.038}
      />
      {(a.single ? [0] : [-0.39, 0.39]).map((x) => (
        <group
          key={x}
          position={[x, 0.716, -0.66]}
          rotation={[0.24, 0.06 * x, 0]}
        >
          <Box
            at={[0, 0, 0]}
            size={[0.711, 0.205, 0.45]}
            c="#fff"
            rad={0.095}
          />
          <Box
            at={[0, 0.022, 0.184]}
            size={[0.54, 0.203, 0.297]}
            c={a.single ? "#c9b197" : "#d3b796"}
            rad={0.09}
          />
        </group>
      ))}
      <Quilt width={width} child={a.single} />
      <Box
        at={[0, 0.695, 0.63]}
        size={[width + 0.035, 0.068, 0.42]}
        c={a.single ? "#c9b197" : "#aa5e35"}
        rad={0.032}
      />
      <mesh rotation-x={-Math.PI / 2} position={[0, 0.008, 0.54]} receiveShadow>
        <planeGeometry args={[Math.min(a.w - 0.15, width + 0.92), 2.2]} />
        <Finish tone="#bba180" />
      </mesh>
      {a.w > width + 1.09 &&
        [-1, 1].map((i) => (
          <group key={i} position={[i * (width / 2 + 0.292), 0, -0.78]}>
            <Box at={[0, 0.25, 0]} size={[0.44, 0.46, 0.46]} c="#795139" />
            <Box at={[0, 0.494, 0]} size={[0.45, 0.035, 0.47]} c="#e7d8c5" />
            <Box
              at={[0, 0.32, 0.235]}
              size={[0.133, 0.019, 0.026]}
              c="#ba9458"
            />
            <mesh position-y={0.605}>
              <sphereGeometry args={[0.1, 24, 16]} />
              <Finish tone="#796557" />
            </mesh>
            <mesh position-y={0.781}>
              <cylinderGeometry args={[0.11, 0.15, 0.19, 32]} />
              <meshStandardMaterial
                color="#f7e5c9"
                emissive="#ffb561"
                emissiveIntensity={0.67}
              />
            </mesh>
          </group>
        ))}
    </group>
  );
}
export function Furniture({ a }: { a: Layout }) {
  const l = Math.min(1.72, a.d - 0.08);
  return (
    <>
      {a.bed && <Bed a={a} />}
      {a.bath && (
        <group position={[a.w / 2 - 0.412, 0, 0]}>
          <Box
            at={[0, 0.198, 0]}
            size={[0.77, 0.398, l]}
            c="#f9f6ee"
            rad={0.085}
          />
          {[-1, 1].map((i) => (
            <group key={i}>
              <Box
                at={[i * 0.337, 0.456, 0]}
                size={[0.092, 0.19, l]}
                c="#fffef9"
                rad={0.044}
              />
              <Box
                at={[0, 0.456, i * (l / 2 - 0.05)]}
                size={[0.63, 0.19, 0.1]}
                c="#fffef9"
                rad={0.044}
              />
            </group>
          ))}
          <mesh position-y={0.43}>
            <boxGeometry args={[0.608, 0.022, l - 0.17]} />
            <meshPhysicalMaterial
              color="#a3c7c6"
              roughness={0.13}
              clearcoat={1}
            />
          </mesh>
          <Box
            at={[0.29, 1.19, -l * 0.36]}
            size={[0.026, 1.55, 0.026]}
            c="#ba9458"
          />
          <Box
            at={[0.147, 1.96, -l * 0.36]}
            size={[0.32, 0.024, 0.028]}
            c="#ba9458"
          />
          <mesh position={[0, 1.93, -l * 0.36]}>
            <cylinderGeometry args={[0.117, 0.117, 0.035, 24]} />
            <Finish tone="#ba9458" />
          </mesh>
          <mesh position={[-0.31, 1.245, -l * 0.28]}>
            <boxGeometry args={[0.014, 1.44, l * 0.395]} />
            <meshPhysicalMaterial
              transparent
              opacity={0.21}
              color="#bfe6ee"
              roughness={0.1}
              depthWrite={false}
            />
          </mesh>
        </group>
      )}
      {a.vanity && (
        <group position={[-a.w / 2 + 0.24, 0, -a.d * 0.19]}>
          <Box at={[0, 0.49, 0]} size={[0.443, 0.53, 0.717]} c="#795139" />
          <Box at={[0, 0.777, 0]} size={[0.461, 0.054, 0.732]} c="#e7d8c5" />
          <mesh position-y={0.844}>
            <cylinderGeometry args={[0.19, 0.14, 0.098, 32]} />
            <meshStandardMaterial color="#fff" />
          </mesh>
          <mesh position={[-0.2, 1.42, 0]} rotation-z={Math.PI / 2}>
            <cylinderGeometry args={[0.319, 0.319, 0.035, 52]} />
            <meshStandardMaterial
              color="#ddd8d0"
              metalness={0.84}
              roughness={0.18}
            />
          </mesh>
        </group>
      )}
      {a.cabinet && (
        <group position={[-a.w / 2 + 0.214, 0, 0]}>
          {[-1, 1].map((s) => (
            <group key={s} position={[0, 0, s * 0.333]}>
              <Box at={[0, 1.12, 0]} size={[0.401, 2.24, 0.655]} c="#795139" />
              <Box
                at={[0.218, 1.24, -s * 0.264]}
                size={[0.04, 0.514, 0.023]}
                c="#ba9458"
              />
            </group>
          ))}
        </group>
      )}
    </>
  );
}
