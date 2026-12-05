# INFORME — Operación Puño de Acero, F1: certificación de los cimientos tecnológicos

- Proyecto: Tekken 4 Native Recomp
- Fecha: 2026-12-05
- Autor: Claude (instancia F1)
- Alcance:
  - Auditoría y diseño.
  - No se ha clonado, compilado, descargado en masa ni modificado ningún motor.
  - Tekken Tag e IronRender no se han tocado.
- Leyenda: **[V]** verificado · **[H]** hipótesis · **[P]** decisión del usuario.
- Detalle normativo: `docs/DECISIONES_TECNICAS.md` §1–§8.

## Veredicto

**GO CONDICIONADO para fundar el código (F2).**

| Pieza | Veredicto | Condición |
|---|---|---|
| Base de recompilación ps2-web-recomp @ `d8a0a45` | **GO** | Conservar el LICENSE MIT y el NOTICE BSD-2 de Play! (tablas IPU) |
| Vulkan nativo y arquitectura portable | **GO** | Sin `vulkan-1.lib` enlazado. Interlock y ROAA opcionales, detectados en tiempo de ejecución |
| Recuperación total | **GO** | Procedimiento y prueba obligatoria (§6.3–6.4) desde la F2 |
| Fork IronGS desde CoreGS | **GO CONDICIONADO** | D-F1-1 (base y licencia), D-F1-2 (aceptar el riesgo residual de sala limpia), D-F1-3 (auditoría automática de similitud). La auditoría es la **puerta de entrada**: si encuentra expresión copiada de PCSX2, el fork se detiene (NO-GO) y se reescriben o eliminan las partes afectadas |

## 1. F1.1 — Certificación de licencias

### 1.1 Resultados verificados [V]

- **Hay dos linajes de CoreGS 2.0:**
  - **L1**, dentro de GT4Recomp: `moesuito/gt4-staticrecomp` @ `b0008e8a93b05ff0556cb3347204699c225d85bc` (= `main`), ruta `native/hw_gs/`. **Licencia MIT.**
  - **L2**, independiente: `moesuito/coregs` @ `7b9a763c0cddd98ed425ca9c1de51481745834ff`, creado el 2026-11-06.
    - Se **relicenció a Apache-2.0** en el commit `4b11f0a7`, que afirma que lo hizo el «único titular».
    - Su NOTICE dice que se extrajo de GT4Recomp `ebfe1ca5` (rama `release/1.3.0-rc15`); ese commit no se ha podido verificar.
    - El perfil de GT4 ya está separado en `profiles/gt4/`, la API pública no depende de Vulkan y hay CI en Linux.
- **Componentes enlazados**, todos con licencia permisiva:
  - El núcleo CoreGS: MIT en L1, Apache-2.0 en L2.
  - Los shaders, con `SPDX-License-Identifier: MIT`.
  - `core2_present_scale.comp`, al estilo FSR1, con el aviso MIT de AMD de 2021. L1 no lo lista en THIRD_PARTY.md.
  - xxHash 0.8.3 (BSD-2).
  - stb_image 2.30 (dominio público o MIT).
- **Herramientas que no se enlazan:**
  - glslangValidator 16.2.0, fijado por SHA-256 `db832826…b6bc`. Su LICENSE incluye «GPL-3 con excepción de Bison» solo para la gramática, y el binario no lo contiene.
  - El Vulkan SDK.
- **GPL y LGPL.**
  - paraLLEl-GS (LGPL) y Granite aparecen en el LICENSE de GT4Recomp, pero **no están en `hw_gs`**: la decisión 0070 los retiró.
  - GSdx/PCSX2 se ejecuta en un proceso separado (`gt4-gs.exe`) y no se importa.
  - **No se ha encontrado código GPL ni LGPL en CoreGS.** Se revisaron las cabeceras de 4 `.cpp` grandes y 3 shaders, se buscaron palabras clave en sus primeros ~40 KB y se revisaron rutas y CMakeLists.
- **Cabeceras Vulkan.**
  - No están vendorizadas en `hw_gs` ni en L2; se toman del SDK.
  - La nota de L1 «copied from a PCSX2 checkout» se refiere a la ruta Vulkan general de GT4Recomp [H].
  - En cualquier caso son cabeceras de Khronos (Apache-2.0 OR MIT). **Se pueden sustituir por `KhronosGroup/Vulkan-Headers` `vulkan-sdk-1.4.363.0` = `6802bb47…` sin conflicto.**
- **Procedencia de sala limpia: es imperfecta.**
  - La especificación (TASK-026) se escribió leyendo el código de PCSX2.
  - `docs/hw-renderer-spec/Q-GSDX-COMPARISON.md` dice no contener identificadores, pero sus §14–16 incluyen:
    - nombres de PCSX2 (`GSRendererHW::Draw`, `GSTextureCache::LookupSource`, `EmulateAlphaTest`, `ps_blend`…);
    - rutas a ficheros (`pcsx2/GS/Renderers/HW/GSTextureCache.cpp`, `tfx.glsl`);
    - comentarios citados textualmente.
  - Dos ficheros de código de `writeback/` citan ese documento.
  - El código lo escribieron agentes de IA (L2: «Assisted-By: DeepSeek V4.1 Flash»).
  - El propio GT4Recomp reconoce que la sala limpia reduce el riesgo pero no lo elimina.

### 1.2 Atribuciones obligatorias en IronGS

- LICENSE Apache-2.0 y NOTICE de L2, y además el aviso MIT de L1 («João Alano and GT4Recomp contributors»).
- Aviso de AMD (FSR1, MIT).
- Avisos de xxHash (BSD-2) y stb.
- Marca de «modificado» en cada fichero que se cambie (Apache §4b).
- Junto al runtime: el MIT de ps2-web-recomp (Samir Nuri) y el BSD-2 de Play! (`runtime/src/ipu/NOTICE`).

### 1.3 Revisión recomendada

- **L2 @ `7b9a763c` como base de código**, con L1 @ `b0008e8a` como referencia MIT paralela de los mismos ficheros. **[P] D-F1-1**
- Antes de congelar la base hay que hacer el diff L1 ↔ L2 mediante la API.

### 1.4 Riesgos

| Riesgo | Nivel | Mitigación |
|---|---|---|
| Derivación de PCSX2 a través de la especificación contaminada | Medio-bajo, sin certificar | Puerta de auditoría automática de similitud (detección de clones por tokens contra el GS de PCSX2 fijado, ejecutada por un script). El autor de IronGS no lee PCSX2. Se retiran las referencias a Q-GSDX. [P] D-F1-2 y D-F1-3 |
| Validez de la relicencia a Apache-2.0 (¿hay más titulares?) | Bajo | La versión MIT de L1 cubre el mismo código. Se conservan ambos avisos |
| L2 extraído de rc15, no de `main` | Bajo | Diff contra L1 `b0008e8a`. El último cambio de `hw_gs` (`cb1704b`, 2026-11-04) es anterior a la extracción [H] |
| Proyecto de origen muy joven, generado por IA, sin comunidad (L2 tiene 0 estrellas) | Medio | IronGS evoluciona de forma independiente, con oráculo `cpuref` y fixtures propios |

## 2. F1.2 — Arquitectura de IronGS

**Separación en módulos** (detalle en §4a de DECISIONES):

| Módulo | Contenido |
|---|---|
| `core/gif` | Interfaz GIF |
| `core/state` | Registros GS |
| `core/batch` | Agrupación de primitivas y decisión de método por draw |
| `core/vram` | SLM de 4 MiB, swizzle, CLUT y autoridad por byte |
| `core/pixel` | Semántica de píxel compartida con `cpuref` |
| `backend/vulkan` | Cargador dinámico, targets `r32ui`, pipelines y variantes, interlock/barreras, GLM |
| `present` | Composición, desentrelazado y programador de presentación |
| `scale` | Escala entera (Sx, Sy) de 1 a 12, media píxel, escalador de salida |
| `platform` | Superficie creada por el host, reloj, entorno e hilos |
| `profiles` | Perfiles declarativos por juego |

El núcleo no conoce Vulkan ni la plataforma.

**Ajustes de GT4 que hay que aislar** [V] (todos van a `profiles/gt4/`):
- HLE de tono y canal (`core2_tone.comp`, `hw_tone_strips.comp`, `hw_scale_tone_carry.comp`).
- Tabla de destellos y lecturas de vuelta asociadas.
- Borrado doble a rayas.
- Sprites de paleta en CPU.
- Retención 480p y `GT4_FORCE_*`.
- Direcciones de funciones de GT4.
- `known_shader_variants.inc` (94 KB).
- Valores por defecto: half-pixel `native`, autoflush `sprites`, blend `high`, dither `fine`, `GT4_HW_GAME_FIXES`.
- Variables de entorno `GT4_*`. Se sustituyen por `irongs::Options`.

**Interlock** [V: CoreGS IN-345/352/436/438/475/479; IronRender 0.6–0.7]:
- **Cómo lo usa CoreGS:**
  - Ya usa `VK_EXT_fragment_shader_interlock` con storage images `r32ui` y blend, ATST, DATE y ZTST hechos en el shader.
  - Si falta la extensión, pone una barrera por primitiva (≈7 100 por fotograma).
  - Sin `coherent`, la salida diverge.
  - Quitar el interlock apenas cambia el coste (≈2 %).
- **Por qué no se descarta:** es el único mecanismo que hace exactos a la vez el blend completo de la PS2 (factor > 1, wrap COLCLAMP=0, PABE), el feedback y la Z entera (Z24 y Z32) sin una barrera por primitiva. IronRender ya demostró VRAM bit-idéntica con ROV e interlock.
- **Decisión propuesta:** el interlock es la ruta principal.
- **Respaldos, en este orden:**
  1. `VK_EXT_rasterization_order_attachment_access`, pensado para Android [H].
  2. Barreras por lotes de primitivas que no se solapan.
  3. ROP de función fija, solo para los draws que se demuestre que son exactos.
- Cada respaldo debe igualar la VRAM de la ruta con interlock en el oráculo; si no la iguala, queda como «aproximado» y desactivado por defecto.
- **Disponibilidad:**
  - Interlock en RADV (Steam Deck): sin verificar [H].
  - Android: casi siempre sin interlock [H].

## 3. F1.3 — Recompilación PAL de SCES_508.78

**Hechos estáticos nuevos** [V] (lectura del ELF dentro de la ISO, sin extraerlo):
- **Overlays DVP.**
  - `.DVP.ovlytab` tiene 23 entradas, con LMA en `.vudata` (0x305E88–0x30A368).
  - El microcódigo VU va incrustado en el ELF.
  - Grupos:
    - grupo 1: 18 overlays con VMA hasta 0x3E90, que solo caben en VU1 [H];
    - grupo 2: 4 overlays con VMA hasta 0xEB8 [H VU0];
    - grupo 3: 1 overlay;
    - dos overlays tienen una VMA desconocida (dinámica).
- **SetGsCrt** (syscall 2):
  - El envoltorio está en `0x00280BE0`.
  - Se llega por saltos de cola desde `0x0028AAC8` y `0x0028AB40` (libgraph).
  - Los argumentos llegan por registro, así que **el modo de vídeo (PAL o un posible selector de 60 Hz) solo se puede determinar trazándolo en ejecución**.
- **Syscalls.** Unos 145 números distintos (≈107 positivos y 38 negativos). Es la lista de cobertura del kernel HLE.
- **Accesos a hardware:** `lui 0x1000` (DMAC, VIF, GIF y timers) 515 veces; `0x1100` (memoria VU) 28 veces; `0x1200` (GS privilegiado) 10 veces.
- **IRX.** Ninguno va incrustado en el ELF. Las únicas rutas son `cdrom:\IRX\IOPRP243.IMG;1`, `rom0:UDNL` y `rom0:ROMVER`. Los IRX de juego se cargarán desde `rom0` o desde un búfer leído de DATA.BIN [H].
- **MFIFO.** Hay un anillo `.mfifo` de 512 KiB en 0x100000 y `.ot` en 0x180040.

**Procedimiento reproducible** (detalle en §5.2 de DECISIONES), en 8 pasos:
1. `verify_iso`.
2. `elf_extract` a `cache/`.
3. `eerecomp` con `games/tekken4/recomp.toml`.
   - Configuración versionada, solo con direcciones.
   - Bucle iterativo de semillas a partir del intérprete EE (`686d9aa2`), con salida determinista.
4. Overlays VU enumerados estáticamente y compilados AOT, junto con el registro de los programas MPG subidos dinámicamente. Objetivo: 0 ejecuciones en el intérprete VU1.
5. DMAC con modo cadena y MFIFO; caminos GIF PATH1, PATH2 y PATH3 con arbitraje.
6. IOPRP243 atendido por la HLE; los IRX de juego, interpretados en el R3000.
7. Vídeo: trazar `SetGsCrt` y SMODE1/2. **El runtime sigue el modo que programa el juego. Nunca se fuerza 60 Hz alterando el vblank emulado:** la adaptación a 60, 120 o 144 Hz la hace la presentación (repetir o retener fotogramas, o VRR).
8. Enlace con clang fijado y manifiesto.

## 4. F1.4 — Recuperación total

- **Se versionan:**
  - `docs/`, `reports/`, `tools/`, `runtime/`, `irongs/`, `platform/`, `recomp/`;
  - `games/tekken4/` (solo direcciones y hashes);
  - `deps.lock.json` y `toolchain.lock.json`;
  - los fixtures sintéticos;
  - `LICENSE`, `NOTICE` y `THIRD_PARTY.md`.
- **Se regeneran:** `cache/`, `generated/`, `build*/`, `deps/` y `.vkcache/`.
- **Nunca se versionan:** la ISO y cualquier fichero extraído, estados, tarjetas, capturas, credenciales y binarios con código del juego.
- **Versiones fijadas** [V] (tabla completa en §6.2):

  | Elemento | Versión |
  |---|---|
  | ps2-web-recomp | `d8a0a452` |
  | CoreGS L2 | `7b9a763c` |
  | CoreGS L1 | `b0008e8a` |
  | Vulkan-Headers | `vulkan-sdk-1.4.363.0` (`6802bb47`) |
  | glslangValidator | 16.2.0, con el SHA de CoreGS |
  | Vulkan SDK | 1.4.363.1 |
  | volk | 1.4.350 (`3ca312a4`, opcional) |
  | SDL3 | `release-3.4.22` (`4efb4a0d`) |
  | clang | **23.1.4** (`7a941dfb`, el mismo de TTT) |
  | MSVC | 14.44.35207 |
  | Windows SDK | 10.0.26100.0 |
  | CMake / Ninja | 4.4.4 / 1.13.2 |

- **Reconstrucción en un equipo limpio:**
  1. `bootstrap`
  2. `git clone`
  3. `fetch_deps`, comprobando SHA-256 sin respaldo silencioso.
  4. `verify_iso`
  5. `build_all`
  6. `selftest`
- **Prueba obligatoria:**
  - **Cuándo:** al cerrar cada fase desde la F2, antes de cualquier paquete y tras cambiar un lock.
  - **Cómo:** en un directorio nuevo fuera del proyecto, con un máximo de 3 GB, borrado al terminar y con la ISO por ruta, nunca copiada.
  - **Aprobado si:** coincide el hash de `generated/`, coincide el ejecutable tras normalizar el PE y coinciden los hashes de fotogramas deterministas.
  - **Si falla:** bloquea el cierre de la fase.

## 5. F1.5 — Almacenamiento

| Concepto | Valor |
|---|---|
| Proyecto actual | 4,2 GiB (la ISO); la documentación ocupa menos de 100 KB |
| Libre en C: | 303 GB |
| Estimación para la F2 | ≈1,5 GB (dependencias 0,6, base 0,2, IronGS 0,05, compilaciones 0,6) |
| Total previsto tras la F2 | ≈6 GB, por debajo del objetivo de 15 GB |

- No se han creado clones, compilaciones ni temporales en el proyecto.
- Los scripts de análisis estaban en el scratchpad de la sesión y su salida se borró.
- El Vulkan SDK (descarga grande) **no** se ha instalado. Instalarlo necesita autorización.

## 6. Fuentes consultadas (solo lectura)

- **GitHub API y raw:**
  - `moesuito/gt4-staticrecomp` @ `b0008e8a`: LICENSE, NOTICE.md, `native/THIRD_PARTY.md`, decisiones 0069 y 0070, árbol recursivo, CMakeLists de `hw_gs` y de los shaders, cabeceras de `core2_*`, `hw_gs_writeback*` y de los shaders.
  - Especificación `docs/hw-renderer-spec/`: CORE2-SPEC, CORE2-DESIGN, 00, 05, 06, 08, 10, 12, 14, 15, IMPLEMENTATION-NOTES (verbatim hasta IN-426) y Q-GSDX-COMPARISON (en cuarentena).
  - `scripts/coregs2_bench/replay-gsdx.sh`.
  - `moesuito/coregs`: API, commits, árbol, README, LICENSE, NOTICE, CMakeLists y `coregs.h`.
  - `snuri00/ps2-web-recomp` @ `d8a0a452`: árbol, LICENSE, README, CMakeLists, scripts, `ipu/NOTICE`, comparación con `e026b971`.
  - Khronos Vulkan-Headers, glslang, SPIRV-Tools, volk, VMA, SDL, xxHash, stb, wgpu-native y `vulkan.lunarg.com/sdk/latest.json`.
- **Local:**
  - ISO del usuario: ELF leído dentro de la ISO.
  - Toolchain instalada.
  - Memoria e informes de Tekken Tag.
- **Fallidas:**
  - `GPUOpen-Effects/FidelityFX-FSR` LICENSE (404): la licencia de FSR1 se toma del aviso incluido en el shader.
  - `Kaezzey/gt4-staticrecomp` (404).
  - Redump (sin conexión, desde F0).
- **Lecturas parciales:**
  - Unos 60 KB del árbol de L1 (`core2/`, `cpuref/`, `clut/`, `decide/`, `display/`) solo se leyeron en resumen.
  - Los `.cpp` grandes, solo los primeros ~40 KB.
  - Por eso la ausencia de GPL está **sin certificar al 100 %** y depende de la auditoría de la F2.

## 7. Decisiones pendientes del usuario [P]

| ID | Decisión | Recomendación |
|---|---|---|
| D-F1-1 | Base de IronGS y licencia de los ficheros nuevos | L2 Apache-2.0 @ `7b9a763c` (con L1 MIT como referencia); ficheros nuevos en Apache-2.0 |
| D-F1-2 | Aceptar el riesgo residual de sala limpia de CoreGS | Aceptarlo condicionado a la puerta de auditoría |
| D-F1-3 | Permitir la auditoría automática de similitud contra un checkout de PCSX2 fijado (fuera del repositorio, ≤ 1 GB, borrado después, sin lectura por agentes) | Sí |
| D-F1-4 | Sustituir SDL2 por SDL3 | Sí |
| D-P2 | Proyectos GPL de Tekken 4 | Solo los README |
| D-P5 | Distribución de ejecutables | Sigue abierta |
| — | Instalar el Vulkan SDK 1.4.363.1 y `gh` (o crear el repositorio por la web) | Necesario para la F2 |
| — | **Autorizar la F2** | — |

**F1 está completada. Me detengo aquí y no inicio la implementación sin autorización.**
