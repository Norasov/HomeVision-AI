import * as T from "three";
import { useMemo, useEffect } from "react";
import { RoundedBox } from "@react-three/drei";
import { Finish, useFinishes } from "./Finishes";
export function Curtains({
  width,
  height,
  offset,
}: {
  width: number;
  height: number;
  offset: number;
}) {
  const [, cloth] = useFinishes();
  const geometry = useMemo(() => {
    const g = new T.PlaneGeometry(0.58, height, 68, 12);
    const pos = g.attributes.position;
    for (let i = 0; i < pos.count; i++) {
      const u = pos.getX(i),
        v = pos.getY(i) / height;
      pos.setXYZ(
        i,
        u * (1 - v * 0.17),
        v * height,
        0.045 * Math.sin(65 * u + 0.9 * v) + 0.013 * Math.sin(132 * u + v),
      );
    }
    g.computeVertexNormals();
    return g;
  }, [height]);
  useEffect(() => () => geometry.dispose(), [geometry]);
  return (
    <>
      {[-1, 1].map((sign) => (
        <mesh
          key={sign}
          geometry={geometry}
          position={[sign * (width * 0.5 + 0.02), -0.23, offset]}
          castShadow
          receiveShadow
        >
          <meshStandardMaterial
            color="#eedac0"
            side={T.DoubleSide}
            map={cloth}
            bumpMap={cloth}
            bumpScale={0.006}
            roughness={0.91}
          />
        </mesh>
      ))}
    </>
  );
}
export function Chair({ x }: { x: number }) {
  return (
    <group position={[x, 0, 0]} rotation-y={x > 0 ? -0.08 : 0.1}>
      {[-1, 1].flatMap((i) =>
        [-1, 1].map((j) => (
          <mesh
            key={i + ":" + j}
            castShadow
            position={[i * 0.18, 0.223, j * 0.185]}
            rotation={[j * -0.07, 0, i * 0.074]}
          >
            <cylinderGeometry args={[0.025, 0.017, 0.45, 12]} />
            <Finish tone="#71452a" />
          </mesh>
        )),
      )}
      <RoundedBox
        position={[0, 0.465, 0]}
        args={[0.49, 0.114, 0.51]}
        radius={0.046}
        smoothness={4}
        castShadow
        receiveShadow
      >
        <Finish tone="#c59a70" />
      </RoundedBox>
      {[-1, 1].map((i) => (
        <mesh
          key={i}
          castShadow
          position={[Math.sign(x) * 0.21, 0.615, i * 0.185]}
        >
          <cylinderGeometry args={[0.019, 0.019, 0.4]} />
          <Finish tone="#71452a" />
        </mesh>
      ))}
      <RoundedBox
        position={[Math.sign(x) * 0.22, 0.8, 0]}
        args={[0.075, 0.248, 0.52]}
        radius={0.03}
        smoothness={3}
        castShadow
        receiveShadow
      >
        <Finish tone="#61402a" />
      </RoundedBox>
    </group>
  );
}
export function Plant({ x, y, z }: { x: number; y: number; z: number }) {
  const leaves = useMemo(() => {
    const geometry = new T.SphereGeometry(1, 8, 6);
    const matrices = new T.InstancedMesh(
      geometry,
      new T.MeshStandardMaterial({ roughness: 0.72 }),
      100,
    );
    const helper = new T.Object3D();
    for (let i = 0; i < 100; i++) {
      const a = i * 2.39996,
        r = 0.12 + (0.23 * (i % 11)) / 11,
        h = 0.28 + (i % 17) * 0.041;
      helper.position.set(Math.cos(a) * r * 0.66, h, Math.sin(a) * r * 0.66);
      helper.rotation.set(0.18 * Math.sin(a), -a, 0.24 + (i % 5) * 0.19);
      helper.scale.set(r * 0.63, 0.012, 0.038);
      helper.updateMatrix();
      matrices.setMatrixAt(i, helper.matrix);
      matrices.setColorAt(
        i,
        new T.Color(["#566637", "#334627", "#8b914c", "#627438"][i % 4]),
      );
    }
    matrices.castShadow = true;
    return matrices;
  }, []);
  useEffect(
    () => () => {
      leaves.geometry.dispose();
      (leaves.material as T.Material).dispose();
      leaves.dispose();
    },
    [leaves],
  );
  return (
    <group position={[x, y, z]}>
      <mesh castShadow position-y={0.136}>
        <cylinderGeometry args={[0.164, 0.115, 0.272, 36]} />
        <Finish tone="#e7d8c5" />
      </mesh>
      <mesh position-y={0.274}>
        <cylinderGeometry args={[0.146, 0.146, 0.009]} />
        <meshStandardMaterial color="#33231b" />
      </mesh>
      <mesh position-y={0.59}>
        <cylinderGeometry args={[0.007, 0.022, 0.69]} />
        <Finish tone="#71452a" />
      </mesh>
      <primitive object={leaves} />
    </group>
  );
}
export function Coffee({ z }: { z: number }) {
  return (
    <group position={[0, 0.46, z]}>
      {[0, 1].map((i) => (
        <group
          key={i}
          position={[0.05, i * 0.044, -0.18]}
          rotation-y={i * 0.26}
        >
          <RoundedBox
            args={[0.37, 0.04, 0.26]}
            radius={0.003}
            position-y={0.02}
            castShadow
          >
            <meshStandardMaterial color={i ? "#e6dbc4" : "#695c49"} />
          </RoundedBox>
          <mesh position={[0.004, 0.021, 0]}>
            <boxGeometry args={[0.37, 0.031, 0.252]} />
            <meshStandardMaterial color="#f6ebd8" />
          </mesh>
        </group>
      ))}
      <mesh position={[0, 0.03, 0.24]} castShadow>
        <cylinderGeometry args={[0.142, 0.09, 0.06, 32]} />
        <meshStandardMaterial color="#5a3c24" roughness={0.28} />
      </mesh>
    </group>
  );
}
