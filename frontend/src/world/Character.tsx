import { useAnimations, useGLTF } from "@react-three/drei";
import { useFrame } from "@react-three/fiber";
import {
  useEffect,
  useLayoutEffect,
  useMemo,
  useRef,
  type RefObject,
} from "react";
import * as T from "three";
import { SkeletonUtils } from "three-stdlib";
import type { Materials } from "./materials";
const model = "/models/characters/man.glb";
/** Скорость, при которой стопа не скользит по полу, для каждой анимации, м/с. */
const stride = { Walk: 1.4, Run: 3.06 };
/** Человек на готовом скелете: стоит, идёт и бежит. */
export function Character({
  speed,
  kit,
}: {
  /** Свет комнаты, а на улице — неба. */
  kit: Materials;
  /** Настоящая скорость на полу, м/с. */
  speed: RefObject<number>;
}) {
  const { scene, animations } = useGLTF(model, false);
  // Тело создаётся один раз: анимации привязаны к его костям и у нового тела не заиграли бы.
  const body = useMemo(() => SkeletonUtils.clone(scene), [scene]);
  useLayoutEffect(() => {
    scene.traverse((o) => {
      const mesh = o as T.Mesh;
      if (!mesh.isMesh) return;
      const own = body.getObjectByName(mesh.name) as T.Mesh;
      own.material = kit.adopt(mesh.material as T.Material);
      own.castShadow = own.receiveShadow = true;
      own.frustumCulled = false;
    });
  }, [scene, body, kit]);
  const root = useRef<T.Group>(null);
  const { actions } = useAnimations(animations, root);
  useEffect(() => {
    for (const name of ["Idle", "Walk", "Run"]) {
      const a = actions[name];
      a?.reset().play();
      a?.setEffectiveWeight(name === "Idle" ? 1 : 0);
    }
  }, [actions]);
  const mix = useRef({ walk: 0, run: 0 });
  useFrame((_, dt) => {
    const v = speed.current,
      m = mix.current,
      step = Math.min(dt, 0.05);
    // Доли анимаций меняются плавно, поэтому старт, бег и остановка идут без рывков.
    m.walk = T.MathUtils.damp(m.walk, Math.min(1, v / 0.7), 10, step);
    m.run = T.MathUtils.damp(
      m.run,
      T.MathUtils.clamp((v - 1.8) / 1, 0, 1),
      8,
      step,
    );
    actions.Idle?.setEffectiveWeight(1 - m.walk);
    actions.Walk?.setEffectiveWeight(m.walk * (1 - m.run));
    actions.Run?.setEffectiveWeight(m.walk * m.run);
    actions.Walk?.setEffectiveTimeScale(
      T.MathUtils.clamp(v / stride.Walk, 0.5, 1.7),
    );
    actions.Run?.setEffectiveTimeScale(
      T.MathUtils.clamp(v / stride.Run, 0.7, 1.3),
    );
  });
  return (
    <group ref={root}>
      <primitive object={body} />
    </group>
  );
}
useGLTF.preload(model, false);
