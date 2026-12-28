import { useFrame, useThree } from "@react-three/fiber";
import { useEffect, useMemo, useRef, useState } from "react";
import * as T from "three";
import { HDRLoader } from "three/examples/jsm/loaders/HDRLoader.js";
import { lights, skyRotation } from "./light";
const files = new Map<string, Promise<T.DataTexture>>();
function sky(name: string) {
  let p = files.get(name);
  if (!p) {
    p = new HDRLoader().loadAsync("/hdri/" + name + ".hdr").then((t) => {
      // Солнце рисует отдельный источник. В карте неба его пик срезан, иначе будут блики-искры.
      const data = t.image.data as Uint16Array,
        limit = T.DataUtils.toHalfFloat(7);
      for (let i = 0; i < data.length; i++) if (data[i] > limit) data[i] = limit;
      t.mapping = T.EquirectangularReflectionMapping;
      return t;
    });
    files.set(name, p);
  }
  return p;
}
/** Средний цвет неба у горизонта: в него уходит дальний лес. */
function horizonOf(image: CanvasImageSource) {
  const c = document.createElement("canvas");
  c.width = c.height = 1;
  const x = c.getContext("2d")!,
    { width, height } = image as HTMLImageElement;
  x.drawImage(image, 0, height * 0.44, width, height * 0.05, 0, 0, 1, 1);
  const [r, g, b] = x.getImageData(0, 0, 1, 1).data;
  return new T.Color(`rgb(${r},${g},${b})`);
}
/** Небо: свет на улице, отражения и фон. */
export function Sky({ mode, view }: { mode: number; view: "sky" | "studio" | "city" }) {
  const { scene } = useThree(),
    light = lights[mode];
  const haze = useRef(new T.Color());
  const [env, setEnv] = useState<T.DataTexture | null>(null);
  useEffect(() => {
    let live = true;
    sky(light.sky).then((t) => live && setEnv(t));
    return () => {
      live = false;
    };
  }, [light]);
  useEffect(() => {
    scene.environment = env;
    scene.environmentIntensity = light.outside;
    scene.environmentRotation.set(0, skyRotation(light), 0);
  }, [scene, env, light]);
  useEffect(() => {
    let live = true,
      made: T.Texture | null = null;
    if (view === "sky") {
      const t = new T.TextureLoader().load("/hdri/" + light.sky + ".webp", () => {
        if (!live) return;
        t.colorSpace = T.SRGBColorSpace;
        t.mapping = T.EquirectangularReflectionMapping;
        scene.background = t;
        scene.fog = new T.Fog(horizonOf(t.image), 110, 620);
        // Вдали не голое небо, а лес в дымке: он чуть темнее и зеленее горизонта.
        haze.current.copy((scene.fog as T.Fog).color).multiply(new T.Color(0.62, 0.68, 0.56));
        scene.backgroundRotation.set(0, skyRotation(light), 0);
      });
      made = t;
    } else {
      // Мягкое пятно света на бумажном фоне, как в фотостудии.
      const c = document.createElement("canvas");
      c.width = c.height = 512;
      const x = c.getContext("2d")!,
        g = x.createRadialGradient(256, 220, 20, 256, 256, 400);
      g.addColorStop(0, light.backdrop[0]);
      g.addColorStop(1, light.backdrop[1]);
      x.fillStyle = g;
      x.fillRect(0, 0, 512, 512);
      made = new T.CanvasTexture(c);
      made.colorSpace = T.SRGBColorSpace;
      scene.background = made;
    }
    return () => {
      live = false;
      scene.background = null;
      scene.fog = null;
      made?.dispose();
    };
  }, [scene, light, view]);
  // Вид за окном снят отдельно от комнаты: его яркость не зависит от выдержки.
  useFrame(({ gl }) => {
    const k = (view === "sky" ? light.window : 1.1) / gl.toneMappingExposure;
    scene.backgroundIntensity = k;
    if (scene.fog) scene.fog.color.copy(haze.current).multiplyScalar(k);
  });
  return view === "city" ? <City mode={mode} /> : null;
}
/** Панорама города за окнами квартиры. Солнце на снимке стоит там же, где солнце сцены. */
function City({ mode }: { mode: number }) {
  const light = lights[mode];
  const map = useMemo(() => {
    const t = new T.TextureLoader().load("/skyline.png");
    t.colorSpace = T.SRGBColorSpace;
    t.wrapS = T.MirroredRepeatWrapping;
    t.repeat.set(2, 1);
    t.anisotropy = 8;
    return t;
  }, []);
  useEffect(() => () => map.dispose(), [map]);
  const paint = useRef<T.MeshBasicMaterial>(null);
  useFrame(({ gl }) => {
    paint.current?.color
      .set(light.city[0])
      .multiplyScalar((light.window * light.city[1]) / gl.toneMappingExposure);
  });
  const evening = Math.atan2(lights[2].sun[2], lights[2].sun[0]);
  return (
    <mesh
      userData={{ helper: true }}
      position-y={6}
      // Солнце на снимке — на 81 % ширины, снимок занимает половину круга.
      rotation-y={-evening - Math.PI * 2 * 0.405 + Math.PI / 2}
      renderOrder={-1}
    >
      <cylinderGeometry args={[80, 80, 125, 96, 1, true]} />
      <meshBasicMaterial
        ref={paint}
        map={map}
        side={T.BackSide}
        fog={false}
      />
    </mesh>
  );
}
