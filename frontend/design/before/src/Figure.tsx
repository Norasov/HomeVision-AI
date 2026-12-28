import { useRef } from "react";
import * as THREE from "three";
import { useFrame } from "@react-three/fiber";
import { useFinishes } from "./Finishes";
type Triple = [number, number, number];
function Part({
  at,
  scale,
  dark,
  joint = false,
}: {
  at: Triple;
  scale: Triple;
  dark: boolean;
  joint?: boolean;
}) {
  const [grain] = useFinishes();
  return (
    <mesh position={at} scale={scale} castShadow receiveShadow>
      <sphereGeometry args={[1, 22, 16]} />
      <meshStandardMaterial
        color={
          dark ? (joint ? "#694a33" : "#d09765") : joint ? "#a57446" : "#e6bd88"
        }
        map={dark ? grain : undefined}
        bumpMap={grain}
        bumpScale={0.0025}
        roughness={0.44}
      />
    </mesh>
  );
}
function Limb({
  dark,
  side,
  leg,
  phase,
  weight,
}: {
  dark: boolean;
  side: number;
  leg: boolean;
  phase: React.RefObject<number>;
  weight: React.RefObject<number>;
}) {
  const upper = useRef<THREE.Group>(null),
    lower = useRef<THREE.Group>(null),
    tip = useRef<THREE.Group>(null);
  const a = leg ? 0.417 : 0.305,
    b = leg ? 0.404 : 0.257;
  useFrame(({ clock }) => {
    const t = phase.current + (side === 1 ? 0 : Math.PI),
      k = weight.current;
    const swing =
      Math.sin(t) * (0.42 + Math.max(0, k - 1) * 0.16) * Math.min(1, k);
    const knee =
      (0.08 +
        Math.pow(Math.max(0, Math.cos(t)), 2) *
          (0.65 + 0.43 * Math.max(0, k - 1))) *
      Math.min(1, k);
    upper.current!.rotation.x = leg
      ? swing + knee * 0.43
      : -swing + 0.02 * Math.sin(clock.elapsedTime * 2);
    lower.current!.rotation.x = leg ? -knee : 0.15 + k * 0.45;
    tip.current!.rotation.x = leg ? knee * 0.57 - swing : 0;
  });
  return (
    <group
      ref={upper}
      position={[side * (leg ? 0.091 : 0.218), leg ? 0 : 0.516, 0]}
      rotation-z={side * (leg ? 0.036 : 0.092)}
    >
      <Part
        at={[0, 0, 0]}
        scale={leg ? [0.078, 0.079, 0.078] : [0.067, 0.067, 0.067]}
        dark={dark}
        joint
      />
      <Part
        at={[0, -a * 0.49, 0]}
        scale={leg ? [0.085, 0.212, 0.096] : [0.056, 0.148, 0.058]}
        dark={dark}
      />
      <group ref={lower} position={[0, -a, 0]}>
        <Part
          at={[0, 0, 0]}
          scale={leg ? [0.061, 0.068, 0.067] : [0.046, 0.046, 0.046]}
          dark={dark}
          joint
        />
        <Part
          at={[0, -b * 0.46, 0]}
          scale={leg ? [0.063, 0.195, 0.071] : [0.047, 0.122, 0.05]}
          dark={dark}
        />
        <group ref={tip} position={[0, -b, 0]}>
          <Part
            at={[0, 0, 0]}
            scale={[0.034, 0.035, 0.035]}
            joint
            dark={dark}
          />
          <Part
            at={leg ? [0, -0.032, -0.047] : [0, -0.076, 0]}
            scale={leg ? [0.061, 0.053, 0.122] : [0.033, 0.085, 0.047]}
            dark={dark}
          />
        </group>
      </group>
    </group>
  );
}
export function Figure({
  dark,
  pace,
}: {
  dark: boolean;
  pace: React.RefObject<number>;
}) {
  const phase = useRef(0),
    weight = useRef(0),
    pelvis = useRef<THREE.Group>(null),
    torso = useRef<THREE.Group>(null);
  useFrame(({ clock }, delta) => {
    const dt = Math.min(0.08, delta);
    weight.current = THREE.MathUtils.damp(weight.current, pace.current, 10, dt);
    const w = weight.current;
    phase.current += dt * (7 + Math.max(0, w - 1) * 4) * Math.min(1, w * 3);
    pelvis.current!.position.y =
      0.904 + 0.034 * Math.sin(phase.current) ** 2 * w;
    pelvis.current!.rotation.y = 0.07 * Math.cos(phase.current) * w;
    torso.current!.rotation.set(
      -0.052 * w + 0.008 * Math.sin(clock.elapsedTime * 2),
      -0.15 * Math.cos(phase.current) * w,
      0,
    );
  });
  return (
    <group ref={pelvis} position-y={0.904}>
      <Part at={[0, 0.04, 0]} scale={[0.155, 0.115, 0.114]} dark={dark} />
      <Part
        at={[0, 0.176, 0]}
        scale={[0.093, 0.099, 0.095]}
        dark={dark}
        joint
      />
      <group ref={torso}>
        <Part at={[0, 0.364, 0]} scale={[0.195, 0.235, 0.129]} dark={dark} />
        <Part at={[0, 0.493, 0]} scale={[0.234, 0.103, 0.112]} dark={dark} />
        <Part
          at={[0, 0.608, 0]}
          scale={[0.066, 0.084, 0.069]}
          dark={dark}
          joint
        />
        <Part
          at={[0, 0.765, -0.018]}
          scale={[0.12, 0.162, 0.127]}
          dark={dark}
        />
        {[-1, 1].map((side) => (
          <Limb key={side} {...{ side, phase, weight, dark }} leg={false} />
        ))}
      </group>
      {[-1, 1].map((side) => (
        <Limb key={side} {...{ side, phase, weight, dark }} leg />
      ))}
    </group>
  );
}
