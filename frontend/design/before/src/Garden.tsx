import { useFrame } from "@react-three/fiber";
import { useEffect, useMemo } from "react";
import * as T from "three";
function randomSource(seed: number) {
  return () => {
    seed = (seed * 16807) % 2147483647;
    return seed / 2147483647;
  };
}
function surface(water: boolean) {
  const size = 512,
    canvas = document.createElement("canvas");
  canvas.width = canvas.height = size;
  const ctx = canvas.getContext("2d")!,
    rand = randomSource(314);
  const pixels = ctx.createImageData(size, size);
  for (let y = 0; y < size; y++)
    for (let x = 0; x < size; x++) {
      const v = water
        ? 0.49 +
          0.21 *
            Math.sin(
              0.155 * y +
                Math.sin(0.065 * x + 0.035 * y) * 3 +
                Math.sin(0.084 * x + y * 0.057),
            ) +
          0.16 * Math.sin(0.14 * x + Math.sin(y * 0.067) * 3) +
          0.08 * Math.cos(0.26 * y + 0.11 * x)
        : rand();
      const i = 4 * (x + y * size);
      pixels.data[i] = water ? 37 + v * 27 : 63 + v * 55;
      pixels.data[i + 1] = water ? 132 + v * 37 : 88 + v * 57;
      pixels.data[i + 2] = water ? 154 + v * 21 : 40 + v * 46;
      pixels.data[i + 3] = 255;
    }
  ctx.putImageData(pixels, 0, 0);
  if (!water)
    for (let y = 0; y < 512; y += 128) {
      ctx.fillStyle = "#e4cc9020";
      ctx.fillRect(0, y, 512, 64);
    }
  const t = new T.CanvasTexture(canvas);
  t.wrapS = t.wrapT = T.MirroredRepeatWrapping;
  t.colorSpace = T.SRGBColorSpace;
  t.anisotropy = 8;
  return t;
}
export function Surface({
  w,
  d,
  water = false,
}: {
  w: number;
  d: number;
  water?: boolean;
}) {
  const texture = useMemo(() => {
    const map = surface(water);
    map.repeat.set(w / 6, d / 6);
    return map;
  }, [w, d, water]);
  useEffect(() => () => texture.dispose(), [texture]);
  useFrame(({ clock }) => {
    if (
      water &&
      !window.matchMedia("(prefers-reduced-motion: reduce)").matches
    ) {
      texture.offset.x = clock.elapsedTime * 0.013;
      texture.offset.y = clock.elapsedTime * 0.022;
    }
  });
  return (
    <mesh
      receiveShadow
      position={[0, water ? 0.085 : -0.017, 0]}
      rotation-x={-Math.PI / 2}
    >
      <planeGeometry args={[w, d]} />
      <meshPhysicalMaterial
        map={texture}
        bumpMap={texture}
        bumpScale={water ? 0.014 : 0.006}
        roughness={water ? 0.12 : 0.96}
        clearcoat={water ? 0.9 : 0}
        clearcoatRoughness={0.08}
      />
    </mesh>
  );
}
export function Trees({ points }: { points: [number, number, number][] }) {
  const mesh = useMemo(() => {
    const rand = randomSource(478),
      perTree = 560;
    const leaves = new T.InstancedMesh(
      new T.IcosahedronGeometry(1, 0),
      new T.MeshStandardMaterial({ roughness: 0.85 }),
      perTree * points.length,
    );
    const obj = new T.Object3D();
    points.forEach(([x, , z], n) => {
      const height = 1.1 + rand() * 0.95;
      for (let i = 0; i < perTree; i++) {
        const a = rand() * Math.PI * 2,
          t = rand() * 2 - 1,
          r = (0.55 + 0.48 * rand()) * Math.sqrt(1 - t * t),
          scale = 0.055 + rand() * 0.135;
        obj.position.set(
          x + Math.cos(a) * r,
          2.32 + t * height,
          z + Math.sin(a) * r,
        );
        obj.scale.set(scale * 1.18, scale, scale * 1.28);
        obj.rotation.set(rand(), rand() * 4, rand() * 4);
        obj.updateMatrix();
        leaves.setMatrixAt(n * perTree + i, obj.matrix);
        leaves.setColorAt(
          n * perTree + i,
          new T.Color().setHSL(
            0.2 + rand() * 0.065,
            0.35 + rand() * 0.18,
            0.22 + rand() * 0.14 + t * 0.054,
          ),
        );
      }
    });
    leaves.castShadow = true;
    leaves.receiveShadow = true;
    return leaves;
  }, [points]);
  useEffect(
    () => () => {
      mesh.geometry.dispose();
      (mesh.material as T.Material).dispose();
      mesh.dispose();
    },
    [mesh],
  );
  return (
    <>
      <primitive object={mesh} />
      {points.map(([x, , z], i) => (
        <mesh key={i} position={[x, 1.13, z]} castShadow>
          <cylinderGeometry args={[0.075, 0.144, 2.3, 10]} />
          <meshStandardMaterial color="#674332" />
        </mesh>
      ))}
    </>
  );
}
