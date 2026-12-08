# Decisiones técnicas — Tekken 4 Native Recomp

Registro vivo, que se actualiza en este mismo fichero (sin copias). Última revisión: **F1, 2026-12-05**.

Estados de cada decisión:
- **APROBADA**: la decidió el usuario.
- **ADOPTADA**: la impone el mandato.
- **PROPUESTA**: necesita el visto bueno del usuario.
- **[P]**: decisión pendiente del usuario.

Marcas de evidencia: **[V]** verificado · **[H]** hipótesis.

---

## 0. Principios

| # | Principio | Estado |
|---|---|---|
| 0.1 | Vulkan nativo como API principal; no se usa WebGPU ni wgpu | APROBADA |
| 0.2 | Base de recompilación ps2-web-recomp (MIT) @ `d8a0a452274447b8e1da984bba1a82f7716e3e8f` | APROBADA (candidata) |
| 0.3 | IronGS es un fork de CoreGS 2.0 que evoluciona de forma independiente | APROBADA |
| 0.4 | IronRender queda congelado; no se modifica ni se enlaza | APROBADA |
| 0.5 | Ningún código GPL ni LGPL entra en el ejecutable. PCSX2 solo se usa como oráculo externo, en otro proceso | APROBADA |
| 0.6 | El repositorio en GitHub empieza siendo privado | APROBADA |
| 0.7 | No se descarta distribuir ejecutables más adelante, así que todo componente enlazado debe permitirlo | APROBADA |
| 0.8 | Android se estudiará después, pero el diseño no debe ponerle barreras: nada de x86, Win32 ni extensiones obligatorias | APROBADA |
| 0.9 | Recuperabilidad completa desde GitHub y la ISO. Los datos del juego nunca se versionan | ADOPTADA |
| 0.10 | Fidelidad antes que velocidad. Las optimizaciones se integran solo si pasan la validación diferencial (§7) | ADOPTADA |
| 0.11 | Almacenamiento por debajo de 15 GB, con revisión a partir de 20 GB | ADOPTADA |

---

## 1. Base de recompilación: ps2-web-recomp @ `d8a0a45` — APROBADA

Hechos [V] (lectura web del árbol en `d8a0a45`, sin clonar):
- **Licencia.** MIT, Copyright (c) 2026 Samir Nuri. No hay `third_party/` ni código vendorizado.
  - Única excepción: `runtime/src/ipu/tables.hpp`, con tablas VLC adaptadas de Play! (BSD-2-Clause, J.-P. Desjardins). El aviso está en `runtime/src/ipu/NOTICE`.
- **GPL.** No se ha encontrado código GPL en las cabeceras revisadas (`vu_micro.cpp`, `ipu/ipu.cpp`, `iop/spu2.cpp`, `gs/gs.cpp`).
  - Solo hay comentarios que citan el comportamiento de PCSX2 (p. ej. «as PCSX2 does»); no es código copiado.
  - El README declara que PCSX2, Play! y las cabeceras de ps2sdk fueron referencias de comportamiento.
- **Dependencias externas.**
  - wgpu-native v29.0.1.1, sin verificación de checksum. Se elimina.
  - emsdk 6.0.11. Se elimina.
  - SDL2, sin versión fijada.
  - zlib, opcional y solo para `mgs_stages`.
- **Distancia con la copia de Tekken Tag.** La copia local (`work/repos/ps2-web-recomp` @ `e026b97`) va 26 commits por detrás de `d8a0a45`. Entre los 26 hay tres útiles para Tekken 4:
  - `686d9aa2`: intérprete EE para el código que falte en la traducción.
  - `1cd38872`: etiquetas de delay slot. Probablemente es la corrección del error «salto en la última instrucción de una unidad de 16 KiB»; el commit no lo dice. [H]
  - `9d86fe30`: segmentos ELF fuera de RAM.
- **Consecuencia.** El runtime es MIT y apto para distribuir. Al fundar el repositorio hay que conservar el LICENSE MIT y el NOTICE de Play!.

---

## 2. Certificación de licencias de CoreGS 2.0 (F1.1)

### 2.1 Linajes de CoreGS [V]

| Linaje | Ubicación y revisión | Licencia declarada | Notas |
|---|---|---|---|
| **L1. CoreGS dentro de GT4Recomp** | `moesuito/gt4-staticrecomp` @ `b0008e8a93b05ff0556cb3347204699c225d85bc` (es `main`, 2026-11-11), ruta `native/hw_gs/`. Último commit en `native/hw_gs`: `cb1704b4811c59930304320471cf22ccce455ac5` (2026-11-04). La etiqueta `v1.3.0-rc16` apunta a `7e069b4b9a9939cda48942994aa2e509c95a00ff` | MIT («João Alano and GT4Recomp contributors»). La API de GitHub dice `NOASSERTION` por la nota de terceros del LICENSE | Acoplado a GT4 mediante ganchos `alt_gif_transfer/alt_present/alt_vblank` empalmados en `gs.cpp`, `gif.cpp` y `hw.cpp` del donante, y mediante `GT4_*` |
| **L2. CoreGS independiente** | `moesuito/coregs` @ `7b9a763c0cddd98ed425ca9c1de51481745834ff` (`main`, 2026-11-06 18:26Z). Su NOTICE dice que se extrajo de GT4Recomp @ `ebfe1ca5` (rama `release/1.3.0-rc15`); ese commit no se ha podido verificar | **Apache-2.0**. El commit `4b11f0a7` («Relicense CoreGS from MIT to Apache-2.0») afirma que lo hizo el único titular. La descripción del repositorio aún dice «MIT» | Biblioteca separada: `include/coregs/{coregs.h,options.h,profile.h}` (API sin Vulkan); `profiles/gt4/` aislado; ayudantes de plataforma; CI Linux con Lavapipe. 0 estrellas y 0 forks; todo se creó el 2026-11-06 |
| L0. CoreGS 1.1 | Renderizador WGSL compute del donante ps2-web-recomp | MIT | Es otro motor, no es CoreGS 2.0 |

### 2.2 Componentes y licencias

| Componente | Dónde | Licencia | ¿Se enlaza en el ejecutable? | Atribución obligatoria |
|---|---|---|---|---|
| Núcleo CoreGS (`core2/`, `writeback/`, `frontend/`, `memory/`, `clut/`, `pixel/`, `decide/`, `display/`, `lod/`, `cache/`, `replace/`) | L1 y L2 | MIT (L1) / Apache-2.0 (L2). Cabeceras: `// MIT License. Copyright (c) 2026 João Alano and GT4Recomp contributors` en `.cpp` (sin SPDX); en L2, `coregs.h` lleva `SPDX-License-Identifier: Apache-2.0` | Sí | MIT: aviso y permiso. Apache-2.0: LICENSE más NOTICE y señalar los ficheros modificados (§4b) |
| Shaders GLSL (`hw_pixel_uber.frag`, `hw_pixel_core.glsl`, …) | L1 y L2 | `SPDX-License-Identifier: MIT` | Sí, como SPIR-V incrustado | Aviso MIT |
| `core2_present_scale.comp` (EASU y RCAS al estilo FSR1) | L1 y L2 | MIT, más el aviso «Copyright (c) 2021 Advanced Micro Devices, Inc.» reproducido en la cabecera | Sí | Conservar el aviso de AMD. **L1 no lo lista en THIRD_PARTY.md; L2 sí lo hace en NOTICE** |
| xxHash 0.8.3 (`replace/third_party/xxhash.h`) | L1 y L2 | BSD-2-Clause (Yann Collet) | Sí | Aviso BSD-2 |
| stb_image 2.30 (`replace/third_party/stb_image.h`) | L1 y L2 | Dominio público o MIT | Sí | Ninguna (es recomendable conservarla) |
| glslangValidator 16.2.0 | Herramienta de compilación del Vulkan SDK 1.4.341.1 (L1 fija su SHA-256 `db832826d73049193882d5572ad76e14fcb7b1cdfc1a6b892ac25217b850b6bc`) | BSD-3, BSD-2, MIT, Apache-2.0 y «GPL-3 con excepción de Bison» (solo para la gramática Bison, ya retirada del flujo) | **No**: solo genera el SPIR-V | Ninguna en el binario. La salida de un compilador no hereda la licencia del compilador |
| Cabeceras Vulkan | No están en el árbol de `hw_gs` de L1 ni en L2 (L1 tiene ~90 % de la lista verificada; L2, la parte leída). Se toman del Vulkan SDK o de `find_package(Vulkan)` | Apache-2.0 OR MIT (Khronos) | Solo en compilación | Ninguna en el binario |
| Nota «Vulkan headers copied from a PCSX2 checkout» (THIRD_PARTY §3 de L1) | Se refiere a la ruta Vulkan general de GT4Recomp (`native_vulkan.cpp`), no a `hw_gs` [H] | Aunque fueran copias de PCSX2, las cabeceras siguen siendo Apache-2.0 OR MIT de Khronos. El riesgo es solo de procedencia y versión, no de GPL | — | Sustituirlas por Khronos `Vulkan-Headers` fijado (§4b) |
| paraLLEl-GS (LGPL-3.0+) y Granite (MIT) | Citados en el LICENSE de L1 | — | **No.** La decisión 0070 de GT4Recomp los retiró; no aparecen en ninguna ruta ni CMakeLists de `hw_gs` | — |
| GSdx/PCSX2 (`gt4-gs.exe`, GPL-3.0+; fork `moesuito/gt4recomp-gs`, etiqueta `gt4gs-v1.0.1` = `e4b3d6c8…`) | Proceso separado en GT4Recomp | GPL-3.0+ | **No.** No se importa | — |
| FFmpeg/x264 (GPL-2.0+), pycdlib (LGPL-2.1) y rcheevos | GT4Recomp, fuera de `hw_gs` | — | No se importan | — |

### 2.3 Presencia real de código GPL o LGPL en CoreGS

- **No se ha encontrado código GPL ni LGPL** en el árbol de `hw_gs` (L1) ni en L2.
  - Se revisaron las cabeceras de 4 `.cpp` grandes y 3 shaders.
  - Se buscaron palabras clave en sus primeros ~40 KB.
  - Se revisaron la lista de rutas y los CMakeLists.
- **Pero la procedencia de sala limpia NO es pura** [V]:
  - Según la decisión 0069, un equipo de especificación (TASK-026) leyó el código de PCSX2 y escribió especificaciones en prosa. Otro equipo (TASK-027) escribió el código sin abrir PCSX2.
  - El documento `docs/hw-renderer-spec/Q-GSDX-COMPARISON.md` se declara sin identificadores, pero en sus §14–16 contiene:
    - nombres de funciones y clases de PCSX2 (`GSRendererHW::Draw`, `GSTextureCache::LookupSource`, `EmulateAlphaTest`, `ps_blend`, …);
    - rutas a ficheros (`pcsx2/GS/Renderers/HW/GSTextureCache.cpp`, `tfx.glsl`);
    - comentarios citados textualmente;
    - expresiones casi parafraseadas.
  - Dos ficheros de código (`hw_gs_writeback.cpp`, `hw_gs_writeback_gpu.cpp`) citan secciones de ese documento («Q-GSDX-COMPARISON 15/17»).
  - `scripts/coregs2_bench/replay-gsdx.sh` usa `gt4-gs.exe` como caja negra. Eso es correcto.
  - Todo el código lo escribieron agentes de IA. Los commits de L2 llevan «Assisted-By: DeepSeek V4.1 Flash».
- **Valoración (no es dictamen jurídico).**
  - La licencia de los ficheros de CoreGS es permisiva y no contiene GPL declarada.
  - Hay un **riesgo residual de derivación**: ideas y estructura tomadas de GPL a través de una especificación contaminada en parte.
  - El propio GT4Recomp lo reconoce: «Clean room reduces but does not remove copyright risk».
  - El riesgo es bajo si el código no reproduce la expresión de PCSX2, pero **no se puede certificar sin la auditoría automática de similitud de §4b.3**.

### 2.4 Revisión recomendada para fundar IronGS — PROPUESTA

- **Base de código: L2, `moesuito/coregs` @ `7b9a763c0cddd98ed425ca9c1de51481745834ff`.**
  - Ya está separado de GT4 (perfil en `profiles/gt4/`) y tiene una API pública sin Vulkan.
  - Compila en Linux, ya ha retirado `_wgetenv` e `intrin.h` del núcleo y fija el SDK y glslang en CI.
  - Son ≈1,3 MB, no hace falta el GT4Recomp entero.
- **Referencia de licencia paralela: L1 @ `b0008e8a`** (MIT), para los mismos ficheros.
  - Si la relicencia a Apache-2.0 resultara dudosa (por ejemplo, porque hubiera otros contribuyentes), la versión MIT anterior sigue siendo válida para el código que coincida.
  - IronGS conserva LICENSE y NOTICE de L2 y añade el aviso MIT de L1. Los ficheros nuevos de IronGS se publican bajo **Apache-2.0**, para tener una sola licencia con concesión de patentes. **[P] D-F1-1**
- **Riesgo de L2:** extraído de rc15 (2026-11-06) y no de `main`. Las correcciones de `hw_gs` entre rc15 y `cb1704b` (2026-11-04) probablemente ya están incluidas, porque son anteriores [H]. Hay que comparar L1 `native/hw_gs` con L2 `src/` antes de congelar el pin (paso 1 de la F2).

---

## 3. Conocimiento reutilizable de Tekken Tag

Esta sección no cambia respecto a F0; la tabla completa está en el informe F0.

Puntos clave:
- VU0 exacto (TwoProduct y Fast2Sum).
- Flags sticky exactas.
- Cola SPSC del hilo VU1 con espera acotada (FIX2).
- El pacer es la causa de los P99.
- Regla del alfa constante.
- FX5, CLUT y `decode_multi`.
- Escalado entero más escalador de salida.
- Método de medida pareado.
- Tarjeta de memoria con escritura atómica.
- Bloqueo legal por código GPL de PCSX2 enlazado en el ejecutable (motivo de 0.5).

Pruebas MFIFO ya existentes en TTT: `work/phase*_test_mfifo_partial.exe`. Indican que el runtime base ya modela el MFIFO parcial [H].

---

## 4. Arquitectura IronGS (F1.2) — PROPUESTA

### 4a. Separación de módulos

```
irongs/
  include/irongs/        API pública C++ SIN Vulkan (heredada de coregs.h/options.h/profile.h)
  core/gif/              GIF: PATH1/2/3, tags PACKED/REGLIST/IMAGE, FLG=3≡IMAGE, cola de entrada  (← frontend/hw_gif_parser, hw_transfers)
  core/state/            registros GS (contextos 1/2, PRMODE, privilegiados SMODE/DISPFB/PMODE/CSR)   (← frontend/hw_gs_registers)
  core/batch/            agrupación de primitivas, decisión de método por draw          (← frontend/hw_batch, decide/)
  core/vram/             SLM 4 MiB (CPU), swizzle de todos los PSM, CLUT, autoridad por byte, coherencia y readback (← memory/, clut/, core2_renderer coherencia)
  core/pixel/            semántica de píxel de referencia (blend, ATST, DATE, ZTST, FBA, dither, COLCLAMP) compartida con cpuref (← pixel/)
  cpuref/                rasterizador CPU de referencia (oráculo, no se usa en producción)
  backend/vulkan/        dispositivo, cargador dinámico, superficies y targets, pipelines y variantes, barreras/interlock, GLM, subidas (← core2_gpu, hw_gs_backend, hw_gs_vulkan_loader)
  backend/vulkan/shaders/ GLSL → SPIR-V incrustado
  present/               composición de display (PMODE/merge), desentrelazado, programador de presentación   (← display/, present_scheduler)
  scale/                 escala interna entera (Sx,Sy), media píxel, escaladores de salida (área, Lanczos-2, EASU/RCAS) (← core2_present_scale, hw_scale_*)
  platform/              interfaz mínima: superficie (VkSurface creada por el host), reloj, entorno y rutas, hilos   (← ayudantes de plataforma de L2)
  profiles/              perfiles de juego declarativos: profiles/tekken4/ (nuevo); profiles/gt4/ solo como referencia de pruebas
```

Reglas de dependencia:
- `core/*` no conoce Vulkan ni la plataforma.
- `backend` depende de `core` y de `platform`.
- `present` y `scale` cuelgan de `backend`.
- `profiles` solo actúa a través de las opciones y los ganchos de la API.

### 4b. Tareas de fundación del fork (F2)

1. **Pin y comparación.**
   - Traer L2 @ `7b9a763c` (≈1,3 MB, un solo commit, sin historial).
   - Hacer un diff automático contra L1 `native/hw_gs` @ `b0008e8a` mediante la API de GitHub, sin clonar GT4Recomp.
2. **Atribución.**
   - LICENSE (Apache-2.0) y NOTICE de L2, más el aviso MIT de L1.
   - Avisos de AMD (FSR1), xxHash y stb.
   - Fichero `THIRD_PARTY.md` con SHA-256 por componente.
   - Cabecera «Modified by IronGS» en cada fichero modificado (Apache §4b).
3. **Auditoría automática de procedencia (puerta de entrada):**
   - Búsqueda de identificadores y rutas de PCSX2 (GSRendererHW, GSTextureCache, GSState, tfx, ps_blend, EmulateAlphaTest…) en todo el árbol, comentarios incluidos.
   - Detección de clones por tokens (p. ej. dolos/JPlag) contra el GS de PCSX2 en una revisión fijada. La ejecuta un script; **ningún agente que vaya a escribir IronGS lee el código de PCSX2**. El script solo informa de las puntuaciones y los fragmentos que coinciden.
   - Retirar los comentarios que citan Q-GSDX-COMPARISON y sustituirlos por referencias a especificaciones propias.
4. **Cabeceras de Khronos.** `KhronosGroup/Vulkan-Headers` en la etiqueta `vulkan-sdk-1.4.363.0` = `6802bb4733b63ed5efd3adb308a6c885ef180ea1` (Apache-2.0 OR MIT). Se sustituyen sin conflicto: son las mismas cabeceras oficiales.
5. **Cargador dinámico.**
   - Mantener el cargador propio de CoreGS (`hw_gs_vulkan_loader`) o adoptar volk 1.4.350 (`3ca312a4…`, MIT).
   - **No enlazar `vulkan-1.lib`.**
6. **Aislar GT4:**
   - HLE de tono y canal (`core2_tone.comp`, `hw_tone_strips.comp`, `hw_scale_tone_carry.comp`), tabla de destellos (`flare_table.hpp`).
   - Borrado doble a rayas, sprites de paleta en CPU, retención 480p y `GT4_FORCE_*`.
   - Funciones con dirección de GT4 (`func_004A2A10`, scratchpad 0x2C0).
   - Valores por defecto: half-pixel `native`, autoflush `sprites`, blend `high`, dither `fine`, `GT4_HW_GAME_FIXES`.
   - `known_shader_variants.inc` (94 KB, específico de GT4).
   - Ruta: pasan todos a `profiles/gt4/`. Las variables de entorno `GT4_*` se sustituyen por `irongs::Options`, con los valores por defecto del perfil activo.
7. **Fuera:**
   - Rutas Win32 (ventana de ejemplo, `GetThreadTimes`) y lanzador Rust.
   - Regla del swapchain RDNA4 (se mantiene como solución condicionada por fabricante).

### 4c. Interlock frente a las alternativas de CoreGS

Estado de CoreGS [V, `IMPLEMENTATION-NOTES` IN-345/352/436/438/466/475/479]:
- Los targets son `r32ui` storage images de palabras GS, tanto de color como de profundidad.
- El fragment shader uber hace en shader el blend, ATST, DATE, dither, niebla y ZTST.
- Con `VK_EXT_fragment_shader_interlock` (pixel interlock, imágenes `coherent`), las secuencias de triángulos comparten un render pass. Sin la extensión, hay una barrera por primitiva (≈7 100 barreras por fotograma).
- Sin `coherent` el interlock diverge (269 fotogramas de menú distintos).
- Hay interruptores para desactivarlo (`--no-interlock`, `GT4_HW_INTERLOCK=0`).
- El modo ROP de función fija (`ropBatches`) existe, pero no es exacto para el blend.
- La textura sobre el target actual se resuelve copiando antes del lote (`selfCopy`).
- `VK_EXT_rasterization_order_attachment_access` y `attachment_feedback_loop_layout` aparecen en la especificación como opcionales, pero no se usan.

| Mecanismo | Blend PS2 (factor > 1, `(A−B)·C>>7`, wrap COLCLAMP=0, PABE) | Feedback (leer el target al dibujar) | Profundidad (Z24/Z32 exactas, ZTE/ZMSK, AFAIL ZB_ONLY) | Fidelidad | Coste | Disponibilidad |
|---|---|---|---|---|---|---|
| **Interlock + storage images** (CoreGS por defecto) | Exacto: aritmética entera en el shader | Lectura y escritura ordenadas por píxel dentro del draw; entre draws, coherente | Exacto: comparación entera, Z en palabras GS | Máxima. Ya validada en IronRender 0.6–0.7 (VRAM bit-idéntica entre D3D12/ROV y Vulkan/interlock, 99,98 % de píxeles exactos frente a CPU) | Se pierden el early-Z y la compresión de color. En CoreGS, quitar el interlock apenas cambia el coste (≈2 %, IN-436/438) | NVIDIA, Intel (HD 620 lo tiene, IN-475) y AMD RDNA en Windows. RADV/Steam Deck: **a verificar en el dispositivo [H]**. Android: casi nunca [H] |
| Barrera por primitiva (respaldo de CoreGS) | Exacto | Exacto | Exacto | Igual que interlock | Muy alto, con 7 100 barreras por fotograma | Universal (Vulkan 1.2) |
| Función fija (ROP) + depth attachment | Solo modos expresibles con factor ≤ 0x80. Sin wrap ni PABE complejo | Necesita copias | D32F: no es exacto en Z32 > 2^24 | Parcial | El más bajo (early-Z y compresión) | Universal |
| `rasterization_order_attachment_access` + input attachments | Exacto, con blend en shader leyendo el attachment | Exacto dentro del pass | Exacto si Z va en un color attachment `r32ui` | Alta | Medio | ARM, Qualcomm y AMD en algunos drivers. **Buena candidata para Android [H]** |
| Copia previa (`selfCopy`) | — | Exacto para la lectura de textura sobre el target, no para el blend | — | Correcta para RTT | Coste de la copia | Universal |

**Decisión propuesta:** el interlock **no se descarta; es la ruta principal** en escritorio y Steam Deck cuando existe.
- **Por qué:** es el único mecanismo que hace exactos a la vez el blend completo de la PS2, el feedback y la Z entera sin una barrera por primitiva. Además, tenemos prueba propia de exactitud (IronRender 0.6–0.7) y CoreGS ya lo ha integrado y validado (249/250 CTest en ambos modos).
- **Cadena de respaldo, seleccionada en tiempo de ejecución por capacidades:**
  1. `rasterization_order_attachment_access`, sobre todo en Android (Mali/Adreno).
  2. Barreras por lotes no solapados. Requiere un análisis de solapamiento de rectángulos por draw: es una mejora sobre «una barrera por primitiva».
  3. ROP de función fija solo para los draws cuya clasificación demuestre que son exactos (factor ≤ 0x80, sin wrap, sin feedback, Z16/Z24).
- **Criterio de selección:** cada respaldo debe dar la misma VRAM que la ruta con interlock en los fixtures (el oráculo `cpuref`). Si no la da, queda marcado como «aproximado» y desactivado por defecto.
- Primera tarea de F2/F3: medir con el histograma GS de Tekken 4 cuántos draws necesitan ruta en shader.

### 4d. Escalado y presentación

- Escala interna entera (Sx, Sy) de 1 a 12. Es el modelo CORE2: un solo target a escala, sin copia 1×.
- Media píxel `native` como valor de partida, a validar en Tekken 4.
- Escalador de salida: área cuando la imagen se reduce; Lanczos-2 o EASU (FSR1) cuando se amplía; RCAS opcional. Coincide con las conclusiones de «Escalado eficiente» en TTT.
- Una presentación por vblank del juego. El programador decide entre presentar un fotograma nuevo, retener el anterior o no presentar. Modos FIFO y Mailbox.
- **La presentación no altera el reloj de emulación** (§5.6).

### 4e. Plataforma

| Plataforma | Implicación en IronGS |
|---|---|
| Windows | Vulkan con cargador dinámico. Interlock disponible en NVIDIA, AMD e Intel |
| Linux / Steam Deck | El mismo código. RADV; el interlock se comprueba en el dispositivo [H] |
| Android | Superficie que crea el host. Sin interlock; ROAA o barreras. El perfil Vulkan (1.1 o 1.3) se decide más adelante |

El núcleo exige Vulkan 1.2, timeline semaphores, `fragmentStoresAndAtomics` y R32_UINT storage, igual que CoreGS. El interlock y ROAA son opcionales.

---

## 5. Recompilación PAL de SCES_508.78 (F1.3) — PROPUESTA

### 5.1 Hechos estáticos nuevos [V] (lectura del ELF dentro de la ISO, sin extraer)

- **Overlays DVP.**
  - `.DVP.ovlytab` contiene 23 entradas de 12 B.
  - Los LMA están en `.vudata`, entre 0x305E88 y 0x30A368, así que **el microcódigo VU va incrustado en el ELF**.
  - Grupos:
    - grupo 1: 18 overlays con VMA de 0x0000 a 0x3C00, hasta 0x3E90, lo que solo cabe en los 16 KiB de VU1. Hay que confirmar si es VU1 [H];
    - grupo 2: 4 overlays con VMA hasta 0xEB8 (4 KiB): VU0 micro o VU1 [H];
    - grupo 3: 1 overlay;
    - dos overlays tienen «unknvma»: se cargan en una dirección dinámica.
- **Syscalls.** El código usa ≈145 números de syscall distintos (heurística `li v1,N; syscall`): ≈107 positivos y 38 negativos (variantes de interrupción). Esa es la lista de cobertura que debe tener el kernel HLE.
- **SetGsCrt** (syscall 2):
  - El envoltorio está en `0x00280BE0`.
  - Se llega por saltos de cola desde `0x0028AAC8` y `0x0028AB40` (rutinas de libgraph, probablemente `sceGsResetGraph`).
  - Los argumentos de entrelazado, modo y FFMD llegan por registro. **El modo de vídeo se decide en tiempo de ejecución, así que hay que trazarlo; no se puede leer estáticamente.**
- **Acceso a hardware.**
  - `lui 0x1000` (DMAC, timers, VIF y GIF) aparece 515 veces.
  - `0x1001` aparece 22 veces, `0x1100` (memoria VU) 28 veces y `0x1200` (GS privilegiado) 10 veces.
  - Las únicas cadenas de rutas son `cdrom:\IRX\IOPRP243.IMG;1`, `rom0:UDNL` y `rom0:ROMVER`.
  - **No hay IRX incrustados en el ELF** (ni una cabecera ELF en `.data`, `.rodata` ni `.vudata`).
  - Los módulos de pad, tarjeta y sonido se cargan desde `rom0:` o desde un búfer leído de DATA.BIN, con nombres que no aparecen en claro [H].
- **MFIFO.** `.mfifo` (0x80040 B) está en `0x00100000` y `.ot` en `0x00180040`: un anillo MFIFO de 512 KiB y una tabla de orden.

### 5.2 Procedimiento reproducible (diseño)

1. `tools/verify_iso`: tamaño, SHA-256, SYSTEM.CNF, ELF SHA-256 `30caf994…`. Si algo no coincide, la ejecución se rechaza.
2. `tools/elf_extract`: lee el ELF de la ISO y lo deja en `cache/` (ignorado por Git). Comprueba su SHA-256.
3. **EE.** Se usa `eerecomp` de ps2-web-recomp con un fichero de configuración versionado `games/tekken4/recomp.toml`, que solo contiene direcciones, no datos.
   - Semillas: el punto de entrada, los punteros a función encontrados en `.data` y `.rodata`, las tablas de saltos y los manejadores registrados en tiempo de ejecución (INTC, DMAC, alarmas).
   - El código que falte se ejecuta en el intérprete EE (`686d9aa2`) y se **registra**. Cada dirección registrada se convierte en una semilla nueva, en un bucle iterativo hasta cubrirlo todo.
   - Se prueba por unidad. La salida es determinista: el mismo ELF y la misma configuración producen el mismo hash de `generated/`.
4. **VU.**
   - Se enumeran estáticamente los 23 overlays (`.DVP.ovlytab`) y se compilan AOT.
   - Se registran en tiempo de ejecución los microprogramas subidos por VIF MPG desde otras zonas (equivalente a `PS2_VU_RECORD`). Los nuevos se añaden a la lista versionada, que solo guarda hashes y direcciones.
   - Objetivo: 0 ejecuciones en el intérprete VU1 en los escenarios canónicos.
5. **DMA, MFIFO y GIF.**
   - DMAC completo, incluidos el modo cadena y el MFIFO con D_CTRL MFD=GIF (anillo en 0x100000, `D_RBOR/D_RBSZ`) y el drenaje parcial.
   - Caminos GIF: PATH1 (XGKICK de VU1), PATH2 (VIF1 DIRECT/DIRECTHL) y PATH3 (DMA GIF), con su arbitraje.
   - `sceGsSyncPath` se modela sin bucles de espera activa.
   - Todo lo que sale del GIF entra en la cola de IronGS.
6. **IOP.**
   - El arranque hace `rom0:UDNL cdrom:\IRX\IOPRP243.IMG`. Los módulos de kernel que trae IOPRP243 (CDVDMAN, CDVDFSV, FILEIO, MODLOAD, THREADMAN, SIF…) los atiende la HLE del runtime.
   - Los IRX de juego cargados desde búfer o desde el disco se interpretan en el R3000, como hace ps2-web-recomp.
   - Hay que localizar el controlador de sonido y verificar que se carga desde memoria (como GoW II).
7. **Vídeo.**
   - Se trazan `SetGsCrt(interlace, omode, ffmd)` y las escrituras de SMODE1/SMODE2/DISPLAY.
   - Si el juego ofrece un selector de 60 Hz, se respeta su elección: el runtime **sigue el modo que programa el juego**.
   - Nunca se fuerza 60 Hz cambiando la cadencia del vblank emulado. Es decir: en PAL 50 Hz, el vblank emulado va a 50 Hz y la lógica del juego no se acelera.
   - La adaptación a un monitor de 60, 120 o 144 Hz la hace la presentación: repite o retiene fotogramas, o usa VRR. El reloj de simulación no cambia.
8. **Enlace.** Se compila el código generado más el runtime, IronGS y la plataforma con el clang fijado (§6). Los resultados se registran en `build/manifest.json`.

---

## 6. Recuperación total y versiones fijadas (F1.4) — PROPUESTA

### 6.1 Qué se versiona y qué se regenera

| Se versiona (GitHub, privado) | Se regenera (está en `.gitignore`) | Nunca se versiona |
|---|---|---|
| `docs/`, `reports/`, `tools/`, `runtime/`, `irongs/`, `platform/`, `recomp/` (código propio y los forks) | `cache/` (ELF extraído, índices) | La ISO y cualquier fichero extraído (ELF, DATA*.BIN, IOPRP, IRX) |
| `games/tekken4/` (configuración, direcciones, hashes y lista de programas VU como hashes) | `generated/` (código C++ traducido) | Estados, tarjetas, capturas GIF y VRAM, volcados |
| `deps.lock.json` (cada dependencia con URL, versión, commit y SHA-256) | `build*/`, `out/` | Credenciales y tokens |
| `toolchain.lock.json` (versiones exactas y hashes de los instaladores) | `deps/` (descargas fijadas) | Binarios con código del juego (D-P5: se publican solo como asset de Release, nunca en el repositorio) |
| Fixtures sintéticos sin datos del juego, y hashes esperados | `.vkcache/` (caché de pipelines) | |
| `LICENSE`, `NOTICE`, `THIRD_PARTY.md`, `.gitignore`, `.gitattributes` | | |

### 6.2 Versiones fijadas propuestas (2026-12-05) [V: versiones y SHA consultados]

| Elemento | Versión / commit | Licencia |
|---|---|---|
| ps2-web-recomp | `d8a0a452274447b8e1da984bba1a82f7716e3e8f` | MIT |
| CoreGS (L2) | `7b9a763c0cddd98ed425ca9c1de51481745834ff` | Apache-2.0 |
| CoreGS (L1, referencia MIT) | gt4-staticrecomp `b0008e8a93b05ff0556cb3347204699c225d85bc` | MIT |
| Vulkan-Headers | `vulkan-sdk-1.4.363.0` = `6802bb4733b63ed5efd3adb308a6c885ef180ea1` | Apache-2.0 OR MIT |
| glslangValidator | 16.2.0, SHA-256 `db832826…b6bc` (el pin de CoreGS). Subir a 16.7.0 (`d1af4663…`) solo como cambio intencionado y verificado (mismo SPIR-V o mismas pruebas) | BSD/MIT/Apache, más la excepción Bison (solo herramienta) |
| Vulkan SDK (cargador para desarrollo y capas de validación) | LunarG 1.4.363.1 | Varias (herramienta) |
| volk (opcional) | 1.4.350 = `3ca312a4f38baa63d8006b6905abbeeb89c8087d` | MIT |
| SDL3 (ventana, entrada, audio; sustituye a SDL2) | `release-3.4.22` = `4efb4a0d95e8187a77f2574d197e6843e483c5bf` | Zlib |
| xxHash | 0.8.3, vendorizado en CoreGS (la 0.8.4 existe; no se cambia sin motivo) | BSD-2 |
| stb_image | 2.30, vendorizado en CoreGS | PD/MIT |
| Compilador | LLVM clang **23.1.4** (`7a941dfb2877a0b8cf30323fefa85ad019e0b0f5`), el mismo que Tekken Tag (`C:\Program Files\LLVM`) | Apache-2.0 con excepción LLVM |
| Windows SDK / CRT | 10.0.26100.0; MSVC 14.44.35207 (VS 2022 Build Tools) | MS |
| CMake / Ninja / Python / Git | 4.4.4 / 1.13.2 / 3.10.5 / 2.47.1 (los instalados hoy) | — |

Notas:
- La versión de clang se fija por hash del instalador en `toolchain.lock.json`.
- Linux y Steam Deck: clang 23.1.4 del mismo commit (paquete o compilado), definido en la F8.

### 6.3 Procedimiento de reconstrucción en un equipo limpio

1. Instalar la toolchain de `toolchain.lock.json`. `tools/bootstrap` comprueba versiones y hashes.
2. `git clone` del repositorio privado.
3. `tools/fetch_deps`: descarga las dependencias de `deps.lock.json` a `deps/`, comprobando el SHA-256. Si un archivo no coincide, se rechaza y no hay respaldo silencioso.
4. `tools/verify_iso <ruta>`: comprueba la ISO del usuario (§5.2-1). La ISO no se copia.
5. `tools/build_all <ruta ISO>`: extrae el ELF a `cache/`, ejecuta `eerecomp` y `vurecomp` hacia `generated/`, y compila.
6. `tools/selftest`: ejecuta los fixtures sintéticos, los hashes de `generated/` y el arranque determinista de N vblank con el hash de fotograma esperado.

### 6.4 Prueba obligatoria de recuperación completa — PROPUESTA

- **Cuándo:**
  - al cerrar cada fase desde la F2;
  - antes de cualquier paquete;
  - tras cambiar `deps.lock.json` o `toolchain.lock.json`.
- **Dónde:**
  - en un directorio nuevo **fuera** del proyecto, por ejemplo `%TEMP%\t4_recovery_<fecha>`, con presupuesto ≤ 3 GB, que se borra al terminar;
  - o en un usuario o VM limpios, opcional.
  - Nunca se copia la ISO: se pasa la ruta original, de solo lectura.
- **Criterio de aprobado:**
  - (a) `fetch_deps`, `verify_iso`, `build_all` y `selftest` pasan sin red, aparte de las URL fijadas;
  - (b) el hash de `generated/` es igual al de referencia;
  - (c) el ejecutable es igual al de referencia tras normalizar el PE (sello de tiempo), con la técnica que usó TTT en F3 de cierre;
  - (d) los hashes de los fotogramas de los escenarios deterministas coinciden;
  - (e) en el informe de recuperación figura cuánto disco se usó y que se limpió.
- **Si falla:** bloquea el cierre de la fase.

---

## 7. Metodología de validación diferencial

Sin cambios respecto a F0. Se añaden las puertas siguientes:
- Puerta de procedencia de IronGS (§4b.3).
- Equivalencia de los respaldos de interlock (§4c).
- Prueba de recuperación (§6.4).

---

## 8. Decisiones pendientes del usuario

| ID | Decisión | Recomendación |
|---|---|---|
| D-P1 | Base de recompilación | **Resuelta**: ps2-web-recomp @ `d8a0a45` |
| D-P2 | Uso de los proyectos GPL de Tekken 4 | Leer solo los README; no consultar su código (coherente con 0.5) |
| D-P3 | Nombre IronGS / IronRender | **Resuelta**: IronRender queda congelado; IronGS = fork de CoreGS |
| D-P4 | GS principal | **Resuelta**: IronGS. El compute exacto de ps2-web-recomp queda como oráculo |
| D-P5 / 0.7 | Distribución de ejecutables | **Resuelta por el usuario (2026-12-08)**: se publica el motor precompilado con `PROVENANCE.md` (código del juego traducido sin licencia libre, cuestión abierta declarada), con el mismo criterio que Tekken Tag Native Recomp; también fuentes y compilación local. Auditoría previa: `reports/INFORME_COMPARATIVO_DISTRIBUCION_TAG_T4.md`. En el repositorio siguen sin versionarse binarios ni código generado |
| D-P6 | Perfil Vulkan para Android | Más adelante; preferencia ROAA |
| D-P7 | GitHub | **Resuelta**: privado |
| D-F1-1 | Base de IronGS: L2 Apache-2.0 @ `7b9a763c` (recomendada) o L1 MIT @ `b0008e8a`; licencia de los ficheros nuevos | **Resuelta (mandato F2)**: L2 @ `7b9a763c`, ficheros nuevos Apache-2.0 |
| D-F1-2 | Aceptar el riesgo residual de sala limpia de CoreGS, condicionado a la auditoría automática de similitud (§4b.3) como puerta de la F2 | **Resuelta**: auditoría F2.1 ejecutada, sin riesgo material (§9) |
| D-F1-3 | ¿Se permite ejecutar la herramienta de similitud contra un checkout de PCSX2 fijado (GPL, solo lectura, fuera del repositorio, borrado después y sin que ningún agente lea el código)? | **Resuelta**: sí; checkout de 16 MB, borrado tras la auditoría |
| D-F1-4 | Sustituir SDL2 por SDL3 en el runtime | **Resuelta**: SDL3 (`release-3.4.22`, se trae en F3+) |

---

## 9. Decisiones técnicas de la F2 (2026-12-05) [V]

- **D-F2-1, auditoría de procedencia.** `tools/audit/provenance.py` (winnowing de tokens, modos `norm` y `raw`, k/w configurables, solapamiento de comentarios en 8-gramas). La salida contiene ubicaciones, recuentos y hashes, nunca texto de la referencia. Resultados en `audit/f2/` y en el informe F2 §1. Sin riesgo material; las coincidencias son tablas de hardware del GS, código de terceros (IDCT de stb_image) y modismos triviales. La ausencia de coincidencias no es garantía jurídica.
- **D-F2-2, dependencias no vendorizadas.** ps2-web-recomp, Vulkan-Headers y glslang se traen fijados a `deps/` (ignorado). ps2-web-recomp se usa sin modificar; si hiciera falta cambiarlo (F2c+), se hará un fork propio con su historial, no una copia.
- **D-F2-3, glslang 16.7.0.** Sustituye al pin 16.2.0 de CoreGS como cambio intencionado: misma suite (CTest 208/208). El pin de hash de CoreGS se mantiene; el hash de `glslang.exe` vive en `deps.lock.json` (`tool_sha256`) y lo pasa `build_irongs.py`.
- **D-F2-4, carga de Vulkan.** Las bibliotecas de IronGS nunca enlazan el cargador (`hw_gs_vulkan_loader` resuelve en tiempo de ejecución). Solo los fixtures y `coregs_replay` enlazan `coregs_vulkan_loader`; en Windows sin SDK se genera `vulkan-1.lib` desde las exportaciones del `vulkan-1.dll` del sistema (`llvm-readobj` + `llvm-dlltool`). No se instala el Vulkan SDK.
- **D-F2-5, nombres.** IronGS mantiene el espacio de nombres y los targets `coregs` para que el diff contra upstream sea mínimo; la identidad va en `IRONGS.md`, NOTICE y README.
- **D-F2-6, perfil GT4.** Opción `IRONGS_BUILD_PROFILE_GT4` (activa con las pruebas): se conserva como referencia de los fixtures heredados; ningún host de juego lo enlaza.
- **D-F2-7, CTest en serie.** Con `-j8` fallan 5 fixtures de GPU por contención (VK_ERROR_DEVICE_LOST, falta de memoria); en serie pasan todos. `build_irongs.py` ejecuta CTest en serie por defecto.
- **D-F2-8, reproducibilidad.** Lo que se compara es la salida regenerable: el árbol generado (`generated.lock.json`) y el SPIR-V de IronGS. Los binarios de herramientas no son bit a bit reproducibles entre directorios (rutas incrustadas) y no se usan como criterio.
- **D-F2-9, rutas con caracteres especiales.** En Git Bash, las rutas con comas o corchetes no se convierten solas: se pasan con `pwd -W` (forma `C:/...`).
- **D-F2-10, publicación.** Repositorios privados `Isaaki87/Tekken4NativeRecomp` e `Isaaki87/IronGS`; el principal fija IronGS como submódulo por commit. Las ramas de trabajo de IronGS se publican en su propio repositorio antes que el commit del principal que las fija (si no, la recuperación falla). Los commits llevan la identidad Git global del usuario.

---

## 10. Decisiones técnicas de la F3 (2026-12-05) [V]

- **D-F3-1, runtime sin fork.** ps2-web-recomp `d8a0a452` compila y enlaza en Windows con clang 23.1.4 sin cambios, y el código generado también. No se crea fork; si hiciera falta modificarlo, se haría un fork con historial (D-F2-2).
- **D-F3-2, ejecutable de diagnóstico.** `ps2run` sin ventana, con el GS por software del runtime (solo diagnóstico, unos 31 fps). Sin WebGPU (`build_runtime.py` falla si aparece `third_party/wgpu-native`) y sin SDL2. SDL3 entrará con la ventana y la entrada (F4).
- **D-F3-3, verificación de la traducción.** La referencia es el intérprete del propio runtime (`PS2_INTERP_RANGE=180000,2b0000`). Fotogramas, syscalls, contadores y ciclos deben ser idénticos al traducido. Se repite cuando se amplíe la cobertura (menús, combate).
- **D-F3-4, lock de diagnóstico.** `games/tekken4/diag.lock.json`: 600 fotogramas desde la entrada, volcado cada 100, con ciclos, hashes de fotograma, fallos y misses. Solo hashes; las imágenes nunca se versionan. `recovery_test.py` lo reproduce.
- **D-F3-5, 60 Hz.** El juego tiene un selector nativo (PAL50/50 Hz, PAL60/60 Hz y Progressive Scan) en el fotograma 100. El modo de 60 Hz se obtiene eligiéndolo con la entrada emulada, nunca alterando el vblank.
- **D-F3-6, microcódigo VU.** La autoridad son los 23 paquetes VIF MPG de `.vudata`, no las secciones `.DVP.overlay` (fuera de los segmentos y distintas byte a byte). 18 para VU1, 4 para VU0 y 1 (`435443`) sin cargar en el arranque. El AOT con vurecomp se integrará al capturar el conjunto completo (F4); hasta entonces VU1 va por JIT.
- **D-F3-7, interfaz con IronGS (diseño).** Un sumidero de GS en el host traduce `gif::transfer` a `Renderer::gif_transfer`, `gs::write_privileged` a `write_privileged`, LOCAL→HOST a `read_transfer_fifo`, SIGNAL/FINISH a `set_stream_event_handler` y vblank a `set_display_field` + `end_frame`/`present`. No se toca el renderizado de IronGS.
- **D-F3-8, CI de IronGS (F3.0, cerrada).** Causa raíz con el log real: Clang 20 del runner frente a la MSVC STL 14.52.37025, que exige Clang 22+ (STL1000). Decisión: el job de Windows usa **LLVM 23.1.4, la misma versión que el entorno local**, desde el MSI oficial verificado por SHA-256 (`15e49aca…9127`) y extraído con `msiexec /a` en `RUNNER_TEMP`. CMake recibe ese `clang-cl` de forma explícita y el configure falla si no identifica 23.1.4. No se desactivan las comprobaciones de la STL ni pruebas. Subir de versión = cambiar `LLVM_VERSION` y `LLVM_SHA256` a la vez y actualizar `toolchain.lock.json` en el mismo cambio.

## 11. Decisiones técnicas de la F4 (2026-12-05, cerrada)

- **D-F4-1, corrección del runtime (DECIDIDA: opción a, parche fijado).** El bloqueo de la carga de escenario es un fallo del runtime ps2-web-recomp `d8a0a45` (MIT): toSPR (ch9) en cadena con TTE no escribe el tag de 128 bits en el SPR. La corrección mínima (`runtime/src/dmac.cpp`, `run_chain`) se versiona como parche propio `patches/ps2-web-recomp/0001-dmac-tospr-chain-tte-writes-tag.patch`, listado en `deps.lock.json` (`patches`, SHA-256 c09dfa18…). `tools/fetch_deps.py` lo aplica sobre el commit fijado (idempotente, verifica el hash, falla si hay cualquier otro cambio en el árbol); `tools/build_runtime.py` exige el mismo estado. Se descarta el fork (b) por ahora: exige crear un repositorio (permiso del usuario) y un parche de 6 líneas no lo justifica. No se oculta el fallo con fallbacks: se corrige la semántica de hardware.
- **D-F4-2, entrada determinista.** La entrada se inyecta con `--press`/`--axis` de ps2run por número de fotograma (`run_diag.py --press/--script`). Los estados (`--save-state`/`--load-state`) solo sirven para iterar; la certificación se hace desde el arranque y los estados no se versionan (contienen memoria del juego).
- **D-F4-3, modos de vídeo.** PAL60 y Progresivo se eligen en el selector del juego con confirmación «Yes» (left + cross). No se fuerza el modo; la frecuencia la decide `SetGsCrt`.
- **D-F4-4, limitaciones del GS de diagnóstico.** (Corregido tras D-F4-5: el FMV gris era el velo de basura del fallo TTE; con el parche el vídeo se ve.) El 480p no volcado se documenta como limitaciones del host de diagnóstico y se verificarán con IronGS; no se corrigen en el rasterizador de software.
- **D-F4-5, referencia F3 regenerada por la corrección TTE.** Con el parche, los 6 fotogramas de `diag.lock.json` cambian (ciclos, fallos y fallos de traducción idénticos: 3 538 947 437 ciclos). Comparación visual [V] del selector: sin parche, un velo gris a pantalla completa (datos basura copiados por ch8 con el QWC equivocado) aclara fondo y panel; con parche, fondo negro y panel sólido, que es lo esperado. El juego ya usa ch9+TTE antes del selector. Se regenera el lock con el runtime parcheado y la clase de fallo nueva `vif_unknown_command`; verificado MATCH en una segunda ejecución recompilada y con el intérprete del EE (`--interp-range 180000,2b0000`). [H] El vídeo «gris» de F4.2 puede ser el mismo velo: revisar con el parche antes de atribuirlo al GS de diagnóstico.
- **D-F4-6, IPU IDEC (parche 0002) [V].** Las 124 IDEC por paso de menú (`cmd 0x10010000`: QSC 1, sin DTD, RGB32; CTRL `0x00600000`: tabla intra VLC 1, cuantificación no lineal, MPEG-2) eran **todas** las vistas previas de 240×176 de Mode Select (15×11 = 165 macrobloques). Volcado del flujo con una compilación de laboratorio (`PS2_IPU_DUMP`, fuera del árbol fijado) y reanálisis con las tablas del propio runtime: las 124 fallan en el macrobloque 166. Tras el macrobloque 165 el flujo trae un incremento de dirección (`1`), relleno de ceros y el código de inicio `0x000001B0`; el runtime solo buscaba el código de inicio **antes** del MBAI, así que intentaba decodificar un macrobloque inexistente → `BadCode` → ECD en lugar de SCD, `busy` a 0 **sin la interrupción de fin de IPU** (INTC 8). Impacto real medido: ninguno visible (los 165 macrobloques ya salían: 1 309 440 qwords = 124 × 165 × 64, idénticos con y sin la corrección; fotogramas del menú idénticos); el riesgo era semántico (bandera de error y falta de interrupción). Corrección mínima: tras el MBAI, si siguen 8 bits a cero, alinear a byte y terminar como con el código de inicio. Parche `patches/ps2-web-recomp/0002-ipu-idec-start-code-after-mbai.patch` (SHA-256 `3eb82171…`) fijado en `deps.lock.json` y aplicado por `fetch_deps`/`build_runtime` igual que el 0001. Resultado: 0 `bad code`. Se deriva solo del flujo observado y de las tablas del runtime (MIT/BSD-2); no se ha consultado código de PCSX2.
- **D-F4-7, clasificación de errores IPU.** `run_diag.py` cuenta `ipu_bad_code` (`[ipu] bad code in command`) como fallo. Una clase añadida después de escribir un lock cuenta como 0 en ese lock (el lock certificaba cero fallos de todas las clases conocidas); así no se reescriben referencias certificadas solo por ampliar la clasificación.
- **D-F4-8, candidatas de VU1 para F7 (sin optimizar).** Entradas `14A8` (paquete MPG de `.vudata` en 0x307218, 0x3E8 B = 125 instrucciones, 1,40 M llamadas = 61,5 % de las de VU1 en combate) y `32A0` (paquete 0x308C68, 0x960 B = 300 instrucciones, 455 k = 20 %). Juntas, el 81,5 % de las llamadas VU1. [H] transformación/iluminación de mallas de personaje y escenario con XGKICK (PATH1 domina el GIF). Prioridad 1 y 2 para el AOT/kernels exactos de F7; en F4 siguen por el JIT de producción, sin tocar.
- **D-F4-9, recuperación con combate.** `recovery_test.py` comprueba que `fetch_deps` aplicó cada parche fijado (hash + `git apply --reverse --check`) y reproduce en paralelo, desde la entrada del ELF y con sus guiones, las referencias de combate (`combat.lock.json`, `combat_paul.lock.json`, `practice.lock.json`; `--no-combat` para omitirlas). Los locks escritos con `--script` guardan la ruta del guion (`script`). `t4lib.start` crea el log en exclusiva y añade el PID si dos herramientas arrancan en el mismo segundo (antes se mezclaban los logs de ejecuciones paralelas).
- **D-F4-10, referencia de combate completo.** `combat_full.lock.json` (guion `arcade_kazuya_full.txt`, 11 500 fotogramas, cada 250) certifica desde el arranque el combate entero hasta GAME OVER y la vuelta a Mode Select: MATCH en dos ejecuciones recompiladas, y en 16 de los 17 fotogramas comunes con la cadena de estados `vs → mid → end3000 → endH`. El que difiere se explica por el Start 10 fotogramas antes en la cadena, así que guardar y cargar estados es exacto. Cuesta unos 55 minutos en el host de diagnóstico, por encima de la norma de campañas de 30 minutos, y por eso no forma parte de `recovery_test.py` por defecto. Se repetirá solo si cambia el runtime o la traducción, y entonces con IronGS, más rápido.

## 12. Decisiones técnicas de la F5 (2026-12-05, cerrada: GO CONDICIONADO para F6) — integración de IronGS (Vulkan)

### D-F5-1. Interfaz GS runtime ↔ IronGS (auditoría F5.1) [V: lectura del código fijado]

Flujo del runtime (ps2-web-recomp `d8a0a452` + 0001/0002), en modo de un hilo (el de las referencias):

| Tráfico guest | Dónde entra en el runtime | Qué ve el guest | Qué necesita IronGS |
|---|---|---|---|
| PATH1 (XGKICK de VU1), PATH2 (VIF1 DIRECT/HL), PATH3 (DMA GIF ch2, enmascarable con MSKPATH3/M3R) | `gif::transfer` → arbitraje y retención de PATH3 → `gif::out` → `gif::render(path, qwords)` | — | Los bytes GIF crudos de cada ruta, en el orden en que el GS los recibe: `gif_transfer(path, bytes)` |
| Registros generales (A+D, PACKED, REGLIST) | `walk()` → `gs::write`/`write_packed` | SIGNAL/FINISH/LABEL (0x60–0x62) → `gs::signal` → CSR, SIGLBLID, INTC 0 | Los mismos bytes (los interpreta él) |
| HOST→LOCAL (TRXDIR 0) | paquetes IMAGE → `write_image` | — | Los mismos paquetes IMAGE |
| LOCAL→LOCAL (TRXDIR 2) | `local_copy()` | — | Los mismos bytes |
| LOCAL→HOST (TRXDIR 1) | DMA ch1 o lectura de 0x10005000 → `gs::read_image` → `render_read_image` | **Sí:** los datos leídos | **Sincronización real:** `read_transfer_fifo` (vacía el lote, lee de la GPU y espera) |
| Registros privilegiados (0x12000000–0x12001FFF) | `hw::write64/32` → `gs::write_privileged` | CSR (FINISH/SIGNAL ack, RESET, FIELD), IMR → INTC 0 | PMODE, SMODE2, DISPFB1/2, DISPLAY1/2, BGCOLOR, CSR: `write_privileged` |
| SetGsCrt (syscall 2) | `hw::gs_set_crt` (solo fija `g_options.pal`) | modo de vídeo | **SMODE1** (la BIOS lo programa; el juego nunca lo escribe): sin él IronGS no conoce el modo y presenta negro |
| VBlank / campo | `system::vblank` → `hw::vblank_start` → `gs::vblank(true)` (alterna CSR.FIELD, INTC 2/3) | CSR.FIELD, interrupciones | `flush()`, `set_display_field(odd)`, `present(fase)` |
| MFIFO (ch1↔ch8 con RBOR/RBSR) | lo resuelve el DMAC antes de `gif::transfer` | — | Nada aparte |

**Diseño:**
- **Lo que el guest observa sigue en el runtime.** CSR, SIGNAL/FINISH/LABEL, IMR, interrupciones, estado de transferencias, campo y temporización de VBlank son los del runtime; IronGS no responde a nada que el juego lea salvo LOCAL→HOST. Así la simulación (ciclos EE, eventos, entrada) es la misma con cualquier backend.
- **Asíncrono:** `gif_transfer`, `write_privileged`, `flush` y `present` no esperan a la GPU (IronGS graba y envía lotes). Ninguna espera global por fotograma.
- **Síncrono:** solo LOCAL→HOST (`read_transfer_fifo`, exacto, puede bloquear el hilo GS hasta que la GPU termine) y el apagado (`wait_idle`). Se cuentan en cada ejecución (`gs_local_to_host_reads`).
- **Sin copias:** el observador recibe el puntero del runtime (`render(path, data, qwc)`), sin copia intermedia, también en PATH1.
- **Un solo hilo:** con observador, la emulación corre en un hilo (el modo certificado en F3/F4); el hilo de emulación es el «hilo GS» de IronGS (INTEGRATION.md §5). Los modos con hilos de render/VU del runtime no se usan.

### D-F5-2. Parche 0003 del runtime: observador GS genérico [V]

`patches/ps2-web-recomp/0003-gs-observer-hook.patch` (`dc441376…`): cabecera nueva `ps2/gs_observer.hpp` (`ps2::gs::Observer`: `gif`, `privileged`, `set_crt`, `vblank`, `read_image`; `set_observer(obs, replace_raster)`), y cinco ganchos: `gif::render`, `gs::write_privileged`, `hw::gs_set_crt`, `gs::vblank(true)` (tras alternar el campo) y `gs::render_read_image`. Con `replace_raster` el rasterizador por software deja de dibujar (`cpu_raster()` pasa de `constexpr true` a una variable) y LOCAL→HOST responde el observador; el estado de las transferencias se sigue llevando en el runtime. Sin observador el comportamiento es el de antes (las referencias de software lo certifican). Nada del parche es específico de Tekken 4.

### D-F5-3. Host nativo `t4native` (SDL3) [V]

- `native/host_sdl3.cpp` implementa `open_window`/`run_window` de `host/window.hpp` y se enlaza con `host/main.cpp` **sin modificar**: mismas opciones que `ps2run` (`--press`, `--frames`, `--save-state`…), por eso los guiones de F4 se reproducen tal cual.
- Backend por `T4_GS`: `irongs` (por defecto; rasterizador por software apagado), `both` (el software dibuja y responde; IronGS dibuja en paralelo, para comparar) y `software` (referencia de diagnóstico mostrada con una textura SDL).
- Núcleo portable: `native/irongs_observer.cpp` solo usa el runtime y la API pública de IronGS. La única pieza de Windows es obtener el `HWND` de la ventana SDL3 (`#ifdef _WIN32`), porque IronGS crea hoy su superficie con `vkCreateWin32SurfaceKHR`. Limitación documentada: en Linux/macOS falta en IronGS una entrada de superficie genérica (cambio de IronGS en su repositorio, no hecho en F5).
- SMODE1 de la BIOS a partir de SetGsCrt (modo 2 NTSC `0x740834504`, 3 PAL `0x740836504`, 0x50 480p `0x1742890504`; SMODE2 = INT | FFMD<<1, 0 en 480p).
- Ritmo: el del guest (50 Hz PAL, 60 Hz NTSC/480p según cuenta el runtime), con `SDL_DelayPrecise`; presentación `mailbox` (IronGS cae a `immediate`/`fifo` si no existe), así un `present` no espera al monitor; un retraso de más de 3 periodos reinicia el reloj sin ráfagas de recuperación. Nunca supera el ritmo del modo del guest.
- Entrada: teclado (mismo mapa que el host SDL2 del runtime) y mandos SDL3 en J1; un segundo mando conecta J2 (`set_pad_connected(1)`). Mientras quedan pulsaciones de guion, la entrada en vivo no se lee (ejecuciones deterministas).
- Audio experimental (`T4_AUDIO=1`): `set_audio_sink` → `SDL_AudioStream` 48 kHz s16 estéreo; si la cola supera 250 ms se vacía (el audio nunca marca el reloj). El modo de presentación se fija en el entorno del proceso con `_putenv_s`/`setenv`: `SDL_setenv_unsafe` solo cambia la copia de SDL, e IronGS se quedaba en FIFO.
- Una sola compilación: `native/CMakeLists.txt` incluye el runtime (con `ps2run`), IronGS (solo bibliotecas) y SDL3 estático; `tools/build_runtime.py` genera `ps2run` y `t4native` en `build/runtime`.
- SDL3 fijado: `release-3.4.22` = `4efb4a0d95e8187a77f2574d197e6843e483c5bf` (verificado con `git ls-remote`), `deps/SDL3`, por `fetch_deps`.

### D-F5-4. Hechos medidos que fijan el diseño [V]
- **LOCAL→HOST:** 0 lecturas en todas las ejecuciones, incluida la partida completa. **SIGNAL/FINISH/LABEL:** 0 escrituras. IronGS nunca bloquea la emulación.
- **Simulación con IronGS:** idéntica a la del software en las 5 referencias (`--expect-sim`).
- **Entrada en vivo:** la ruta de teclado del host da la misma entrada que el guion (`T4_INPUT_TEST` + `live_paul_*.txt` → MATCH con `combat_paul.lock.json`).
- **Modos de vídeo:**
  - PAL60 = SetGsCrt 1/0x02/1 y 480p = 0/0x50/1.
  - Ambos piden la confirmación «Start game? Yes/No», con el cursor en No.
  - Escaneo de IronGS: 640×448 en PAL60 y 480p, 640×512 en PAL50.
- **Rendimiento:** en combate, 9,4 ms por fotograma de GS en CPU frente a ≈51 ms de EE/VU, con ≈2 200 llamadas de VU1 interpretadas por fotograma. El combate se limita por la VU1 (F7).

### D-F5-5. Referencias Vulkan: simulación exacta + estadística de color con tolerancia [V]
- **Motivo:** las imágenes de IronGS en combate no son repetibles bit a bit. Entre ejecuciones cambian de 18 a 1 112 píxeles en el suelo (y ≥ 442), hasta 56/255, con la simulación idéntica. Un hash exacto daría referencias inestables.
- **Contenido de `games/tekken4/vulkan/*.lock.json`:**
  - contadores de simulación exactos;
  - por fotograma, una cuadrícula 4×4 de medias RGB (48 bytes);
  - límite: 12/255 por celda (en réplicas, la diferencia observada es 0–1).
- **Política de datos:** no se versionan miniaturas, que serían una imagen derivada del juego. Las de 32×32 solo quedan en `build/` (ignorado).
- **Uso:** `run_diag.py --gs irongs --write-vk-lock` / `--expect-vk`. Las referencias de software no cambian ni se sustituyen.

### D-F5-6. Pendientes de F5 que pasan a otras fases
- **IronGS (en su repositorio, con pruebas):**
  - falta de repetibilidad en el suelo del combate;
  - franja negra inferior en el fotograma 1600;
  - `render_counters()` con los contadores de GPU a 0;
  - superficie no Win32 (F8).
- **F6:** audio (reverberación, saturación del mezclador, cortes), progresivo directo, J2/VS, revisión de campos en pantalla.
- **F7:** AOT de VU1 (`14A8`/`32A0`), hilos.
- **Usuario:** prueba física de teclado, mando y ventana (condición del GO).

## 13. Decisiones técnicas de la F5.1 «Espejo de Acero» (2026-12-05, cerrada: GO)

### D-F5.1-1. Determinismo de IronGS: se mide con hashes exactos [V]
- `t4native` puede hashear con SHA-256 la imagen de cada fotograma y los 4 MiB de memoria GS (`T4_HASHES`, `T4_HASH_RANGE`, `T4_HASH_VRAM=1`); `tools/hash_diverge.py` da el primer fotograma divergente.
- La memoria GS separa renderizado de presentación: la imagen con ventana sale escalada (1 280×960) y no se compara con la de sin ventana, la memoria sí.
- Sustituye a «Esperar hashes exactos de IronGS entre ejecuciones» como algo a evitar: desde IronGS `b096d2e` son exactos.

### D-F5.1-2. IN-541: escritura tras lectura de un objetivo muestreado dentro de una pasada [V]
- El interlock ordenado ordena las imágenes de almacenamiento por píxel; la lectura de textura no entra. Un lote que reescribe un objetivo muestreado antes en la misma pasada necesita una barrera.
- Barrera selectiva (solo con WAR real), no global. `COREGS_CORE2_SAMPLED_WAR=0` para A/B. Prueba `hw_core2_sampled_war`.

### D-F5.1-3. IN-542: XY de vértice fuera de int16 [V]
- La ventana GS cubre [−XYOFFSET, 4096 − XYOFFSET) px: un juego puede recortar ahí (Tekken 4: x = 2 360 px con XYOFFSET 1 728).
- `GpuVertex` sigue con 16 bits; los lotes que no caben llevan un sesgo que el shader deshace por las palabras de empuje XYOFFSET. Sin cambio de shader; los lotes que caben, bit a bit iguales. Prueba `hw_core2_vertex_range` (4 372 palabras distintas sin la corrección, 0 con ella).

### D-F5.1-4. Referencias Vulkan renovadas con evidencia, sin tocar la tolerancia [V]
- `vulkan/combat` y `vulkan/combat_paul` se reescribieron porque las antiguas contenían la franja (28–75 respecto al software); las nuevas quedan a ≤ 4 del software y su réplica da 0. Límite 12 sin cambiar. `combat_full` queda por repetir.


## 14. Decisiones técnicas de la F6 «Sincronía de Acero» (2026-12-06, cerrada: GO para F7)

### D-F6-1. Progresivo por defecto: automatización controlada del selector original [V]
- Opción 1 (configuración original del juego) no viable: el selector PAL50/PAL60/Progressive aparece en cada arranque, en el fotograma 100, antes de cualquier acceso a la tarjeta; el juego no guarda la elección.
- Opción 2 elegida: `t4native` responde al selector del juego con la secuencia de botones que elegiría el usuario (480p: `100:down 125:down 150:cross 250:left 300:cross`; PAL60: `120:down 150:cross 250:left 300:cross`; PAL50: `150:cross`). El juego llama a SetGsCrt por sí mismo; el host solo lo confirma (`video mode confirmed: SetGsCrt …` o un aviso) y entrega el mando en vivo al terminar (fotograma 306 en 480p/PAL60, 156 en PAL50). Sin SetGsCrt forzado, sin parches al ELF, sin tocar la lógica.
- No actúa con guion, ejes, sin ventana, prueba de entrada o estado cargado después del fotograma 50. `run_diag.py` fija `T4_CONFIG=none` y `T4_VIDEO_MODE=selector`: las referencias no cambian.
- Frecuencia del guest: el runtime modela `kEeClock / 60` = 60,000 Hz exactos (59,94 Hz en la consola real) y 50,000 Hz en PAL50. Medido: 59,9996 Hz (480p), 50,000 Hz (PAL50). Se documenta como modelo del runtime y no se cambia (afectaría a todos los ciclos y a las referencias).

### D-F6-2. SPU2: auditoría y parche 0004 del runtime [V]
- Auditoría (registro `PS2_TRACE_SPU2`, ruta de combate): Tekken 4 activa efectos (ATTR bit 7) en los dos núcleos con el preajuste SPACE (volúmenes vIIR 7E00, COMB 5000/B400/B000/4C00, WALL B000, APF 6000/5400, IN 8000; área 0xF6C0 bytes), envía voces a la reverberación (VMIXEL/ER) y enruta con MMIX 0x0FF0 (núcleo 0) y 0x0FFC (núcleo 1: salida del núcleo 0 solo en seco). No usa ADMA (BVOL = 0), PMON ni ruido.
- Defectos del runtime: sin reverberación (la mitad húmeda en silencio); VMIX y MMIX ignorados; núcleo 0 sumado directamente a la salida (en el hardware entra en el núcleo 1 y pasa por su MVOL); volúmenes de reverberación sin registro; desplazamiento ADPCM 13–15 sin tratar.
- Parche 0004: reverberación a media frecuencia (24 kHz) con el algoritmo documentado en psx-spx (el SPU2 hereda el del SPU), FIR de media banda de 39 coeficientes (suma 0x8000) para diezmar e interpolar; desplazamientos en palabras desde ESA, un paso por muestra de 24 kHz, envoltura en EEA; compuertas VMIX/MMIX; núcleo 0 → AVOL del núcleo 1; saturación a 16 bits del bus del núcleo antes de MVOL (orden del hardware); ADPCM 13–15 = 9. Versión de estado 8 (los estados v7 cargan con la reverberación a cero hasta que el juego la reescribe).
- Coincidencia de registros con el preajuste SPACE de psx-spx (los desplazamientos de Tekken 4 son los del preajuste en medias palabras), lo que confirma la disposición de registros y la media frecuencia.
- Sin cambio de simulación: `diag`, `combat`, `combat_paul`, `practice` y Vulkan `combat` MATCH.
- Desviaciones restantes [P]: interpolación lineal en lugar de la gaussiana de 4 puntos (falta una tabla verificada de fuente independiente), PMON/NON sin modelar (Tekken 4 no los usa), latencia de KON de hasta 32 muestras.
- Volumen: sin reducciones. La saturación pasa del final (2 772 muestras recortadas en 48 s) al bus del núcleo (157 eventos en 48 s), como en el hardware.

### D-F6-3. Audio en el host: cebado de 40 ms, sin vaciados, audio desactivado por defecto [V]
- La salida del SPU2 sigue al tiempo del guest (lotes de 32 muestras programados en ciclos del IOP); el host nunca lo usa como reloj.
- El host anterior vaciaba la cola al pasar de 250 ms (corte audible) y empezaba a sonar sin colchón: incluso a tiempo real (PAL50, 49,97 fps) daba 75 subdesbordamientos en 140 s, porque cada fotograma llega en una ráfaga antes de la espera del ritmo.
- Ahora: el dispositivo suena al tener 40 ms en cola y se pausa al vaciarse (subdesbordamiento contado); un lote que pasaría de 100 ms se descarta entero. PAL50 a tiempo real: 0 subdesbordamientos, 0 descartes, cola media 33 ms.
- En los modos de 60 Hz el guest no llega a tiempo real en este PC (menús 56–59 fps, combate ≈12–17 fps) y hay cortes: son de rendimiento (F7), no del SPU2.
- Por eso el audio sigue desactivado por defecto (`audio = 0` en `t4native.ini`); se activará cuando F7 lleve los 60 Hz a tiempo real.

### D-F6-4. Ritmo de presentación [V]
- Reloj monotónico `steady_clock` + `SDL_DelayPrecise`, con un plazo por fotograma a la frecuencia del guest (50/60 Hz del modo).
- Un fotograma tardío no genera ráfagas de recuperación: el tiempo perdido se descarta (holgura 0,5 ms). El anterior permitía ráfagas tras retrasos de menos de 3 periodos.
- Independiente del audio y del monitor. VSync opcional (`vsync = 1` → FIFO; por defecto Mailbox). Simulación, render y presentación siguen separados (observador → IronGS → presentación).
- Mediciones: PAL50, 140 s: 49,97 fps, P50 20,000, P99 20,08 ms, 1 fotograma tardío (el primero), deriva 38 ms. 480p, 312 s: P50 16,67 ms, sin ráfagas; las subidas a ≈20 ms en menús y los ≈80 ms de la demo de combate son del guest (F7).

### D-F6-5. Configuración del usuario: `t4native.ini` junto al ejecutable [V]
- Claves: `video_mode` (progressive|pal60|pal50|selector), `fullscreen`, `vsync`, `audio`, `volume` (0–100, ganancia del flujo SDL), `gamepad` (`auto` o parte del nombre del mando para el puerto 1).
- Se crea con los valores por defecto (progresivo, 4:3, ×1, audio desactivado) si falta. Las variables `T4_*` tienen prioridad; `T4_CONFIG=none` la ignora. Sin rutas absolutas en ficheros versionados.

### D-F6-6. Instrumentación para F7 [V]
- `render_counters()` devolvía 0 en GPU porque CoreGS 2.0 salía antes de copiar sus marcas de tiempo, que sí tomaba siempre. IronGS IN-543 (`f3c0d5a`) las expone: `gpu_busy_ns`, `gpu_draw_pass_ns`, `gpu_fence_wait_ns`, `gpu_submissions`. Prueba `hw_core2_gpu_time`.
- Parche 0005 del runtime: tiempo de pared por subsistema (IOP con SPU2 dentro, SPU2, microprogramas VU0 y VU1) que el host vuelca en `T4_STATS` y por fotograma en `T4_FRAMETIMES`. Nunca vuelve a la emulación.
- Exclusivo frente a inclusivo: IOP incluye SPU2; las VU van en el hilo de emulación (t4native no usa hilo de VU); EE ≈ trabajo del hilo − IOP − VU0 − VU1 − GS (CPU) − esperas. Las instrucciones VU0 en modo macro van dentro del código del EE y no se separan sin muestreo.
- VU1 «JIT» de F4 frente a «interpretada» de F5: en la compilación nativa `jit::mode()` vale siempre 0 (el JIT es solo WebAssembly/Emscripten) y no hay AOT enlazado. Las llamadas que F4 llamó JIT y las que F5 cuenta en `vu1_interpreted_calls` son las mismas llamadas del intérprete, y la comparación de F4 entre «JIT» y `PS2_VU_INTERPRET=1` comparaba el intérprete consigo mismo.

### D-F6-7. Fidelidad gráfica a ×1 [V]
- 480p a 640×448 progresivo; PAL60 640×448 y PAL50 640×512 entrelazados, sin peinado visible en los volcados; presentación 4:3 (`set_display_aspect`); sin bordes espurios. Vídeo IPU, menús con transparencias, HUD, texto y combate revisados en los tres modos.
- Referencias nuevas con hash exacto para los modos de 60 Hz: `mode_480p.lock.json`, `mode_pal60.lock.json` (software) y sus equivalentes Vulkan (diferencia 0 en la réplica). PAL50 sigue cubierto por `combat`.

## 15. Decisiones técnicas de la F7 «Vértigo de Acero» (2026-12-06, en curso)

Restricciones del mandato: sin cambiar la simulación ni la frecuencia del guest, sin frameskip, sin bajar la calidad, sin relajar tolerancias. Prioridad: VU1.

### D-F7-1. AOT de VU1: el `vurecomp` del runtime, sin generador nuevo [V]
- Auditoría: el runtime ya trae la cadena completa y nunca se había enlazado en la compilación nativa:
  - `recomp/vurecomp.cpp` traduce cada programa (entrada + código alcanzable) a C++ con extensiones vectoriales de Clang (`vector_size(16)`, sin intrínsecos x86: portable a ARM64/NEON);
  - el runtime busca el programa por la clave del contenido alcanzable (`program_key`), invalida por generación al cambiar el microcódigo (`code_changed`) y vuelve al intérprete si no hay programa;
  - los saltos dinámicos (JR/JALR) encadenan con el programa compilado del destino; `vurecomp` añade como entradas los destinos de BAL/JALR.
- Imagen desde la ISO, sin ejecutar el juego: los 18 paquetes MPG de VU1 de `.vudata` en su dirección VU, ceros en el resto, dan exactamente la imagen grabada en F4 (`ad6526bd…`). `tools/vu_aot.py` la reconstruye, escribe una entrada por cada una de las 16 de F4 (17 con D-F7-5) y ejecuta `vurecomp` dos veces: 42 programas (16 + 26 destinos de salto; 43 con la entrada `0010`), árbol determinista y fijado en `games/tekken4/vu1_aot.lock.json` (solo direcciones, claves y hashes; la imagen y el C++ nunca se versionan).
- Antes de corregir los flags (D-F7-3), el árbol era idéntico al de F4 (`7148e47c…`): la traducción reproducible de F4 no era equivalente al intérprete.
- Enlace: `native/vu1_aot.cpp` + biblioteca `t4vu1` (archivo completo) en `ps2run` y `t4native`; el registro solo se hace con `T4_VU1_AOT=1`. Sin `generated/vu1`, la compilación sigue con el intérprete.

### D-F7-2. Certificación diferencial AOT frente al intérprete (parche 0006) [V]
- `PS2_VU_CHECK=<n>` comprueba una de cada n llamadas (1 = todas). Desde los mismos registros y memoria:
  - el programa compilado se ejecuta primero y gobierna el juego (sus XGKICK llegan al GIF);
  - después, el intérprete corre la misma llamada con sus XGKICK solo registrados (no se duplican efectos externos).
- Compara todos los registros (VF por carril, ACC, VI, Q, P, I, R, MAC, STATUS, CLIP, CMSAR0, TPC), los 16 KiB de memoria de datos y cada paquete XGKICK (dirección, qwords, hash FNV-64 de los bytes). Informa del primer campo distinto con los dos valores y cuenta las divergencias por programa y campo (`[vu-check-final]`).
- Las continuaciones tras un salto dinámico siguen en el programa compilado del destino, como fuera de la comprobación: los 26 programas que solo son destinos de salto también se verifican.
- Estado de tubería: el runtime no arrastra estado de tubería entre llamadas (la tubería de flags y Q empieza y se vacía en cada programa), ni modela ciclos de VU1 hacia el EE. Por eso el estado completo al terminar cada microprograma es el de la lista anterior.
- Controles negativos: `PS2_VU_CHECK_INJECT=<campo>:<n>` corrompe el resultado compilado de la llamada n. Los 9 tipos (vf, vi, acc, q, mac, clip, tpc, mem, kick) se detectan en la llamada 3000 con su campo y sus valores. Además, una mutación real del código generado (`vaddn` → `vsubn` en `14A8`) da 705 698 divergencias, todas en `BCAD0665…/14A8 vf1.x`, desde la primera llamada afectada.
- Sin `PS2_VU_CHECK`, el comportamiento del runtime no cambia. Contadores para el host: `compiled_calls()`, `check_counts()` (`vu1_compiled_calls`, `vu1_check_*` en `T4_STATS`; columna `vu1_compiled_calls` en `T4_FRAMETIMES`).

### D-F7-3. Flags exactos en el código generado [V]
- Primera comprobación: los fotogramas de `combat` coincidían (MATCH), pero 80 927 de 2,18 M llamadas divergían, solo en MAC/STATUS al terminar el programa.
- Causa: `vurecomp` no calculaba los flags de un programa que no los lee (`any_flags` falso). El intérprete los calcula siempre que algún código de la memoria de VU1 lee flags (`scan_flags`), y STATUS acumula bits pegajosos de todas las instrucciones.
- Corrección (en el parche 0006): `vurecomp` emite esos flags protegidos por `fon = vu::flags_used(1)`, el mismo criterio del intérprete evaluado en tiempo de ejecución. Los flags leídos dentro del programa siguen como estaban.
- Resultado: 0 divergencias en 9 992 239 llamadas (todas comprobadas) en `combat`, `combat_paul`, `practice`, `mode_480p` y `mode_pal60`, con 2 198 636 continuaciones encadenadas compiladas, 0 continuaciones en el intérprete y 8 778 800 paquetes XGKICK idénticos. Las 5 referencias MATCH.

### D-F7-4. Primera medición del AOT certificado (F7.3) [V]
- Banco principal (5700X3D, RTX 4080 SUPER), t4native sin ventana, IronGS Vulkan, sin limitador; 3 ejecuciones aisladas y alternadas por configuración (`tools/perf_baseline.py`, simulación MATCH en todas).

| Combate | PAL50 intérprete | PAL50 AOT | 480p intérprete | 480p AOT |
|---|---:|---:|---:|---:|
| fps | 16,2–16,8 | 39,8–41,6 | 11,7–12,0 | 30,8–31,0 |
| Trabajo por fotograma (ms) | 59,7–61,8 | 24,1–25,2 | 83,6–85,5 | 32,2–32,5 |
| VU1 (ms) | 48,2–50,1 | 13,1–13,3 | 70,6–72,2 | 19,3–19,5 |
| GS en CPU (ms) | 9,2–9,5 | 8,5–9,3 | 11,1–11,3 | 10,8–10,9 |
| P99 (ms) | 81–98 | 35–38 | 116–125 | 48–49 |

- Cobertura: 100 % en las rutas de 2400 fotogramas, salvo 1 llamada interpretada entre 2,82 M en la ruta de 480p. Llamadas VU1 por fotograma de combate: ≈2 270 en PAL50 y ≈4 100 en 480p (Marduk en 480p frente a Kazuya en PAL50, y 60 fotogramas por segundo).
- Tiempo exclusivo por entrada (`PS2_VU_PROFILE=1`, PAL50): `32A0` 40,7 %, `14A8` 30,4 %, `2C68` 17,8 %, `1DC8` 3,9 %, `18C0` 2,8 %.
- El tiempo «VU1» incluye los XGKICK, porque PATH1 llama al GIF y al GS de forma síncrona: 5,5 s de 12,2 s, en 1,95 M paquetes. La VU1 sola son ≈6,7 s, unos 7 ms por fotograma de combate PAL50, ya por debajo del primer escalón (10 ms). La parte de PATH1 también se suma en `gs_ms` (observador), así que la tabla de F6 contaba esa parte dos veces.
- Sobrecoste de la instrumentación por entrada: no medible (41,7 fps con perfil frente a 39,8–41,6 sin él). Código generado: 42 programas, 513 KB de `.text` (en x86-64).
- Causas candidatas del coste restante (F7.4, cada una con A/B y certificación diferencial): alias de la memoria VU (`uint8_t*`) con los registros, que obliga a recargar y guardar en cada instrucción; flags calculados en casi todas las instrucciones con un bucle escalar desde D-F7-3; y la parte de PATH1 (GIF y observador de IronGS), que es de F7.5.

### D-F7-5. AOT de VU1 por defecto tras la certificación [V]
- `combat_full` (Arcade completo hasta Mode Select, IronGS Vulkan) con `PS2_VU_CHECK=1`: 24 633 699 llamadas comprobadas, 0 divergencias, 9 438 068 continuaciones encadenadas compiladas, 0 en el intérprete, 21 973 901 XGKICK idénticos; simulación MATCH y rejilla de color con diferencia 0.
- Total certificado en F7.2: 34,6 M llamadas, todas comprobadas, sin una divergencia. Además: referencias software (5) y Vulkan (7, con `combat_full`) MATCH con el AOT, y hash exacto de imagen y memoria GS por fotograma idéntico entre intérprete, AOT y AOT en 480p (0/2400).
- La ruta completa reveló una 17.ª entrada, `0010` (clave `C056DFA1…`, misma imagen): está en el lock y `vurecomp` genera 43 programas.
- `combat_full` con el GS por software no cabe en 30 min (llegó al fotograma 8000): no se usa como prueba.
- Desde aquí, `t4native` y `ps2run` registran los programas AOT por defecto; `T4_VU1_AOT=0` vuelve al intérprete, que sigue siendo la referencia y el respaldo (una entrada sin programa compilado o un microcódigo modificado van al intérprete por clave de contenido).
- `recovery_test.py` regenera el AOT desde el ELF de la ISO (`vu_aot.py`) y lo compara con el lock antes de enlazar.

### D-F7-6. F7.4: candidato A rechazado y muestreador de CPU (diagnóstico) [V]
- Candidato A (`Vu0Regs &__restrict r` en las funciones generadas, con cuerpo estático y envoltorio para no cambiar el nombre decorado de MSVC): neutro en A/B (3+3, dentro del ruido). Rechazado y revertido; no se versiona.
- Techo de los flags (solo diagnóstico, nunca certificable): sin calcular los flags no leídos, VU1 13,2 → 10,9 ms y 44 fps en PAL50. Así que los flags valían ≈2,3 ms.
- `native/sampler.cpp` (`T4_SAMPLE=<fichero>`, `T4_SAMPLE_FROM=<fotograma>`, solo Windows): cada ≈1 ms suspende el hilo de emulación, lee su puntero de instrucción y lo reanuda. Nunca influye en la emulación; sin la variable no arranca. `t4native` genera un mapa de enlazado (`build/runtime/t4native.map`) y `tools/sample_report.py` reparte las muestras por función y por área.
- Pelea PAL50 con AOT (8 982 muestras desde el fotograma 1700):
  - VU1 AOT 27,4 % (`2C68` 10,5, `32A0` 8,4, `14A8` 6,8).
  - IronGS 21,1 % (núcleo 15,2: subida de texturas `HostToLocalPageAligned` 4,0, `writeRect` 1,6, decodificación CLUT 1,6; GPU 6,0).
  - Código EE traducido 14,0 %, del que ≈5,5 % son macros VU0 (`maddbc`, `macro_flags`, `mulabc`…).
  - `ntdll` 8,9 % y el controlador 4,1 %.
  - Registros hardware 4,9 % (`hw::read32` 2,9 y `timer_read` 1,8).
  - GS del runtime 3,8 %, VIF 2,6 %, SPU2 2,4 %.

### D-F7-7. F7.4 candidato B: flags vectorizados exactos (parche 0007) [V]
- El código generado calcula MAC y STATUS a partir del resultado que sigue en su registro vectorial: `vu::vflags` prueba los cuatro carriles a la vez. Antes se usaba el bucle escalar `flags()` sobre el registro ya guardado. Los bits son los mismos por construcción.
- El intérprete conserva el `flags()` escalar, así que la comparación diferencial compara dos implementaciones distintas.
- Parche `0007-vu1-aot-vector-flags.patch`, apilado sobre 0006. `fetch_deps.apply_patches` ahora verifica la serie entera: construye el pin más todos los parches en un índice temporal y lo compara con la copia de trabajo. Aplica la serie solo sobre una copia limpia y rechaza cualquier otro cambio (comprobado con un cambio ajeno).
- Lock AOT: árbol `d48bffdb…`, 43 programas.
- Certificación con `PS2_VU_CHECK=1`:
  - 5 referencias software MATCH: 9 992 244 llamadas, 0 divergencias.
  - `combat_full` Vulkan MATCH, diferencia de color 0: 24 633 699 llamadas, 0 divergencias, 21 973 901 XGKICK idénticos.
  - 6 referencias Vulkan restantes MATCH. En `practice` la diferencia de color es 4 de 12, la misma que antes de B.
  - Control negativo propio: cambiar el `dest` de `vflags` (14 → 7) en el código generado da 143 780 divergencias, localizadas en `mac` de `2C68` y `32A0`.
- A/B, 3+3 ejecuciones, pelea sin limitador:

| | PAL50 AOT | PAL50 B | 480p AOT | 480p B |
|---|---:|---:|---:|---:|
| fps | 39,8–41,6 | 44,0–45,0 | 30,8–31,0 | 34,1–35,0 |
| Trabajo (ms) | 24,1–25,2 | 22,2–22,7 | 32,2–32,5 | 28,6–29,3 |
| VU1 (ms) | 13,1–13,3 | 11,4–11,6 | 19,3–19,5 | 16,5–16,9 |
| P99 (ms) | 35–38 | 29–33 | 48–49 | 44 |

- Integrado y activo con el AOT.
- Coste restante: 480p necesita ≈12 ms menos para 60 fps. La VU1 sola es ≈6 ms en PAL50; el resto de su tiempo es XGKICK. Siguiente, F7.5: IronGS y PATH1.

### D-F7-8. F7.5: el GS en su propio hilo (parche 0008, `T4_GS_THREAD=1`) [V]

**Auditoría con el muestreador** (pila hasta 4 marcos de `t4native` en las muestras fuera del ejecutable; temporizador de alta resolución):
- En la pelea PAL50, el 5,6 % del hilo de emulación espera una valla de la GPU dentro de IronGS: `wait_slot` ← `wait_all_drained` ← `Gpu::Reduce` ← `Readback` ← `StoreDrawnBeforeWrite`.
- Lo provoca una sola escritura por VBlank, que `COREGS_CORE2_STORE_TRACE` muestra: un bloque PSMT8 de 16×16 en `bp=15200 bw=16`, sobre un objetivo CT16 de 256×512 (`bp=15200 bw=4`) que el juego dibujó y la GPU leyó.
- Ninguna de las vías GPU de IronGS la acepta:
  - IN-512 y IN-538 (fusión por bits y por bloques) solo aceptan objetivos de 32 bits.
  - IN-539 (`COREGS_CORE2_WHOLE_BLOCK_WRITES=1`, desactivado por defecto) sí la acepta, pero es peor aquí: 40,8 frente a 42,8 fps y 1,93 frente a 1,27 s de espera de valla, porque el objetivo sigue dibujado y cada escritura posterior repite el almacenamiento en la GPU. Rechazado.
- Llevar IN-512 a CT16 sería un cambio de sombreadores de IronGS para ≈1,2 ms. Queda como candidato. No se toca IronGS.

**Decisión: el hilo de GS.**
- Todo el lado GS sale del hilo de emulación: el frontal de IronGS en CPU (≈21 %), sus esperas de GPU (≈7 %) y el GS sombra del runtime (≈5 %). Usa la cola de render que el runtime ya tiene para el anfitrión web y de ventana.
- Parche 0008 (`0008-observer-on-render-thread.patch`):
  - Con la cola activa, las escrituras privilegiadas, SetGsCrt y las VBlank llegan al observador por la cola, en orden del guest.
  - Cada VBlank lleva su fotograma: `gs::observed_frame()`, que usan los volcados y los hashes.
  - Con observador, las transferencias LOCAL→HOST esperan siempre al hilo de render; nunca salen de la caché de descargas, que podía devolver datos antiguos.
  - Las señales, FINISH y CSR ya se resolvían en el hilo de emulación (`gif::scan`), en el mismo punto del orden del guest.
  - Sin la cola no cambia nada: las 5 referencias software dan MATCH.
- Anfitrión:
  - Un hilo GS ejecuta `render_pending`.
  - `on_vblank` espera a que se hayan presentado las VBlank anteriores, así que hay como mucho un fotograma en vuelo y la latencia no crece.
  - Los cambios de tamaño de ventana se aplican en el hilo GS, y los contadores del observador están protegidos por un mutex.
  - `cpu_place.cpp` (`T4_GS_SPREAD`, activo por defecto) da a los dos hilos un procesador lógico por núcleo físico (CPU Sets de Windows, preferencia del planificador). Sin eso, 1 de cada 3 ejecuciones caía de 79 a 59 fps porque los hilos compartían núcleo SMT; con la afinidad `0x5555` del proceso, 76,7–78,4 fps en 3 de 3.

**Certificación con `T4_GS_THREAD=1`:**
- Hash exacto por fotograma de la imagen y de los 4 MiB de memoria GS, con y sin el hilo: 0 diferencias en 2 400 fotogramas de `combat` (PAL50) y otros 2 400 de `mode_480p`. Son 1 621 y 1 459 imágenes distintas: hashes reales.
- Referencias Vulkan: 7 MATCH (`combat_full` con diferencia de color 0; `practice` 4, como antes).

**Rendimiento** (pelea sin limitador, 3 ejecuciones aisladas; banco principal):

| | PAL50 sin hilo | PAL50 hilo GS | 480p sin hilo | 480p hilo GS |
|---|---:|---:|---:|---:|
| fps | 43,1–44,9 | 75,2–77,1 | 34,4–35,7 | 57,7–58,0 |
| P50 (ms) | 22,0–22,4 | 12,6–12,7 | 28,3–28,5 | 16,7–17,0 |
| P99 (ms) | 28–35 | 19–20 | 34–45 | 27,5–28 |
| VU1 (ms) | 11,4–11,9 | 5,8 | 16,0–16,6 | 8,9 |

- La VU1 baja porque sus XGKICK ya solo copian el paquete a la cola.
- Por ahora es opcional: el valor por defecto se decide en F7.6, con pruebas del ritmo, la latencia y el audio. Resuelto en D-F7-11: activo por defecto.

**Siguiente cuello en 480p con el hilo GS** (muestreo del hilo de emulación):
- VU1 AOT 45 %.
- Código EE 26 %, del que ≈13,5 % son macros VU0 (`maddbc`, `macro_flags`…). Es la evidencia nueva que pide el mandato para tocar VU0.

### D-F7-9. F7.4: macros VU0 vectorizadas, exactas pero neutras (rechazado) [V]
- Versión de cuatro carriles de `fp::add/sub/mul` y `macro_flags` (extensiones vectoriales de Clang, sin intrínsecos) para ADD/SUB/MUL/MADD/MSUB con sus formas BC y ACC. Cada rama escalar se convierte en una selección.
- En SSE2 (el objetivo base) no hay desplazamientos por carril ni `clz`. Se sustituyeron por operaciones de coma flotante exactas, que no dependen del modo de redondeo:
  - `x >> d` como `x · 2^-d` truncado.
  - La normalización como el exponente de `float(x)`, que es exacto por debajo de 2^24.
- **Exacta:** la prueba bit a bit frente a la versión escalar dio 0 fallos en 130 M comparaciones. Cubrió:
  - todos los pares de exponentes;
  - valores aleatorios sesgados a ceros, desnormales, cancelación, distancias de 24 a 26, desbordamiento e infradesbordamiento;
  - instrucciones completas con `dest`/`fd` aleatorios;
  - los 4 modos de redondeo, en SSE2 y AVX2.
- **Controles negativos:** 7 mutaciones detectadas.
- **Microbanco:** 58 → 36 ns por par MULABC+MADDBC.
- **En el juego, neutro.** 480p con el hilo GS, 2 rondas de A/B de 3+3:

| | antes | después |
|---|---|---|
| fps | 56,8–58,4 | 56,3–58,2 |
| tiempo EE (ms) | 7,4–7,6 | 7,3–7,9 |
| P50 (ms) | 17,0 | 17,0 |

- Por qué no se nota: la versión escalar aprovecha las máscaras `dest` parciales y unas ramas predecibles. La vectorial calcula siempre 4 carriles, deja de estar en línea (+640 KB) y paga una llamada con 10 registros XMM guardados (ABI Win64).
- **Rechazado y revertido;** no se versiona. No repetir sin datos nuevos, por ejemplo una distribución real de operandos y máscaras.

### D-F7-10. F7.4: flags perezosos en la VU1 AOT (parche 0009) [V]
- **Evidencia:** muestreo por instrucción de los programas VU1 más calientes (480p, hilo GS). El perfil es plano, pero el patrón que más se repite es el cálculo de MAC/STATUS:
  - escrituras de `r.mac`;
  - `andl $0xff0` y `setne/leal` de STATUS;
  - reducciones `pshufd/por/movd`.
- `fon` es cierto en Tekken (su código VU1 lee la MAC), así que se calculaba en cada instrucción.
- **Causa:** el análisis de vida de `vurecomp` cuenta las salidas como lectores. Las instrucciones cercanas a una salida quedaban «vivas» aunque ninguna instrucción del programa las leyera.
- **Cambio** (`0009-vu1-aot-lazy-flags.patch`):
  - Un segundo análisis igual al primero, pero en el que las salidas no leen: mismas reglas de anulación, con la ventana de latencia de 4 ciclos.
  - Las instrucciones cuyos MAC/STATUS no puede leer ninguna instrucción del programa llaman a `LazyFlags::add()`, que solo acumula con OR las pruebas por carril en tres vectores y guarda el último resultado. No hacen reducciones ni entran en `FlagPipe`.
  - `flush()` reconstruye el estado exacto antes de cada instrucción que lee o fija flags, del intérprete, de XGKICK y de cada salida.
  - Ese estado es: MAC del último resultado; STATUS = (STATUS anterior & 0xFF0) | bits del último | (OR de todos) << 6, la forma cerrada de los bits pegajosos.
  - DIV solo toca los bits 0x30, que todas las operaciones conservan, así que el orden no importa.
  - Los programas con lectores de STATUS (FSAND/FSEQ/FSOR/FSSET) no se cambian.
  - En los 43 programas quedan 962 cálculos perezosos y 137 inmediatos. Árbol AOT `af1bdd20…`, determinista.
- **Certificación:**
  - `tests/vu_lazy_flags_test.cpp`: 2 M secuencias aleatorias frente a `vflags` aplicado uno a uno, 0 fallos. Dos mutaciones detectadas (sin OR pegajoso, sin último resultado).
  - `PS2_VU_CHECK=1` en las 5 referencias software: MATCH, 9 993 244 llamadas, 0 divergencias.
  - Control negativo en el juego (`LazyFlags` sin el último resultado): 740 974 divergencias de MAC. La imagen sigue MATCH, así que la comprobación diferencial ve más que las referencias.
  - Referencias Vulkan con hilo GS y `PS2_VU_CHECK=1`: 7 MATCH, 34 626 944 llamadas, 0 divergencias. `combat_full` con diferencia de color 0 y 21 973 901 XGKICK idénticos; `practice` 4, como antes.
- **Rendimiento** (pelea, hilo GS, 3+3 alternadas, banco principal):

| | 480p antes | 480p después | PAL50 antes | PAL50 después |
|---|---:|---:|---:|---:|
| fps | 57,7–58,6 | 60,6–61,0 | 75,5–75,7 | 77,0–78,3 |
| P50 (ms) | 16,9–17,0 | 16,1–16,2 | 12,8 | 12,4–12,5 |
| P99 (ms) | 26,7–27,5 | 25,2–25,9 | 19,7–20,5 | 18,4–19,7 |
| VU1 (ms) | 8,8–8,9 | 7,8 | 5,9 | 5,2–5,3 |

### D-F7-11. F7.6: estabilidad, pruebas del pacer y el hilo GS por defecto [V]
**Instrumentación** (diagnóstico; nunca cambia la emulación: las ejecuciones dan simulación MATCH):
- Columna `latency_ms` en `frametimes.csv`: tiempo desde la liberación del fotograma por el pacer hasta el final del present de su VBlank, con o sin hilo GS. El observador guarda la hora de cada VBlank terminada (`last_done_ns`).
- `T4_DELAY_TEST=<fotograma>:<ms>[:gs],...` duerme en ese fotograma en el hilo de emulación o, con `:gs`, en el hilo GS. Solo cambia el tiempo de reloj.
- `native_stats.json`: `work_ms_p999/max`, `frame_ms_p999`, `latency_ms_p50/p99/max`, `delays_applied`.
- `perf_baseline.py` añade por fase:
  - percentiles del trabajo P50/P95/P99/P99,9 y el peor fotograma;
  - fotogramas por encima de 16,67/12/8/6 ms;
  - intervalos tardíos (> periodo + 1 ms) y tempranos (< periodo − 1 ms, es decir, ráfagas);
  - latencia.

**Campaña con pacer y ventana** (banco principal, 1 ejecución por configuración, pelea; «trabajo» es la emulación hasta la espera del pacer, con la espera al hilo GS incluida):

| | 480p sin hilo | 480p hilo GS | PAL50 sin hilo | PAL50 hilo GS |
|---|---:|---:|---:|---:|
| fps | 35,1 | 59,1 | 43,6 | 49,9 |
| trabajo P50 / P99 / P99,9 (ms) | 27,8 / 45,0 / 47,9 | 16,8 / 18,7 / 21,4 | 21,7 / 35,3 / 40,2 | 12,3 / 20,3 / 25,4 |
| > 16,67 / 12 / 8 / 6 ms | 501 / 501 / 501 / 501 de 501 | 355 / 500 / 501 / 501 | 681 / 701 / 701 / 701 de 701 | 61 / 583 / 701 / 701 |
| intervalos tardíos / tempranos | 501 / 0 | 20 / 0 | 604 / 0 | 7 / 0 |
| latencia P50 / P99 (ms) | 0,3 / 10,0 | 2,9 / 11,1 | 0,3 / 2,5 | 9,1 / 18,7 |
| deriva total de la ejecución (ms) | 7 420 | 220 | 2 724 | 115 |

- 480p con hilo GS queda justo en el límite: el trabajo P50 de la pelea es 16,8 ms y la media 59,1 fps. Los excesos son de menos de 1 ms, así que solo 20 intervalos pasan de periodo + 1 ms. **Todavía no son 60 estables.**
- Los objetivos de 12, 8 y 6 ms quedan lejos en la pelea, tanto en 480p como en PAL50.
- PAL50 con hilo GS sí está a tiempo real: 49,9 fps y 7 intervalos tardíos en 701.

**Pruebas del pacer** (480p y PAL50 con hilo GS; 20, 50 y 100 ms durante la pelea):
- Hilo de emulación, 480p. Intervalos alrededor de cada retraso: 41,8 → 20,8 → 16,5; 66,4 → 16,4; 117,9 → 27,1 → 16,3.
- PAL50: 33,7 → 22,1 → 19,5; 62,1 → 19,5; 112,0 → 31,1 → 19,5.
- Hilo GS, 480p: el retraso se absorbe en el fotograma siguiente (28,9; 24,7 + 61,1; 112,7) y se vuelve al periodo enseguida.
- **0 intervalos tempranos en todas las ejecuciones:** el pacer nunca recupera en ráfaga. El tiempo perdido se descarta y aparece como deriva; con los retrasos inyectados, 480p acumula 715 ms y PAL50 417 ms.
- Simulación MATCH en todas: los retrasos solo cambian el tiempo de reloj.

**Decisión: el hilo GS pasa a estar activo por defecto con IronGS.**
- `t4native.ini` tiene la nueva clave `gs_thread = 1`; `T4_GS_THREAD=0` lo desactiva.
- Gana 24 fps en la pelea 480p (35 → 59) y 6 en PAL50, donde llega a tiempo real.
- Cuesta como mucho un fotograma de latencia: P99 de 11 a 19 ms frente a 2,5–10 ms sin hilo.
- Comprobado: referencia Vulkan `mode_480p` sin variables (hilo activo) MATCH, y `combat` con `T4_GS_THREAD=0` MATCH. Las 7 referencias Vulkan ya daban MATCH con el hilo (D-F7-8, D-F7-10).
- El backend software no cambia.
- El audio con el hilo GS se certifica en F7.8.

### D-F7-12. F7.4: escrituras de carriles de la VU1 AOT como mezclas de 16 bytes (parche 0010) [V]
**Problema** (muestreador `T4_SAMPLE` en la pelea 480p con hilo GS; el hilo de emulación es el crítico, VU1 AOT 42 % y EE 28 %):
- Los puntos más calientes de `vu1_37D2B161653A6F1E` y `vu1_BCAD0665D37561A6` son cargas de 16 bytes de un registro (`movdqa 0x200(%r13)`: `r.acc`; `r.vf[23]`, `r.vf[24]`) justo después de escribir uno de sus carriles con 4 bytes.
- Una escritura de 4 bytes seguida de una lectura de 16 bytes del mismo bloque no puede reenviarse desde el búfer de escritura: la carga espera a que la escritura llegue a la caché (≈10–15 ciclos).
- Fuentes en el código generado: 79 `memcpy` de 4 bytes de las LQ/LQI/LQD parciales, 53 MOVE, 45 resultados escalares de OPMULA/OPMSUB en `r.acc`, 7 MFP y 1 MR32.

**Cambio** (`vurecomp`, parche 0010): todo destino parcial se escribe con una sola mezcla de 16 bytes, `vstore(dst, vsel(vload(dst), nuevo, máscara))`. Afecta a:
- MOVE, MR32 (rotación con `__builtin_shufflevector` del origen leído antes), MFIR, MFP, RNEXT/RGET;
- la familia LQ (una lectura de 16 bytes de la memoria VU y la mezcla) y la familia SQ (lectura-modificación-escritura del qword alineado);
- el camino escalar de la unidad superior.

Se escriben los mismos carriles con los mismos valores. Fuera de la máscara se conserva lo que había, y el código generado ya no tiene escrituras de un carril suelto.

**Certificación:**
- `PS2_VU_CHECK=1`: 5 referencias software MATCH y 7 Vulkan MATCH (`combat_full` incluida, diferencia de color 0, `practice` 4, como siempre). 44,6 M llamadas comprobadas, 0 divergencias.
- Control negativo: máscara de una LQ de `vf24` con un carril de más. Da 46 473 divergencias, todas en `vf24.z`.
- El lock `vu1_aot.lock.json` cambia; la regeneración es determinista (mismo lock tras reconstruir).

**A/B** (sin limitador, hilo GS, pelea, 3+3 intercalado, binario anterior frente al nuevo):

| | anterior | parche 0010 |
|---|---:|---:|
| 480p fps | 62,53 / 62,48 / 62,75 (62,6) | 63,38 / 66,51 / 63,18 (64,4) |
| 480p VU1 ms / trabajo ms | 7,64 / 15,98 | 7,09 / 15,55 |
| PAL50 fps | 81,34 / 82,21 / 81,09 (81,6) | 79,60 / 81,22 / 82,01 (80,9) |
| PAL50 VU1 ms / trabajo ms | 5,10 / 12,26 | 4,66 / 12,36 |

**Decisión: integrado.**
- 480p gana 1,8 fps (+2,8 %); la peor ejecución nueva supera a la mejor anterior.
- La VU1 baja un 7–9 % en las dos rutas.
- En PAL50 los fps quedan dentro del ruido: ese modo ya va de sobra a tiempo real.

### D-F7-13. F7.4: `vfix` con una comparación de coma flotante (parche 0011) [V]
**Problema.** `vfix` convierte un float de PS2 en uno del host: recorta |x| al mayor valor finito y lleva los desnormales a un cero con signo. Se aplica a cada resultado aritmético de la VU y a cada recarga de registro, entre 50 y 60 veces por programa caliente.
- El recorte era un mínimo entero, `__builtin_elementwise_min` sobre `v4i`.
- SSE2, el objetivo base, no tiene `PMINSD`, así que Clang lo emula con `pcmpgtd/pand/pandn/por`. Son los códigos más frecuentes de los programas VU1 calientes (muestreador, pelea 480p).

**Cambio** (`vu_ops.hpp`):
- `clamped = a < top ? a : top` sobre `v4f`, con `a = |x|` y `top = 0x7F7FFFFF`.
- Para patrones no negativos el orden de coma flotante coincide con el entero. Un infinito o un NaN no cumple `a < top` y da `top`, igual que el mínimo entero.
- En x86 es una sola `MINPS`, cuya definición es justo esa selección: 4 → 1722 en el binario.
- Portable: extensiones vectoriales de Clang, sin intrínsecos.
- Afecta a la VU1 AOT y al intérprete. El AOT generado no cambia (lock igual).

**Certificación:**
- `tests/vu_vfix_test.cpp`, exhaustivo: las 2^32 entradas frente a la definición entera, con MXCSR por defecto y con DAZ+FTZ, en los 4 modos de redondeo. 0 diferencias.
- Control negativo (comparación invertida, que deja pasar NaN): 16 777 214 diferencias detectadas.
- `PS2_VU_CHECK=1`: 5 referencias software MATCH y 7 Vulkan MATCH (`combat_full` incluida, diferencia de color 0, `practice` 4 como siempre). 44,6 M llamadas, 0 divergencias.

**A/B** (sin limitador, hilo GS, pelea, 3+3 intercalado, frente al binario con el parche 0010):

| | anterior | parche 0011 |
|---|---:|---:|
| 480p fps | 66,61 / 66,00 / 62,73 (65,1) | 68,01 / 65,19 / 66,98 (66,7) |
| 480p trabajo / VU1 (ms) | 15,37 / 7,00 | 14,99 / 6,79 |
| PAL50 fps | 85,59 / 80,49 / 82,00 (82,7) | 88,22 / 84,59 / 85,31 (86,0) |
| PAL50 trabajo / VU1 (ms) | 12,10 / 4,62 | 11,63 / 4,51 |

**Decisión: integrado.**
- El trabajo baja 0,4–0,5 ms por fotograma; 5 de 6 pares favorables.
- Esta ronda da más fps absolutos que la de D-F7-12 en el mismo binario. El ruido entre rondas es de ±2 fps, así que solo se comparan pares intercalados.

### D-F7-14. F7.8: audio con el hilo GS, control dinámico de velocidad y audio activo por defecto [V]
**Campaña sin el control** (con pacer y ventana, hilo GS, `T4_AUDIO=1`, referencias Vulkan):
- 480p, PAL60 y PAL50 dos veces cada uno, y `combat_full` (230 s).
- Simulación MATCH en todas, 0 lotes descartados.
- Subdesbordamientos: 480p 2 y 2; PAL60 3 y 1; PAL50 0 y 1; `combat_full` 4.

**Causa: la deriva, no un fallo del sumidero ni del SPU2.**
- Una nueva estadística (`audio_underrun_frames`) da el fotograma de cada subdesbordamiento. Varios llegan con los fotogramas a tiempo (PAL50 1551; `combat_full` 2274 y 3826).
- El número sigue a `pace_drift_ms` / 40 ms: 480p 107 ms → 2, PAL60 137 → 3, `combat_full` 206 → 4, PAL50 44 → 0.
- El pacer descarta el tiempo perdido en vez de recuperarlo en ráfaga (D-F6-4, D-F7-11). Cada fotograma tardío saca su retraso de la cola para siempre.
- Con ≈30 ms de cola media, la cola acaba vaciándose: un hueco audible de ≈40 ms mientras se vuelve a cebar.

**Cambio en el host** (`host_sdl3.cpp`; nada del runtime ni de la emulación): control dinámico de velocidad.
- Cada 100 ms de audio, la velocidad de reproducción sigue a la cola media: `1 + 0,02 % por ms` de diferencia con el objetivo de 50 ms, limitada a ±0,5 % (`SDL_SetAudioStreamFrequencyRatio`).
- Solo cambia lo deprisa que el dispositivo consume las muestras; las muestras del SPU2 son las mismas.
- `T4_AUDIO_DRC=0` vuelve a la velocidad fija de F6.
- Estadísticas nuevas: `audio_drc`, `audio_ratio_min/max/mean` y `audio_underrun_frames`.

**Campaña con el control** (las mismas 7 ejecuciones):

| | sin control | con control |
|---|---:|---:|
| subdesbordamientos (7 ejecuciones) | 13 | **0** |
| lotes descartados | 0 | 0 |
| cola media (ms) | 26–33 | 38–46 |
| velocidad media | 1 | 0,9975–0,9994 (mínimo 0,995) |
| simulación | MATCH | MATCH |

El control añade unos 12 ms de cola, es decir, de latencia del audio. La velocidad baja de media un 0,1–0,25 %, porque el guest pierde ese tiempo con el pacer.

**Decisión: el audio pasa a estar activo por defecto.** Era la condición de D-F6-3: los 60 Hz a tiempo real.
- `audio = 1` en la plantilla de `t4native.ini` y en el valor interno.
- Un `t4native.ini` ya creado conserva su valor.
- `run_diag.py` pone `T4_AUDIO=0` si no se pide otra cosa, así que las referencias y las medidas siguen en silencio y comparables. Comprobado: `combat` Vulkan MATCH sin variables, con `audio_frames` 0.

**Pendiente:**
- Escucha física del usuario con el control activo (variación de tono ≤ 0,5 %).
- Pruebas en la Ally X (F7.7).

### D-F7-15. F7.7: hardware modesto, afinidad y kit de pruebas físicas (Ally X) [V en el banco; Ally X pendiente del usuario]
**Proxies en el banco principal** (pelea 480p sin limitador, hilo GS; afinidad de proceso con `start /affinity`; una ejecución por máscara):

| núcleos | fps | trabajo P50 / P99 (ms) | GS (ms) | espera al hilo GS (ms totales) |
|---|---:|---:|---:|---:|
| 8C16T | 67,7 | 14,9 / 18,4 | 8,96 | 344 |
| 4C8T | 67,0 | 14,9 / 21,1 | 9,01 | 380 |
| 4C4T | 68,2 | 14,9 / 17,0 | 8,97 | 350 |
| 2C4T | 64,5 | 15,0 / 25,9 | 9,54 | 510 |
| 2C2T | 66,3 | 15,0 / 25,5 | 10,11 | 599 |

- El proceso usa ≈1,45 núcleos: el hilo de emulación y el hilo GS.
- Con 4 núcleos o más no cambia nada.
- Con 2 núcleos la media apenas baja, pero el P99 sube a ≈26 ms: los dos hilos calientes comparten los núcleos con el controlador y el sistema.
- La colocación de D-F7-8 (un procesador lógico por núcleo, CPU Sets) sigue siendo correcta con afinidad reducida: los conjuntos se cruzan con la máscara.
- La Ally X (Z1 Extreme, 8C16T) no queda limitada por el número de núcleos. Lo que decide es el reloj por núcleo con su TDP y la iGPU RDNA3, y eso solo se mide en el aparato.

**Kit de pruebas físicas** (`kits/ally/`, `tools/make_ally_kit.py` → `build/kit_ally.zip`, `tools/kit_report.py`):
- `medir.cmd -Iso <imagen> -Label <perfil>` ejecuta `t4native.exe` en tres rutas fijas con entrada guionizada y ventana:
  - 480p sin limitador;
  - 480p con pacer y audio;
  - PAL50 con pacer y audio.
- Guarda solo tiempos, contadores y el registro: `results_<perfil>.zip`, ≈150 KB, sin imágenes, sonido ni datos del juego. La tarjeta de memoria de cada ejecución se borra.
- El ELF se lee de la imagen del usuario (montada en solo lectura y desmontada después) y se verifica por SHA-256. El kit no incluye nada del disco.
- El kit es privado: `t4native.exe` lleva el código traducido. No se publica.
- `kit_report.py` comprueba la simulación (fotogramas y ciclos EE exactos frente a las referencias Vulkan) y resume la pelea, el ritmo y el audio.
- **Prueba de extremo a extremo en el banco:**
  - simulación MATCH en las 3 rutas;
  - 480p con pacer: 59,8 fps, 0 subdesbordamientos;
  - PAL50: 50,0 fps, 0 intervalos tardíos.
  - Se corrigió un fallo del script: los corchetes de una ruta se interpretaban como comodines; ahora usa `-LiteralPath` en todas partes.

**Pendiente (usuario):** ejecutar el kit en la Ally X con cada perfil de energía (por ejemplo 13, 17, 25 y 30 W Turbo, enchufada y con batería) y devolver los `results_*.zip`.
- Hecho en F7.7B (D-F7-16): tres perfiles con batería.

### D-F7-16. F7.7B: optimización dirigida por las mediciones de la Ally X [V en el banco; Ally X pendiente del usuario]
Informe: `reports/INFORME_F7_7B_OPTIMIZACION_ALLY_X.md`.

**Resultados de la Ally X** (kit F7.7, pelea, 3 ZIP del usuario, todos con batería al 86–93 %, pantalla a 60 Hz):

| etiqueta (del usuario) | esquema medido | 480p sin limitador | 480p con pacer y audio | PAL50 con pacer y audio |
|---|---|---:|---:|---:|
| turbo30 | Turbo | 59,88 fps | 59,75 fps, P99 17,95 ms | 50,0 fps |
| manual17 | Performance | 58,95 fps | 58,9 fps, P99 22,3 ms | 49,99 fps |
| manual13 | Silent | 53,25 fps | 51,75 fps, P99 27,3 ms | 48,65 fps |

- La etiqueta no prueba el TDP efectivo: con batería Turbo no da 30 W, y los esquemas medidos no coinciden con las etiquetas.
- 0 subdesbordamientos de audio en todas las ejecuciones.

**Causas demostradas:**
1. **Divergencias de simulación (3 de 9) por entrada en vivo.** Tras la última pulsación del guion (fotograma 1480 o 1280), el host lee el mando conectado ("XInput Controller #1"). Los recuentos de VU1 por fotograma son idénticos hasta los fotogramas 2078–2254, todos posteriores al guion. Corrección: `T4_INPUT=0` por defecto en `run_diag.py` y en el kit. Con eso, 19 de 19 ejecuciones con ventana del banco coinciden en fotogramas y ciclos EE (2400, 11955772068).
2. **480p sin limitador ≈ 60 fps en la Ally: límite de la presentación, no de la máquina.** El hilo GS espera 10–11,5 ms por fotograma en la presentación, y el hilo de emulación espera ≈8,8 ms al hilo GS. La causa es Immediate con 2 imágenes bajo el compositor (Mailbox no existe en esa superficie), con la GPU ocupada solo ≈3,6 ms. El kit nuevo añade `480p_max`, sin ventana, que mide la capacidad real.
3. **Con pacer, en el banco la espera del hilo GS está casi entera en `vkAcquireNextImageKHR` con timeout 0.** NVIDIA bloquea dentro de esa llamada hasta 14,8 ms (1514 de 1790 ms en ventana; 2515 de 2780 en pantalla completa). El reparto entre ejecuciones es bimodal (0,4–3,9 s por ejecución) según la fase entre el reloj del guest y el refresco. Ese bloqueo no se traslada a la pelea: allí la espera del hilo de emulación al hilo GS es ≈0 ms por fotograma (columna `lag_ms`). La espera de los menús cabe en el periodo.
4. **En la pelea manda el trabajo del hilo de emulación.** Banco: ≈15,0–15,9 ms de 16,7 (VU1 ≈7 ms). Ally Turbo: 15,7 ms (VU1 7,4). Ally «13 W»: 19,0 ms (VU1 8,3). El hilo GS va en paralelo con 9–12 ms (banco) y ≈15 ms (Ally); no se suman.
   - Los fotogramas tardíos de la pelea son picos del propio trabajo de emulación (≈20 ms), no esperas.

**Hipótesis descartadas:**
- Más imágenes en la cadena de intercambio (Immediate con 3): 59,0 / 56,7 / 57,2 fps de media (im3 / im2 / Mailbox, 3 rondas alternas), con una dispersión entre rondas tan grande como la diferencia. Sin beneficio demostrable.
- Pantalla completa sin bordes en el banco: sin mejora (57,1 / 58,8 frente a 58,4 / 59,8 en ventana).
- Un controlador que gira en la adquisición y roba CPU al hilo de emulación: el CPU del proceso (0,73–0,84 núcleos) no sigue a la espera de presentación.
- Contrapresión de la cola GS: `time_emulation_waited_ms_total` = 0 en todas las ejecuciones.
- Hilo de presentación (`COREGS_HW_PRESENT_THREAD=1`) como predeterminado en el banco: la espera del hilo GS baja de 0,27–2,87 a 0,02 ms por fotograma, pero los fps de la pelea no mejoran (56,8 / 58,3 / 59,1 frente a 59,9 / 58,8 / 59,1), porque el límite es el hilo de emulación. Queda desactivado y entra en el kit como A/B físico (`480p_hilo`), donde el hilo GS sí espera ≈3,7 ms por fotograma.

**Cambios:**
- IronGS (D-F7-16, IN-544): la espera del hilo GS en la presentación se desglosa por tipo de llamada (barrera, adquisición, envío, presentación) en `coregs::Stats`. Además, `COREGS_HW_PRESENT_THREAD=1` (A/B, desactivado por defecto) lleva la ruta de cola propia al hilo de presentación de TASK-174. 211 de 211 pruebas pasan.
- Host:
  - columnas por fotograma `lag_ms` (espera del hilo de emulación al hilo GS), `gs_wait_ms` (esperas de presentación del hilo GS) y `gpu_ms`;
  - `native_stats` con el desglose y la espera del hilo de presentación.
- `run_diag.py`: `T4_INPUT=0` por defecto. `perf_baseline.py --fullscreen`.
- Kit F7.7B:
  - pasadas `480p_max` (sin presentación), `480p_libre`, `480p_ritmo`, `480p_hilo` y `pal50_ritmo`, en pantalla completa por defecto (`-Ventana` para ventana) y con `-Rondas N` alternas;
  - `T4_INPUT=0`;
  - telemetría PDH con nombres ingleses (cualquier idioma de Windows; ≈14 ms por muestra, 1 Hz): reloj efectivo, uso de CPU y del proceso, 3D de la GPU, memoria de la GPU, temperatura y potencia si existen, y descarga de batería;
  - la etiqueta del usuario, separada de lo medido.
- `kit_report.py`: solo la pelea, con P99.9 y peor fotograma, las esperas de cada hilo sin sumarlas, la telemetría y salida JSON.

**Certificación en el banco** (`PS2_VU_CHECK=1`, `T4_VU1_AOT=1`, IronGS `c7f7e58`):
- Las 7 referencias Vulkan (`diag`, `mode_480p`, `mode_pal60`, `combat`, `combat_paul`, `practice`, `combat_full`) dan simulación MATCH, rejilla de color dentro del límite (diferencia mayor 0–4 de 12) y 0 divergencias en 34 626 944 llamadas VU1.
- La ruta predeterminada solo cambia en los contadores. Las referencias por software no se repiten: no tocan IronGS, y la simulación se confirma en las 7 Vulkan.
- A/B con y sin `COREGS_HW_PRESENT_THREAD`: la misma simulación en 6 de 6.
- Kit F7.7B de extremo a extremo en pantalla completa: 5 de 5 MATCH, 0 subdesbordamientos, telemetría y ZIP correctos.
- El desglose de esperas suma lo mismo que el total.
- CTest de IronGS 211/211.

**Pendiente (usuario):** el kit F7.7B en la Ally X, enchufada, con `-Rondas 3` en los perfiles de 13 W, 17 W y Turbo. Decide `480p_hilo` frente a `480p_ritmo` y mide la capacidad real (`480p_max`). Sin esos datos no hay certificación física.

### D-F7-17. F7.9: el hilo GS no recorre los datos GIF con IronGS (parche 0012, G1) [V en el banco; Ally X pendiente del usuario]
**Problema.** Con IronGS (Vulkan) como único rasterizador, el hilo GS seguía pasando cada paquete GIF por el GS de software del runtime (`gif::render` → `gs::kick`), aunque nadie lee ese estado. Las señales (SIGNAL/FINISH/LABEL) y las transferencias ya salen del escaneo del lado de emulación. Muestreo del hilo GS (`T4_SAMPLE_GS`): ≈11 % de sus muestras en ese recorrido. Con batería (ZIP 13 W) el hilo GS sube un 65 % y queda a 14,8–15,9 ms por fotograma, casi en el límite.

**Cambio.**
- Runtime (parche 0012): `gs::render_walk_needed()` devuelve verdadero solo con rasterizador de CPU, captura (`PS2_CAPTURE`), traza (`PS2_TRACE_GSSEQ`) o `PS2_GS_WALK=1`, que sirve de A/B y control negativo. Si no, `gif::render` sale tras llamar al observador.
- Host: diagnóstico nuevo.
  - `T4_SAMPLE_GS`: muestreo del hilo GS, una segunda ranura del muestreador.
  - Columna `gs_idle_ms` en `T4_FRAMETIMES` y `gs_thread_idle_ms_total` en `native_stats`. Ocupación del hilo GS = fotograma − espera; `gs_cpu_ms` solo mide las llamadas de IronGS.

**Medición** (banco, pelea 480p sin limitador; un binario, 3+3 alternas con y sin `PS2_GS_WALK=1`):
- Hilo GS ocupado: 11,11 → 9,78 ms (−12 %), rangos sin solapar.
- Emulación: −1,1 % (ruido).
- Simulación MATCH en las 6.

**Efecto secundario:** los contadores `[gs] primitives` y `[gif] path` del runtime salen a 0 con IronGS solo. Son diagnóstico y no intervienen en la simulación.

### D-F7-18. F7.9: avance exacto de los bucles de sondeo de temporizador (parche 0013, E1) [V en el banco; Ally X pendiente del usuario]
**Problema.** Instrumentación de `hw::read32` en la pelea (fotogramas 1900–2400): 34 978 569 lecturas de `T0_COUNT` (0x10000000), unas 70 000 por fotograma. Todas vienen de un solo bucle del juego, 0x00196C98: `lw v0,0(v1); nop…; sltiu v0,v0,1828; bne v0,$0,…; nop`, de 7 ciclos por vuelta. Cada vuelta cuesta una lectura lenta: `slow_ld32` → `hw::read32` → `timer_read` → `now`/`scheduled_at`. Es ≈8 % de las muestras del hilo de emulación, ≈1,3 ms por fotograma.

**Cambio** (parche 0013):
- **Traductor** (`codegen.cpp`, `timer_spin`): reconoce en una etiqueta el bloque exacto «un `lw rA, off(rB)`, NOPs, `slti`/`sltiu rC, rA, imm`, NOPs, `bne rC, $0` hacia la misma etiqueta y NOP en el hueco de retardo», con rA≠rB, rC≠rB, rA≠0 y rC≠0, fuera de ventanas y de módulos reubicables. Emite al principio de la etiqueta `hw::spin_wait_timer(c, dirección, cota, coste)`, donde coste = instrucciones del bloque + 2, el mismo cargo que la rama ya hace. En Tekken 4 hay un único sitio.
- **Runtime** (`hw.cpp`):
  - `spin_wait_timer` solo actúa si la dirección es un registro COUNT de temporizador (0x10000000/0x800/0x1000/0x1800). Si no, no hace nada y el bucle se ejecuta como siempre.
  - Calcula en forma cerrada cuántas vueltas leerían un valor bajo la cota **y** volverían sin que el presupuesto pase a negativo, es decir, sin llegar a un punto de interrupción, y solo resta esos ciclos.
  - Modela `timer_read` tal cual: valor congelado si el temporizador está parado, cuenta en min(t, evento − 1) si su evento ya venció.
  - Se abstiene si la cuenta podría dar la vuelta (0xFFFF) dentro de las lecturas, o si el temporizador está parado con un evento dentro del tramo.
  - La vuelta que sale o la que interrumpe se ejecuta traducida, igual que antes.
- El resultado es exacto: mismas lecturas, mismos valores, mismos ciclos, mismas salidas y mismas interrupciones. rA y rC los reescribe esa última vuelta.

**Verificación:**
- `tests/timer_spin_test.cpp`, diferencial: 400 000 estados aleatorios.
  - Cubre los 4 temporizadores, los 4 divisores (incluido HBLANK), temporizadores parados, cuentas cerca de 0xFFFF y eventos vencidos, dentro y fuera del tramo.
  - Cotas por encima de 0xFFFF, iguales a la primera lectura y aleatorias; costes de 1 a 400 y presupuestos de hasta 300 000 ciclos.
  - Bucle original frente a `spin_wait_timer` + bucle: 0 diferencias en salida, último valor y presupuesto final.
  - 194 060 casos con vueltas saltadas (642,9 M vueltas).
  - Control negativo (una vuelta más): detectado en 21 820/21 820.
  - Una primera versión de la prueba, que reiniciaba el origen de tiempo entre las dos pasadas, dio fallos falsos; se corrigió la prueba, no la función.
- Regeneración determinista: árbol 938b6b52…, IDÉNTICO y MATCH con `generated.lock.json`.
- A/B en el banco (G1 frente a G1+E1, 3+3 alternas, pelea 480p sin limitador): E1 gana en las 3 parejas.

  | métrica | G1 | G1+E1 | diferencia |
  |---|---:|---:|---:|
  | fps | 59,80 | 64,34 | +7,6 % |
  | trabajo medio | 17,05 ms | 15,86 ms | −7,0 % |
  | trabajo P99 | 24,2 ms | 22,2 ms | −8,3 % |
  | `rest` (EE+VIF+DMA) | 5,44 ms | 4,80 ms | −11,8 % |
  | VU1, IOP, SPU2 | | | sin cambio |

  La tercera pareja fue lenta en los dos lados (carga del sistema).
- Simulación MATCH en las 6.

**Certificación conjunta G1+E1 en el banco** (`PS2_VU_CHECK=1`, `T4_VU1_AOT=1`):
- 5 referencias por software (`combat`, `combat_paul`, `mode_480p`, `mode_pal60`, `practice`): MATCH.
- 7 referencias Vulkan (`diag`, `mode_480p`, `mode_pal60`, `combat`, `combat_paul`, `practice`, `combat_full`): simulación MATCH, rejilla de color con diferencia mayor 0–4 de 12, 0 fotogramas fuera.
- 0 divergencias en ≈34,6 M llamadas VU1 comprobadas.
- Regeneración determinista IDÉNTICA.

**Proxies de afinidad** (F7.7B frente a G1+E1, pelea 480p sin limitador, 2 ejecuciones por lado):

| máscara | F7.7B fps | G1+E1 fps | cambio |
|---|---:|---:|---:|
| 2C4T | 64,6 / 64,2 | 68,6 / 68,9 | +6,8 % |
| 4C4T | 66,9 / 67,4 | 71,6 / 73,4 | +8,0 % |

### D-F7-19. Cierre de F7: certificación física de G1+E1 en la Ally X [V]
Informe: `reports/INFORME_CERTIFICACION_FISICA_Y_CIERRE_F7.md`.

**Datos.** Kit F7.9: F7.9 y F7.7B alternados en la misma sesión.
- Turbo con batería, 3 rondas.
- 17 W con cargador, 1 ronda.
- El ZIP de 13 W con batería de F7.9 se perdió: la herramienta de auditoría lo sobrescribió con `--json`. `tools/f79_audit.py` ya rechaza salidas `.zip` y salidas que coincidan con una entrada. Para 13 W rige la medición de F7.7B.

**Resultados:**
- 20/20 pasadas con simulación MATCH y 0 subdesbordamientos.
- Sin limitador, Turbo con batería: 59,47 → 61,36 fps; resto EE+VIF+DMA −0,55 ms.
- 60 Hz, 17 W con cargador:
  - trabajo 14,92 → 14,16 ms, P99 17,26 → 15,96 ms;
  - CPU del proceso 81 → 69 %;
  - llegadas tarde del pacer 27 → 6.
- 60 Hz, Turbo con batería:
  - 57,35 → 57,03 fps, neutro dentro del ruido;
  - cola mejor (peor fotograma 120 → 33 ms);
  - mediana peor (trabajo P50 15,9 → 17,2 ms; causa no demostrada).
- PAL50 a tiempo real en todos los perfiles.

**Diagnóstico de 60 Hz con batería [V]:**
- Con presentación a pantalla completa, el reloj efectivo baja un ≈11 % frente a la pasada sin presentación.
- El hilo GS está ocupado 16,0–16,25 ms de 16,67 (`gs_idle_ms`). Las llamadas de IronGS pasan de 8,5–9,7 ms con cargador a 13,9–15,9 ms con batería. G1 no las reduce.
- [H] Estados de energía de memoria/fabric con batería; reparto de potencia CPU/iGPU.

**Decisión:**
- G1+E1: GO definitivo, activos por defecto.
- F7 CERRADA para v0.1.0. Limitación conocida: con batería, 480p a 60 Hz no es estable (Turbo ≈57, 13 W ≈52 fps). Se recomienda jugar con cargador, o usar PAL50 con batería.
- No se abre otra optimización.
- Líneas futuras, con autorización: trabajo de IronGS en el hilo GS, asignación de registros de la VU1 AOT, VIF `run`, SPU2.

---

## 16. Decisiones técnicas de la F8 «Estreno de Acero» (2026-12-07): candidata pública v0.1.0

Mandato: preparar y certificar la candidata v0.1.0 desde `23b4bf0`, con las optimizaciones de F7, Vulkan/IronGS y el límite estricto de 60 fps. Sin tocar Tekken Tag ni IronRender, sin nuevas optimizaciones y sin publicar la versión definitiva ni hacer públicos los repositorios sin autorización expresa. Informe: `reports/INFORME_OPERACION_ESTRENO_DE_ACERO_F8.md`.

### D-F8-1. Idioma del juego por la configuración del sistema (parche 0014) [V]
- Auditoría del disco: textos en 5 idiomas (inglés, francés, español, alemán, italiano). El juego los elige con `GetOsdConfigParam` (bits 16–20 del idioma; versión 2 en los bits 13–15), igual que con una consola configurada en ese idioma.
- Parche 0014 del runtime (`--osd-language n` / `Options::osd_language`): códigos en 1, fr 2, es 3, de 4, it 5. Con −1 (por defecto) la palabra no cambia, así que las referencias anteriores siguen idénticas.
- Japonés (0) y neerlandés (6) caen al inglés; portugués (7) al español. Por eso solo se ofrecen los 5 idiomas del disco.
- Host: clave `language` en `t4native.ini` o `T4_LANGUAGE`. No hay traducciones artificiales: el texto es siempre el del disco.
- Certificado visualmente en los 5 idiomas: menús, ayudas y subtítulos de Story.

### D-F8-2. Arranque progresivo determinista por el propio código del juego [V]
- El selector de vídeo es un objeto estático en `0x003716A0` con su tabla de estados en `0x00310AF8`:
  - estado 3 (`0x1EDCF8`) espera al jugador en la página 4;
  - estado 9 (`0x1EDB08`) oculta la página y llama al fijador de modo de `s+2`;
  - estado 8 (`0x1EDF40`) cierra el selector.
- El host comprueba en cada VBlank (en la línea de tiempo del EE, determinista) que la tabla tiene esas tres entradas. En el primer VBlank con `s[0] == 3` y la página 4 escribe `s+2 = 2` (480p), `s+1 = 8` y `s[0] = 9`.
- El juego hace el resto con su código original (`SetGsCrt` 0/0x50/1). No se fuerzan registros GS, no se simulan pulsaciones ni se usan temporizadores. Se elige siempre en el fotograma 56 y el selector no llega a verse.
- Si la tabla no coincide o pasan 1 200 fotogramas sin llegar al estado 3, se abandona y se registra el motivo.
- PAL60 y PAL50 quedan para diagnóstico interno (`T4_VIDEO_MODE=pal60|pal50`); el launcher no los ofrece. Imagen x1 y 4:3.
- Las ejecuciones sin ventana (`run_diag`) y con pulsaciones de guion no usan este camino: las referencias siguen intactas.

### D-F8-3. Launcher propio en C# 5/WPF sin dependencias [V]
- Arquitectura tomada del launcher de Tekken Tag Native Recomp (parte MIT); ningún código de su integración GPL. Tekken Tag no se ha modificado.
- Se compila con el `csc` de .NET Framework 4 incluido en Windows (`tools/build_launcher.py`, `/warnaserror+`). Resultado: un solo exe de ≈180 KB, sin procesos residentes ni descargas.
- Datos en `%LOCALAPPDATA%\Tekken4NativeRecomp`; con `portable.txt`, en `user\`.
  - Ajustes en JSON con escritura atómica y `.bak`, y valores por defecto en `[OnDeserializing]`.
  - `t4native.ini` se regenera antes de cada partida.
  - La tarjeta va en `cards\Card1.ps2`, con las 5 últimas copias.
  - Hasta 10 registros del motor.
- Validación de la ISO:
  - tamaño exacto;
  - estructura ISO9660 acotada;
  - `SYSTEM.CNF` (BOOT2, VER 1.00, VMODE PAL);
  - LBA, tamaño y SHA-256 del ELF;
  - SHA-256 completo la primera vez o si el fichero cambia.
- Extracción del ELF por `.part`. Si falta el ELF, se recupera sin repetir el SHA-256 completo.
- Motor lanzado con `CreateProcess`, salida a un registro y variables `T4_*`/`PS2_*`/`COREGS_*` eliminadas. Si el código de salida no es cero, se muestra el final del registro.
- Idioma de la interfaz: los 5 del disco, al instante. Sigue a Windows la primera vez y el mismo valor fija el idioma del juego.
- Teclas: se resuelven por nombre a través de la distribución del usuario (`SDL_GetKeyFromName` → `SDL_GetScancodeFromKey`); Esc y F11 están reservadas.
- Botones del mando: nombres posicionales de SDL3. Mandos: `T4_LIST_GAMEPADS`.
- `--self-test` cubre textos, ajustes, teclas y errores de la ISO; con la ISO, también preparación, recuperación e ini.

### D-F8-4. Icono propio y recursos del ejecutable [V]
- `tools/make_icon.py` dibuja con PIL formas geométricas (placa de acero y un «4» carmesí), sin fuentes, imágenes ni recursos del juego.
- `launcher/t4.ico`: 16/32/48/64/128/256, 41 422 B, SHA-256 `ecc4651a…c2e9`. Va incrustado en el launcher y en `t4native.exe` (`native/t4native.rc`, VERSIONINFO 0.1.0).
- `native/t4native.manifest` (fuente de CMake; en el RC chocaba con el manifiesto del enlazador) fija `activeCodePage` UTF-8. Así funcionan las rutas con caracteres CJK, certificadas con «utf 名前 ü».

### D-F8-5. Paquete privado de validación y CI sin datos del juego [V]
- `tools/make_package.py` genera `build/package/Tekken4NativeRecomp-v0.1.0-rc1-win64-PRIVADO{,.zip}`:
  - launcher, motor, licencias, LEEME/README y `manifest.json` con SHA-256;
  - rechaza imágenes, ELF, IRX, tarjetas, estados y capturas, y vuelve a comprobarlo dentro del zip.
  - El motor contiene código traducido: **el paquete es privado y no se distribuye**.
- `tools/repo_audit.py` revisa los ficheros versionados: sin datos del juego, salidas de build ni secretos; con líneas SPDX; parches con su SHA-256 del lock.
- `.github/workflows/ci.yml` (Windows) ejecuta la auditoría, `fetch_deps` (aplica y verifica la serie de parches) y la compilación y el autotest del launcher sin ISO. No usa el submódulo IronGS, que tiene su propia CI.

### D-F8-6. Numeración de fases
El mandato usó F8 para la candidata v0.1.0. Linux/Steam Deck (la F8 del plan original) y Android (F9 del plan) quedan como líneas candidatas sin número. El contenido de la F9 lo decide el usuario y **no está autorizada**. [P]

### D-F8-7. Audio: los golpes y efectos se cortaban; fin de las muestras sin repetición y ENDX (parche 0015) [V]
**Síntoma** (prueba física del usuario con la RC1): la música suena, pero no se oyen golpes ni efectos.

**Defecto anterior a F8, no es una regresión.** El motor de F7.9 (kit `60ee2810`) y la RC1 de F8 dan el mismo patrón de key-on. La SPU2 no cambia desde el parche 0004 (F6). El volumen del juego está en su valor por defecto: Speaker Output Stereo, BGM Volume 10, SE Volume 10.

**Causa raíz:**
1. El runtime decodifica cada bloque ADPCM un bloque por adelantado.
2. Cuando el bloque adelantado traía la marca de fin sin repetición (fin de una muestra *one-shot*), el runtime silenciaba la voz en ese momento (Release, ENVX = 0). Lo hacía antes de reproducir ese último bloque, así que la voz se apagaba sin pasar por el cambio de bloque, que es lo que pone ENDX.
3. Por tanto, ENDX nunca se ponía para un efecto terminado. Con las muestras en bucle (la música), ENDX sí se ponía.
4. El driver de sonido del IOP espera ENDX para reutilizar una voz. Sin él, cada voz se usaba una vez y quedaba perdida: 19 del núcleo 0 y 11 del núcleo 1 en la ruta Arcade.
5. Los efectos siguientes se concentraban en las 3 o 4 voces que el driver aún consideraba libres, cortándose unos a otros.

**Corrección:**
- La marca de fin de un bloque tiene efecto cuando ese bloque *se ha reproducido*, como en el hardware (psx-spx, banderas ADPCM).
- En ese momento se pone ENDX y, sin repetición, la voz pasa a Release con nivel 0.
- No se añaden sonidos ni se cambian volúmenes, mezcla ni muestras.

**Diagnósticos del parche, desactivados por defecto:**
- `PS2_SPU2_LEGACY_END=1`: comportamiento anterior en el mismo binario. Su WAV es idéntico byte a byte al de la RC1.
- `PS2_SPU2_VOICE_STATS=1`: por voz, key-ons, cortes, ENDX y energía.
- `PS2_SPU2_KEYON_LOG=1`: key-ons con hora del IOP.

**Resultados [V]:**
- Ruta Arcade completa (`combat_full`, 230 s):
  - los mismos 224 key-ons y las mismas 54 muestras pedidas;
  - efectos cortados en combate: 53/200 (26,5 %) antes, 1/200 (0,5 %) después; en menús, 1/23 en ambos casos;
  - las voces de música (núcleo 1, voces 16/17/20–23) tienen la misma energía antes y después.
- Practice con J1 atacando durante 3 minutos (≈1 030 key-ons):
  - cortes: 600 (58 %) antes, 35 (3 %) después;
  - ENDX = key-ons sin cortar en cada voz;
  - audio de efectos reproducido: 14,4 M → 30,6 M muestras.
- Equivalencia:
  - imagen idéntica en las rutas PAL50 y 480p (24/24 hashes de fotograma en `combat`, `combat_paul`, `practice` y `mode_480p`);
  - `ee_cycles` cambia de +298 a +7 010 ciclos (< 0,0001 %): el EE espera de otra forma al driver del IOP;
  - en `mode_pal60` (solo diagnóstico), un fotograma de desfase en una animación cambia desde el fotograma 1 200 las decisiones aleatorias de la CPU. La ruta es la misma (mismos menús, rival y escenario).
- Referencias renovadas: 5 de software, 6 de Vulkan y `ee_cycles` de `combat_full`. Se comprobaron con una réplica independiente (los mismos hashes en dos ejecuciones).

## F9

### D-F9-1. Bajadas de FPS en la Ally X: margen de CPU, no un defecto (F9.1) [V]

- **Datos:** campaña física de la RC2 del 8 de diciembre (Turbo con batería y con cargador), extraída por el usuario. No se usan las campañas F7.7B/F7.9 del 6 de diciembre.
- **Conclusión:** con batería la CPU baja a ≈2,67 GHz (73,9 % de rendimiento) y el trabajo por fotograma pasa de 14,1 a 16,1 ms. El presupuesto de 16,67 ms se rompe en el 31 % del combate (0,4 % con cargador). El pico de contenido 1967–1984 explica solo 36 de 466 desbordes.
- **Palancas, por tamaño:** VU1 en el hilo de emulación (≈7 ms), macros VU0 (≈15 %), hilo GS (14,5 ms con batería), espera de `Gpu::Reduce` (≈0,9 ms; simbolización pendiente).
- **Decisiones:** audio y DRC se mantienen (sin DRC hay cortes). Las campañas de 17 W y 13 W se cancelan. Se ataca primero VU1 (D-F9-2).

### D-F9-2. VU1 en su propio hilo: experimental, desactivado por defecto, GO condicionado (F9.2) [V]

- **Diseño:** el modo «hilo VU» del runtime: el EE publica VIF1 en un anillo SPSC y ejecuta VIF1 en sombra; el hilo VU ejecuta VIF1/VU1/XGKICK y reenvía todo al hilo GS en orden.
- **Parche 0016:**
  - anillo «pronto»: en Windows despierta la variable de condición en la que duerme el consumidor; antes solo despertaba al agotar la espera. Es un defecto previo que también tiene el anillo GS de la RC2; allí no se toca salvo con `T4_GS_WAKE=1`.
  - giro acotado de 20 µs antes de dormir;
  - instantánea de anillo lleno tras registrarse (lección FIX2 de Tekken Tag, consultado solo en lectura);
  - barrera cuando el EE accede directamente a la memoria de VU1;
  - `g_vu_side` sembrado completo desde la sombra del EE al arrancar y al cargar un estado;
  - parada limpia;
  - contador de A+D 0x50–0x62 en PATH1 (0 en Tekken 4);
  - diagnósticos `PS2_VU_NEG_DROP`, `PS2_VU_JITTER_US`, `PS2_VU_NO_MEM_FLUSH` y `PS2_VU_SPIN_US`.
- **Anfitrión:** `T4_VU_THREAD=1` (por defecto 0; exige el hilo GS), `T4_AUDIO_HASH=1` (diagnóstico) y estadísticas del anillo.
- **Equivalencia:**
  - 7 referencias IronGS MATCH apagado/encendido, con ciclos EE idénticos;
  - audio idéntico (FNV-1a);
  - 4 cargas cruzadas de estado idénticas;
  - estrés de 2 ms MATCH;
  - descarte de un paquete VIF1 detectado 4/4.
  - El control de `PS2_VU_NO_MEM_FLUSH` no discrimina: los accesos ocurren solo en el arranque.
- **Rendimiento (banco):**
  - hilo EE 13,89 → 6,88 ms; sale el 100 % de VU1; barreras en juego: 0; anillo sin esperas por lleno;
  - CPU +6 %;
  - con 2 núcleos físicos la latencia se triplica.
- **Regla:** si se integra, solo con ≥4 núcleos físicos y tras la prueba física con batería. El hilo GS es la nueva ruta crítica: en la Ally con batería la mejora queda acotada por él.
- **Estado:** rama `f92-tridente`. Sin integrar en `main` ni publicar. La RC2 queda intacta.

### D-F9-3. Compás: despertar del GS por eventos, pacer de una espera, mando tardío y aviso VU incondicional; experimental, GO condicionado (F9.3) [V]

- **Diagnóstico [V]:**
  - La diferencia entre sin límite y acompasado no es de potencia.
  - En Windows, `Ring::post` no notificaba al hilo GS dormido, que solo despertaba por su espera de 4 ms. La edad media del trabajo pendiente era 2,8 ms, dentro de la ruta crítica (`wait_vblanks`).
  - `SDL_DelayPrecise` duerme en rebanadas de 1 ms.
  - La causalidad se demuestra por intervención: con despertar inmediato, la latencia de presentación pasa de 2,9 a 0,5 ms con el mismo trabajo.
- **Defecto [H]:** el anillo de render pierde 15–26 despertares por cada 2 400 fotogramas con el protocolo de bandera `consumer_waiting_`; la notificación incondicional los elimina. Sin causa raíz.
  - Regla: no subir la espera del GS (`T4_GS_TIMEOUT_MS`) por encima de 4 ms.
  - Regla: el despertar por eventos notifica siempre.
- **Mismo defecto en el anillo VU [V], previo de F9.2:** 1–3 despertares perdidos cada 2 400 fotogramas, cada uno una parada de 35–50 ms (14 de 18 sesiones de Tridente, también el motor F9.2 original). No se vio en F9.2 porque cae casi siempre fuera de la ventana de combate. **Regla:** medir también la sesión completa.
- **Parche 0017** (`73b94673…`): estadísticas de despertar (`T4_RING_STATS`), `Ring::wake_mask` y `render_ring_wake_on_events()` (todos los tipos salvo `kGif`, `kWrap`, `kPath3Idle`), `Ring::notify_always` y `vu_ring_notify_always()` (`T4_VU_WAKE=1`: 0 despertares perdidos en 18 sesiones; +0,04 ms de EE por fotograma), y `PS2_RING_FORCE_NOTIFY` (diagnóstico). Sin variables = 0016.
- **Anfitrión:**
  - `T4_PACER=sdl|hr|sleep`; `hr` = un `SDL_DelayNS` hasta la hora menos un margen adaptativo (50–1500 µs) y giro con `pause`;
  - `T4_POLL_LATE`, `T4_GS_TIMEOUT_MS`, `T4_GS_SPIN_US`, `T4_GS_WAKE=2`;
  - CPU por hilo (`QueryThreadCycleTime`) y latencia mando → presentación (emparejamiento corregido: antes salía un periodo corta).
- **Descartado:**
  - despertar en todo mensaje: +1,7–2,2 ms de CPU GS;
  - sin giro: 224 despertares por fotograma;
  - espera GS de 50 ms: fotogramas de 45 ms;
  - cambiar el giro VU;
  - despertar inmediato en secuencial;
  - pacer de solo sueño: fotograma de 46 ms;
  - cambiar el modo de presentación: lección de Tekken Tag.
- **Resultado (banco, 16t y 4C/4T):**
  - latencia de presentación 3,1 → 0,9 ms;
  - mando → presentación 29,4 → 17,6 ms;
  - P99.9 ≈17,3 ms; 0 fotogramas >20 ms;
  - sesión completa: 0 fotogramas >33 ms (Tridente 7, máximo 82,7 ms);
  - −19 % de cambios de contexto; +1,0 ms de CPU por fotograma entre los tres hilos (+4 %).
  - 2 núcleos físicos: NO-GO (se mantiene secuencial).
  - 7 referencias × 4 modos MATCH, audio idéntico, controles negativos detectados.
- **Regla:** si se integra, solo con ≥4 núcleos físicos y tras la prueba física con batería (17 W, luego 13 W) que confirme menos fotogramas tardíos sin más consumo.
- **Estado:** rama `f93-compas`. Sin integrar ni publicar. RC2 y Tridente intactos; IronGS sin modificar.

### D-F10-1. Núcleo: memorias exactas de paleta en IronGS; almacenado parcial por GPU descartado; experimental, GO parcial (F10) [V]

- **Diagnóstico [V]:** en el banco, CORE2 gasta 8,3–8,6 ms por VBlank de combate; el hilo GS de la Ally a 13 W está saturado (13,57 ms de CPU, 0,39 ocioso, ≈2,8 bloqueado en Vulkan, datos provisionales). La GPU no está saturada.
- **Redundancia demostrada [V]:** la paleta CPU de cada lote indexado se decodifica y se resume (FNV-1a de 256 palabras) unas 460 veces por VBlank con pocas paletas distintas; cada carga del CLUT cambia la generación aunque traiga las mismas entradas.
- **Cambio:** IN-546 `COREGS_CLUT_DECODE_MEMO=1` (8 últimas paletas por hilo, clave = búfer CLUT entero comparado con `memcmp` + entradas, CPSM, CSA, TEXA) e IN-547 `COREGS_CORE2_PALETTE_KEY_MEMO=1` (8 últimos hashes, palabras comparadas con `memcmp`). Exactos por construcción; apagados por defecto; `COREGS_CLUT_DECODE_MEMO=neg` como control negativo.
- **Certificación:** 7 referencias MATCH con ciclos EE idénticos; 216/216 fotogramas completos idénticos (SHA-256); audio idéntico; control negativo detectado.
- **Rendimiento (banco):** CPU GS −0,3 a −0,9 ms/f en todas las topologías; tardíos menores en 16t, 4c4t y 2c2t; mixtos en 2c4t (sobresuscripción).
- **Descartado [V]:** IN-545 (almacenado parcial por GPU): una lectura por CPU por fotograma deja la sombra sin dibujar para el resto del fotograma; por GPU se repite la materialización por escritura: CORE2 8,40 → 10,01 ms. Regla: no quitar el *drain* de la sombra por GPU sin una fusión de nibbles CT16 en GPU que no repita la materialización.
- **Hilo de presentación de IronGS** sobre Núcleo: anula *acquire/present* en el banco, pero peor con 2 núcleos; queda para una medida física separada.
- **Techo:** el resto del coste del hilo GS es inherente (parseo GIF, *swizzle*, dibujo, traducción). Línea de redundancias de IronGS cerrada.
- **Sala limpia:** no se leyó código de PCSX2 ni de paraLLEl-GS.

## F11

### D-F11-1. 50p: el modo PAL 50 Hz del propio juego, mostrado progresivo por una copia exacta repetida (IN-548) [V]

- **Auditoría [V]:** el runtime fija `frame_cycles = 294 912 000 / (pal ? 50 : 60)` → 5 898 240 ciclos EE por fotograma a 50 Hz y 4 915 200 a 60 Hz (medido: referencia `combat` 5 898 245,8 de media; 480p 4 915 200 tras ≈162 fotogramas PAL50 de arranque). `g_options.pal` lo pone `SetGsCrt` modo 3 (`hw.cpp gs_set_crt`). El SPU2 avanza por ciclos a 48 kHz, sin depender del VBlank. El pacer del anfitrión usa 20 ms o 16,667 ms según el modo. El audio no es el reloj maestro.
- **Hallazgo [V]:** en PAL50 el juego dibuja la escena **completa y progresiva**, 640×448 CT32 en bp0, y en cada VBlank la copia con un único lote de *sprites* (bilineal, MODULATE rgba 130, *dither* DIMX `0x7160342560713524`) a bp6720 CT16 640×256 (campo FFMD). El entrelazado es solo esa copia final.
- **Cambio (IronGS, `COREGS_CORE2_PROGRESSIVE_CAPTURE=1`):** el lote de copia se repite 1:1 sobre una imagen privada con todas las filas de origen (y' = 0 o filas·16, v' = y'+8, *nearest*, el mismo estado: MODULATE, *dither*, CT16). La composición muestra esa captura (640×448, sin desplazamiento ni desentrelazado) solo si el búfer del circuito mostrado sigue teniendo exactamente esa copia; si no, cae a la ruta normal (contador `fallbacks`). Control negativo `=neg` (una fila desplazada).
- **No es:** descarte de fotogramas, ralentizar 60 Hz, desentrelazado, cambio de frecuencia de CPU ni de tono del audio. La simulación es la del modo PAL50 del juego, bit a bit.
- **Certificación [V]:** simulación MATCH en 7/7 referencias; oráculo píxel a píxel captura == CT16(dither(modulate(origen))): 0/860 160 diferencias; control negativo 393 416 diferencias; hash de audio idéntico PAL50 frente a 50p; cobertura sin una sola caída a la ruta normal (arranque, selector, FMV de introducción, título, *attract*, récords, combate completo 11 493 capturas en 11 500 VBlank).
- **Anfitrión:** `refresh = 50|60` (ini) / `T4_REFRESH`; con 50 elige `pal50p` en el selector del juego (crt 0x03) y activa la captura. 576p descartado: la escena nativa tiene 448 líneas.

### D-F11-2. Launcher: frecuencia y formato independientes; estados guardados por modo [V]

- Dos selectores (`Refresh` 60/50, `Aspect` 4:3/16:9) escritos en `t4native.ini` (`refresh`, `aspect`), 5 idiomas, valores desconocidos → 60 Hz y 4:3. 60 Hz + 4:3 es la referencia original.
- **Estados guardados:** el modo de vídeo forma parte del estado del juego (lo fija `SetGsCrt` al arrancar): un estado de 50 Hz no es un estado de 60 Hz y no deben mezclarse. La captura progresiva y el formato son estado del anfitrión/IronGS, no del juego. Las tarjetas de memoria son las mismas en todos los modos (mismo fichero); que una partida grabada a 50 Hz cargue bien a 60 Hz no se ha verificado [H].
- La ISO no se modifica.

### D-F11-3. 16:9 Hor+ por sondas del recompilador; ampliar el *culling* NO-GO; HUD estirado como limitación (experimental) [V]

- **Sondas:** parche 0018 de ps2-web-recomp (`set_probe_handler`); `games/tekken4/probes.txt` (`1D6268`, `2015A8`) pasa a `--probes`; el código generado llama a la sonda en esas direcciones. En 4:3 son inertes: 7/7 MATCH y 172/172 imágenes completas idénticas a Compás.
- **Proyección (`0x1D6268`):** M[0] = f13·f12, M[5] = f14·f12; f12 = 320/tan(hFOV/2) = 686,242 (hFOV ≈ 50°). Hor+ = f13 × 0,75 en el anfitrión (`panoramico.cpp`): mismo FOV vertical, horizontal más ancho. Lógica equivalente: audio idéntico a 4:3 en combat, combat_paul, practice, 480p y combat_full; los ciclos EE varían un poco (más geometría visible).
- **Culling (`0x2015A8`) NO-GO [V]:** ampliar los planos (f12 × 4/3) cambia el encuadre de la cámara del juego y el combate diverge. Queda solo como diagnóstico (`T4_WIDE_PARTS=3`). Consecuencia: en los bordes puede faltar geometría que el juego descarta por estar fuera de su 4:3.
- **Formato por imagen (corregido en la v0.1.0, `ce1985f`):** solo se ensancha la cámara del escenario (`ra 0x217804`); título, selección y VS construyen su proyección una vez por pantalla y, ensanchadas, se veían comprimidas en 4:3. Ahora conservan su proyección 4:3. El formato se fija en el hilo GS justo antes de presentar cada imagen: 16:9 si la cámara del escenario se construyó en el fotograma v−2 o v−3 (medido: la imagen del VBlank v se dibuja en v−2; la última imagen 3D puede repetirse sin reconstruir). Sin histéresis; los cambios caen en imágenes negras. Fuera del escenario, 16:9 es idéntico bit a bit a 4:3.
- **Limitación conocida:** el HUD del combate y el 2D dibujado sobre escenas 3D siguen estirados. Separarlos por la ruta GIF sería heurístico, no exacto; fuera de mandato. Por eso 16:9 es GO PARCIAL experimental.
- **Parches de la comunidad:** existen parches panorámicos de PCSX2 para Tekken 4 (otras regiones); no se consultaron ni se usaron. El trabajo sale de desensamblado propio (sala limpia).
