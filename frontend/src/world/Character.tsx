import { useAnimations, useGLTF } from "@react-three/drei";
import { useFrame } from "@react-three/fiber";
import { useEffect, useMemo, useRef, type RefObject } from "react";
import * as T from "three";
import { SkeletonUtils } from "three-stdlib";
import type { Materials } from "./materials";
/** Скорость, при которой стопа не скользит по полу, для каждой анимации, м/с. */
const stride = { Walk_Loop: 1.05, Jog_Fwd_Loop: 3.5 };
/** У модели нет развёртки. Волокна дерева идут вдоль тела, узор считается по исходной позе в метрах. */
function grain(g: T.BufferGeometry) {
  if (g.userData.grain) return;
  g.userData.grain = true;
  g.computeBoundingBox();
  const p = g.attributes.position,
    { min, max } = g.boundingBox!,
    k = 1.8 / (max.y - min.y),
    uv = new Float32Array(p.count * 2);
  for (let i = 0; i < p.count; i++) {
    uv[i * 2] = (p.getX(i) + p.getZ(i) * 0.8) * k * 1.8;
    uv[i * 2 + 1] = p.getY(i) * k * 1.8;
  }
  g.setAttribute("uv", new T.BufferAttribute(uv, 2));
}
/** Деревянный манекен художника на готовом скелете с анимациями. */
export function Character({
  dark,
  speed,
  kit,
}: {
  dark: boolean;
  kit: Materials;
  /** Настоящая скорость на полу, м/с. */
  speed: RefObject<number>;
}) {
  const { scene, animations } = useGLTF("/models/characters/mannequin.glb", false);
  const body = useMemo(() => SkeletonUtils.clone(scene), [scene]);
  useEffect(() => {
    const wood = kit.get("oak", {
        color: dark ? "#8f684c" : "#f6ead8",
        roughness: 0.7,
      }),
      joint = kit.get("walnut", { color: dark ? "#5d4433" : "#cfab88" });
    body.traverse((o) => {
      const mesh = o as T.SkinnedMesh;
      if (!mesh.isMesh) return;
      mesh.castShadow = mesh.receiveShadow = true;
      mesh.frustumCulled = false;
      grain(mesh.geometry);
      mesh.userData.joint ??= /joint/i.test((mesh.material as T.Material).name);
      mesh.material = mesh.userData.joint ? joint : wood;
    });
  }, [body, kit, dark]);
  const root = useRef<T.Group>(null);
  const { actions } = useAnimations(animations, root);
  useEffect(() => {
    for (const name of ["Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop"]) {
      const a = actions[name];
      a?.reset().play();
      a?.setEffectiveWeight(name === "Idle_Loop" ? 1 : 0);
    }
  }, [actions]);
  const mix = useRef({ walk: 0, run: 0 });
  useFrame((_, dt) => {
    const v = speed.current,
      m = mix.current,
      step = Math.min(dt, 0.05);
    // Доли анимаций меняются плавно, поэтому старт, бег и остановка идут без рывков.
    m.walk = T.MathUtils.damp(m.walk, Math.min(1, v / 0.7), 10, step);
    m.run = T.MathUtils.damp(m.run, T.MathUtils.clamp((v - 1.8) / 1, 0, 1), 8, step);
    actions.Idle_Loop?.setEffectiveWeight(1 - m.walk);
    actions.Walk_Loop?.setEffectiveWeight(m.walk * (1 - m.run));
    actions.Jog_Fwd_Loop?.setEffectiveWeight(m.walk * m.run);
    actions.Walk_Loop?.setEffectiveTimeScale(T.MathUtils.clamp(v / stride.Walk_Loop, 0.5, 1.7));
    actions.Jog_Fwd_Loop?.setEffectiveTimeScale(T.MathUtils.clamp(v / stride.Jog_Fwd_Loop, 0.7, 1.3));
  });
  return (
    <group ref={root} scale={0.96}>
      <primitive object={body} />
    </group>
  );
}
useGLTF.preload("/models/characters/mannequin.glb", false);
