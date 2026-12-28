import RAPIER from "@dimforge/rapier3d-compat";
import type { Obstacle } from "./layout";
import type { Point } from "./geometry";
const ready = RAPIER.init();
export async function furnitureWorld(spots: Obstacle[]) {
  await ready;
  const world = new RAPIER.World({ x: 0, y: 0, z: 0 });
  for (const s of spots)
    world.createCollider(
      RAPIER.ColliderDesc.cuboid(s.w / 2000, 0.46, s.d / 2000).setTranslation(
        s.x / 1000,
        0.46,
        s.y / 1000,
      ),
    );
  world.step();
  const capsule = new RAPIER.Capsule(0.61, 0.185);
  return {
    dispose: () => world.free(),
    blocked: (p: Point) =>
      !!world.intersectionWithShape(
        { x: p.x / 1000, y: 0.82, z: p.y / 1000 },
        { x: 0, y: 0, z: 0, w: 1 },
        capsule,
      ),
  };
}
