import * as T from "three";
/** Готовые материалы: папка с картами цвета, нормалей и шероховатости и размер узора в метрах. */
const recipes = {
  plaster: ["concrete/plaster", 2.4, { color: "#f6efe4", roughness: 0.95 }],
  ceiling: ["concrete/plaster", 2.4, { color: "#fbf8f2", roughness: 1 }],
  facade: ["concrete/plaster", 2, { color: "#efe6d8", roughness: 1 }],
  floor: ["wood/floor", 2.2, { roughness: 0.82, normal: 0.65 }],
  walnut: ["wood/walnut", 1.4, { color: "#b5a697", roughness: 0.62, normal: 0.35 }],
  oak: [
    "wood/walnut",
    1.4,
    { color: "#f6dfc4", roughness: 0.75, normal: 0.35 },
  ],
  deck: ["wood/deck", 1.6, { color: "#d8b08c", roughness: 0.9 }],
  linen: ["fabric/linen", 0.55, { color: "#efe6d8", roughness: 1 }],
  boucle: ["fabric/boucle", 0.7, { color: "#e9dcc9", roughness: 1 }],
  carpet: ["fabric/carpet", 1.2, { color: "#e9dfce", roughness: 1 }],
  leather: ["fabric/leather", 0.8, { roughness: 0.8 }],
  stone: ["stone/travertine", 1.8, { roughness: 0.65, normal: 0.65 }],
  darkStone: ["stone/travertine_dark", 1.8, { roughness: 0.6, normal: 0.5 }],
  tile: ["stone/tile_wall", 1.6, { roughness: 0.6 }],
  tileFloor: ["stone/tile_floor", 1.8, { roughness: 0.7 }],
  marble: ["marble/white", 1.5, { roughness: 0.35, normal: 0.2 }],
  pavers: ["concrete/pavers", 2.4, { roughness: 1 }],
  lawn: ["grass/lawn", 2.2, { color: "#fff0c4", roughness: 1 }],
  meadow: ["grass/meadow", 5, { color: "#dfe4b8", roughness: 1 }],
  white: ["", 1, { color: "#efece6", roughness: 0.35 }],
  matte: ["", 1, { color: "#e9e2d6", roughness: 0.9 }],
  dark: ["", 1, { color: "#26221f", roughness: 0.45 }],
  black: ["", 1, { color: "#0c0c0d", roughness: 0.12 }],
  steel: ["", 1, { color: "#b9b7b2", roughness: 0.28, metalness: 1 }],
  brass: ["", 1, { color: "#c79a57", roughness: 0.3, metalness: 1 }],
  mirror: ["", 1, { color: "#f4f6f6", roughness: 0.02, metalness: 1 }],
  glass: [
    "",
    1,
    {
      color: "#1c2526",
      roughness: 0.03,
      transparent: true,
      opacity: 0.14,
      side: T.DoubleSide,
      depthWrite: false,
    },
  ],
  asphalt: ["concrete/plaster", 1.5, { color: "#5d5955", roughness: 1 }],
} as const;
export type Recipe = keyof typeof recipes;
type Change = T.MeshStandardMaterialParameters & { normal?: number };
/** Одинаковые настройки дают один и тот же материал. */
const keyOf = (change: Change) =>
  Object.entries(change)
    .map(([k, v]) => k + (v instanceof T.Texture ? v.uuid : JSON.stringify(v)))
    .join();

const loader = new T.TextureLoader(),
  textures = new Map<string, T.Texture>();
function texture(file: string, size: number, colour = false) {
  const key = file + size;
  let t = textures.get(key);
  if (!t) {
    t = loader.load("/textures/" + file + ".webp");
    t.wrapS = t.wrapT = T.RepeatWrapping;
    t.repeat.setScalar(1 / size);
    t.anisotropy = 8;
    if (colour) t.colorSpace = T.SRGBColorSpace;
    textures.set(key, t);
  }
  return t;
}

/** Карта из одного пикселя: ничего не меняет, но делает набор карт одинаковым у всех материалов. */
function blank(r: number, g: number, b: number) {
  const t = new T.DataTexture(new Uint8Array([r, g, b, 255]), 1, 1);
  t.needsUpdate = true;
  return t;
}
const white = blank(255, 255, 255),
  flat = blank(128, 128, 255);
/**
 * Three.js собирает отдельный шейдер под каждый набор карт. У всех материалов набор одинаковый,
 * поэтому шейдеров получается около десятка вместо полутора сотен и сцена открывается быстрее.
 */
function unify(m: T.MeshStandardMaterial) {
  m.map ??= white;
  m.normalMap ??= flat;
  m.roughnessMap ??= white;
  m.metalnessMap ??= white;
  m.aoMap ??= white;
  m.emissiveMap = null;
  // Тень отбрасывает и передняя грань: с одной задней у стен остаётся полоска света.
  m.shadowSide = T.DoubleSide;
}
const pars = T.ShaderChunk.envmap_physical_pars_fragment.replace(
    // Отражение берётся из кубической съёмки комнаты. Поправка на размеры комнаты
    // ставит отражённые окна и лампы на их настоящие места.
    "reflectVec = transformDirectionByInverseViewMatrix( reflectVec, viewMatrix );",
    `reflectVec = transformDirectionByInverseViewMatrix( reflectVec, viewMatrix );
    vec3 roomPoint = ( ( vec4( - vViewPosition, 1.0 ) - viewMatrix[ 3 ] ) * viewMatrix ).xyz;
    vec3 roomExit = max( ( roomMax - roomPoint ) / reflectVec, ( roomMin - roomPoint ) / reflectVec );
    float roomPath = max( min( roomExit.x, min( roomExit.y, roomExit.z ) ), 0.0 );
    reflectVec = mix( reflectVec, normalize( roomPoint + reflectVec * roomPath - roomEye ), roomBox );`,
  ),
  maps = T.ShaderChunk.lights_fragment_maps
    // Карта освещения уже содержит весь рассеянный свет, поэтому остальные источники отключаются.
    .replace("#ifdef USE_LIGHTMAP", "#ifdef USE_LIGHTMAP\nirradiance = vec3( 0.0 );")
    .replace(
      "iblIrradiance += getIBLIrradiance( geometryNormal );",
      `#ifndef USE_LIGHTMAP
        #if NUM_LIGHT_PROBE_GRIDS > 0
          if ( probeGrid < 0 )
        #endif
        iblIrradiance += getIBLIrradiance( geometryNormal );
      #endif`,
    );

/** Набор материалов одной комнаты или улицы. Одинаковые материалы создаются один раз. */
export class Materials {
  private made = new Map<string, T.MeshStandardMaterial>();
  private uniforms = {
    roomMin: { value: new T.Vector3() },
    roomMax: { value: new T.Vector3() },
    roomEye: { value: new T.Vector3() },
    roomBox: { value: 0 },
  };
  private reflections: T.Texture | null = null;
  constructor(box?: T.Box3) {
    if (!box) return;
    this.uniforms.roomMin.value.copy(box.min);
    this.uniforms.roomMax.value.copy(box.max);
    this.uniforms.roomBox.value = 1;
    box.getCenter(this.uniforms.roomEye.value);
    this.uniforms.roomEye.value.y = 1.35;
  }
  get eye() {
    return this.uniforms.roomEye.value;
  }
  get(name: Recipe, change: Change = {}) {
    const key = name + keyOf(change);
    let m = this.made.get(key);
    if (!m) {
      const [file, size, base] = recipes[name] as [string, number, Change];
      const { normal = base.normal ?? 1, ...rest } = change;
      const { normal: _, ...settings } = base;
      m = new T.MeshStandardMaterial({ ...settings, ...rest });
      if (file) {
        m.map = texture(file + "_color", size, true);
        m.normalMap = texture(file + "_normal", size);
        m.normalScale.setScalar(normal);
        // Трава всегда матовая: снятая с неё карта даёт блеск, и луг отражает небо.
        if (!file.startsWith("grass")) m.roughnessMap = texture(file + "_rough", size);
      }
      this.keep(key, m);
    }
    return m;
  }
  /** Копия материала из GLB, которой достаётся свет этой комнаты. */
  adopt(source: T.Material, tint = "", change: Change = {}) {
    const key = source.uuid + tint + keyOf(change);
    let m = this.made.get(key);
    if (!m) {
      // Из файла может прийти более сложный материал: берём только общие свойства.
      m = T.MeshStandardMaterial.prototype.copy.call(
        new T.MeshStandardMaterial(),
        source as T.MeshStandardMaterial,
      ) as T.MeshStandardMaterial;
      m.defines = { STANDARD: "" };
      if (tint) m.color.set(tint);
      m.setValues(change);
      if (m.map) m.map.anisotropy = 8;
      this.keep(key, m);
    }
    return m;
  }
  /** Подключает к набору отдельную копию материала. */
  share(m: T.MeshStandardMaterial) {
    this.keep(m.uuid, m);
  }
  private keep(key: string, m: T.MeshStandardMaterial) {
    unify(m);
    m.envMap = this.reflections;
    m.onBeforeCompile = (shader) => {
      Object.assign(shader.uniforms, this.uniforms);
      shader.fragmentShader =
        "uniform vec3 roomMin, roomMax, roomEye;\nuniform float roomBox;\n" +
        shader.fragmentShader
          .replace("#include <envmap_physical_pars_fragment>", pars)
          .replace("#include <lights_fragment_maps>", maps);
    };
    m.customProgramCacheKey = () => "room";
    this.made.set(key, m);
  }
  reflect(t: T.Texture | null) {
    this.reflections = t;
    for (const m of this.made.values()) {
      if (!!m.envMap !== !!t) m.needsUpdate = true;
      m.envMap = t;
    }
  }
  dispose() {
    for (const m of this.made.values()) m.dispose();
    this.made.clear();
  }
}
