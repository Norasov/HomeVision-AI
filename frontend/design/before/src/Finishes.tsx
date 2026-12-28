import { useTexture, Environment, Lightformer } from "@react-three/drei";
import * as T from "three";
const cache = new WeakMap<HTMLImageElement, T.CanvasTexture[]>();
export function useFinishes() {
  const image = useTexture("/materials.png").image as HTMLImageElement;
  let all = cache.get(image);
  if (!all) {
    all = [0, 1, 2, 3].map((i) => {
      const tile = document.createElement("canvas");
      const w = image.width / 2,
        h = image.height / 2;
      tile.width = w - 12;
      tile.height = h - 12;
      tile
        .getContext("2d")!
        .drawImage(
          image,
          (i % 2) * w + 6,
          Math.floor(i / 2) * h + 6,
          w - 12,
          h - 12,
          0,
          0,
          w - 12,
          h - 12,
        );
      const tex = new T.CanvasTexture(tile);
      tex.colorSpace = T.SRGBColorSpace;
      tex.wrapS = tex.wrapT = T.MirroredRepeatWrapping;
      tex.anisotropy = 8;
      if (i === 2) tex.repeat.set(0.39, 0.45);
      if (i === 1) tex.repeat.set(3, 3);
      return tex;
    });
    cache.set(image, all);
  }
  return all;
}
const walnut = new Set([
  "#70462e",
  "#795139",
  "#45332a",
  "#835639",
  "#71452a",
  "#61402a",
  "#a3734e",
  "#9d7357",
  "#856048",
  "#736255",
  "#70472d",
  "#805537",
]);
const brass = new Set(["#cda56a", "#d3b176", "#ba9458", "#c69858"]);
const fabric = new Set([
  "#dfc5a4",
  "#d3b796",
  "#aa5e35",
  "#c9b197",
  "#bba180",
  "#fff6eb",
  "#b4a493",
  "#c59a70",
  "#fff",
]);
const stone = new Set(["#e7d8c5", "#856348", "#796557", "#bcb1a2"]);
export function Finish({ tone }: { tone: string }) {
  const [wood, cloth, , rock] = useFinishes();
  if (walnut.has(tone))
    return (
      <meshStandardMaterial
        color={tone === "#45332a" ? "#aa9785" : "#eddcc9"}
        map={wood}
        bumpMap={wood}
        bumpScale={0.002}
        roughness={0.42}
      />
    );
  if (fabric.has(tone))
    return (
      <meshPhysicalMaterial
        map={cloth}
        color={tone}
        bumpMap={cloth}
        bumpScale={0.008}
        roughness={0.93}
        sheen={0.45}
        sheenColor="#e5d1b6"
      />
    );
  if (stone.has(tone))
    return (
      <meshPhysicalMaterial
        color={tone === "#796557" ? "#998371" : "#fff9ed"}
        map={rock}
        bumpMap={rock}
        bumpScale={0.003}
        clearcoat={0.28}
        roughness={0.36}
      />
    );
  if (brass.has(tone))
    return (
      <meshStandardMaterial color="#ebbf84" metalness={0.86} roughness={0.24} />
    );
  return <meshStandardMaterial color={tone} roughness={0.76} />;
}
export function Studio({ night }: { night: boolean }) {
  return (
    <Environment
      resolution={128}
      frames={1}
      environmentIntensity={night ? 0.08 : 0.38}
    >
      <Lightformer
        position={[-5, 2, 0]}
        rotation-y={Math.PI / 2}
        scale={[9, 6, 1]}
        color="#fff1d7"
        intensity={4}
      />
      <Lightformer
        position={[0, 7, 0]}
        rotation-x={Math.PI / 2}
        scale={[14, 12, 1]}
        color="#deecff"
        intensity={1.8}
      />
      <Lightformer
        position={[4, 0, -3]}
        rotation-y={-1}
        scale={[6, 4, 1]}
        color="#ffb574"
        intensity={2}
      />
    </Environment>
  );
}
