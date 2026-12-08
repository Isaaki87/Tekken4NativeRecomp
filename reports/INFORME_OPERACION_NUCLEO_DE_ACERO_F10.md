# INFORME — OPERACIÓN NÚCLEO DE ACERO (F10)

Fecha: 2026-12-08 · Autor: Claude (Claude Code, Opus 5.5) · Rama principal `f10-nucleo` (desde `f93-compas` `d85ec88`) · Rama IronGS `f10-nucleo` (desde `c7f7e58`)

**Veredicto: GO PARCIAL (laboratorio).** IronGS baja su coste de CPU de forma certificada y exacta (memorias de paleta IN-546 + IN-547: −0,3 a −0,9 ms de CPU del hilo GS por fotograma en el banco, −4 % a −10 %, imagen y simulación idénticas bit a bit). Mejora la cadencia donde el hilo GS manda (16 hilos, 8 hilos, 4c4t: menos fotogramas tardíos) y es neutra o mixta donde manda la sobresuscripción de núcleos (2c4t, 2c2t). La sincronización por fotograma que se sospechaba culpable (el *drain* por la sombra) se investigó a fondo y su eliminación por GPU resultó **NO-GO medido**. No hay dato físico nuevo: el efecto en la Ally X a 17 W y 13 W queda pendiente del `kit_nucleo`. No se afirma ahorro energético ni GO físico.

---

## 1. Resumen ejecutivo

| Punto | Resultado |
|---|---|
| ¿IronGS es el cuello de botella? | **En parte.** En el banco el hilo GS gasta ~8,9 ms de CPU por fotograma (Compás) y en la Ally a 13 W 13,57 ms (dato provisional): es el hilo más cargado y el que fija el techo a baja potencia. Pero su tiempo total (16,8 ms a 13 W) incluye ~2,8 ms de esperas de Vulkan/presentación y un *drain* de GPU por fotograma; no todo es cómputo de IronGS. |
| Cambio certificado | **IN-546** `COREGS_CLUT_DECODE_MEMO=1` (memoria exacta de paletas decodificadas) + **IN-547** `COREGS_CORE2_PALETTE_KEY_MEMO=1` (memoria exacta del hash de paleta). Ambos apagados por defecto. |
| Ganancia (banco, Ryzen 7 5700X3D a 3,0 GHz fijos) | CPU del hilo GS: 16t 8,99 → 8,13 ms/f (−9,6 %); 4c4t 8,93 → 8,20 (−8,2 %); 8t 9,02 → 8,50 (−5,8 %); 2c4t 8,73 → 8,40 (−3,8 %, 9 rondas, menor en las 9); 2c2t 8,49 → 8,06 (−5,1 %). Etapa `translate` de CORE2: 1,27 → 0,93 ms/VBlank. |
| Fidelidad | 7 referencias Vulkan: simulación exacta (ciclos EE idénticos), rejilla 4×4 diferencia 0, **216/216 fotogramas completos idénticos (SHA-256 de la imagen entera)** a Compás; hashes de audio idénticos; control negativo (memoria rota a propósito) **detectado** por las referencias. |
| Descartado | IN-545 (almacenado parcial por GPU para quitar el *drain* por fotograma): CORE2 8,40 → 10,01 ms/VBlank, espera 0,78 → 1,96 ms. NO-GO. Hilo de presentación de IronGS (IN-544) sobre Núcleo: anula las esperas de *acquire/present* pero es inestable a 2 núcleos; no se integra. |
| Objetivos de GS en la Ally (15/13/11/8 ms) | **No verificables sin el dispositivo.** Estimación: −0,5 a −1,3 ms de CPU GS a 13 W si la proporción del banco se mantiene; el objetivo inicial (15 ms) es plausible, el principal (13 ms) no se alcanza con esta operación sola. No se persiguen cifras artificialmente. |
| Kit | `build/kit_nucleo.zip` 7 334 509 B, sha256 `adc3b28a398f35cbe8764e2c2fd380edc245220459c93db5677b99c680c26217`; `medir.cmd -Iso … -Label nucleo_17w_bat -Rondas 4 -Nucleo` y `nucleo_13w_bat`. Probado en el banco (2 rondas, MATCH, 0 tardíos, audio limpio). |
| Protección | RC2, Tridente (`73db512`) y Compás (`d85ec88`, motor `1da6ad5d…`, kit `6a0c15f5…`) intactos. Sin fusión con `main`, sin publicación, sin `recovery_test`, sin recuperaciones de GitHub. Compilación solo en `build/f10_nucleo`. Proyecto 5,6 GB (< 15 GB). |

---

## 2. Punto de partida y protección

- Rama principal `f10-nucleo` creada desde `f93-compas` `d85ec88` (Compás final). Rama `f10-nucleo` en el submódulo `irongs/` creada desde `c7f7e58` («hw: split the GS thread's presentation wait by call; present thread A/B (IN-544)»).
- Motor experimental compilado solo en `build/f10_nucleo/bin` (`python tools/build_runtime.py --build-dir build/f10_nucleo/bin --target t4native`). El aviso «ps2run was not linked» es esperado (solo se pide el objetivo `t4native`).
- Control: en todas las campañas se ejecutó también la configuración `compas` con el motor F10 (mismo código de Compás, con los conmutadores nuevos apagados); el binario F9.3 (`compas93`) se mantuvo como control histórico disponible en `perf10.py`.
- RC2 (`build/runtime`), `build/f92_tridente`, `build/f93_compas`, `build/kit_compas.zip` no se tocaron.

## 3. Fase A — datos físicos y diagnóstico

Los ZIP originales (`results_compas_17w_bat.zip`, `results_compas_13w_bat.zip`) no están en local. Siguiendo el anexo del mandato, se usan como **provisionales** las cifras entregadas por ChatGPT; no se vuelven a pedir.

### 3.1 Descomposición del tiempo del hilo GS (Compás, provisional)

| Ally X, batería | GS tiempo | GS CPU | GS ocioso | Bloqueado (acquire/fence/present) | GPU | Fotogramas > 17,67 |
|---|---|---|---|---|---|---|
| 17 W | 16,35 | — | — | *acquire* ≈ 3,6 ms/f (9,75 s/sesión, el doble que Tridente) | 6,70 | 55 |
| 13 W | 16,80 | 13,57 | 0,39 | ≈ 2,8 ms/f (16,80 − 13,57 − 0,39) | 7,00 | 234 |

Lectura:

1. **A 13 W el hilo GS está saturado** (ocioso 0,39 ms/f): 13,57 ms de cómputo + ~2,8 ms bloqueado en Vulkan llenan los 16,67 ms del fotograma. Cualquier aumento de coste produce fotogramas tardíos; cualquier reducción da margen directo.
2. **La GPU no está saturada** (7 ms de 16,67): no hay base para tocar *shaders* (prioridad 6 del mandato).
3. **A 17 W la espera de *acquire* duplica la de Tridente**: el hilo GS llega antes a pedir la imagen de la cadena de intercambio (porque Compás lo despierta antes) y espera al compositor; es espera de presentación, no cómputo.
4. **DVFS de la APU**: el usuario vio 8 W / 44 °C, silencio, en un momento puntual; sin medición sostenida no puede atribuirse nada al DVFS. Queda como hipótesis no evaluable en el banco (frecuencia fija).

### 3.2 Clasificación de las hipótesis del anexo (tras F10)

| # | Hipótesis | Estado tras F10 |
|---|---|---|
| 1 | Procesamiento gráfico en CPU | **Confirmada y atacada.** Es el término dominante (13,57 de 16,8 ms a 13 W). Núcleo reduce el trabajo redundante de paletas. El resto (parseo GIF, *swizzle* de subidas, traducción, dibujo) es trabajo inherente por vértice y por píxel. |
| 2 | Esperas de *acquire/present* Vulkan | **Confirmada como componente (≈ 2,8–3,6 ms/f en la Ally), no resuelta.** El hilo de presentación de IronGS las anula en el banco, pero empeora a 2 núcleos (§6.3). |
| 3 | Sincronizaciones CPU–GPU / barreras | **Medida.** Un *drain* de GPU por fotograma (almacenado de la sombra antes de una escritura) cuesta 0,78 ms/f de espera en el banco. Su eliminación por GPU es más cara que la espera (§6.1). |
| 4 | DVFS de la APU | No evaluable sin dispositivo. |
| 5 | Trabajo redundante en IronGS | **Confirmada:** decodificación y hash de paletas repetidos ~460 veces por fotograma con pocas paletas distintas. Eliminado de forma exacta (IN-546, IN-547). |

## 4. Fase B — radiografía de IronGS

Banco: Compás, 480p a 60 Hz con audio y DRC, ventana, ritmo real; ventana de combate (VBlanks 1800–2400) con `COREGS_PERF=1` y muestreador del hilo GS (`T4_SAMPLE_GS`, desde el fotograma 1900).

### 4.1 Coste exclusivo por etapa de CORE2 (ms por VBlank, Compás, banco)

| Etapa | ms/VBlank | Qué es |
|---|---|---|
| `gif_parse` | 2,33–2,45 | Paquetes GIF, registros, vértices, decisión de *flush* (`FrontEnd::Kick`, `GifParser::Transfer`, `ShouldDraw`, `AppendPrimitive`) |
| `readback` | 1,1–1,3 | Lectura de la sombra (256×512 CT16) antes de escrituras: espera de GPU 0,78 + `writeRect` |
| `translate` | 1,26–1,28 | Traducción de lotes; incluía la decodificación de paleta de cada lote indexado |
| `swizzle` | 1,14 | Subidas EE → memoria local (668 KiB/VBlank, ~104 subidas) |
| `draw` | 0,90–0,92 | Grabación de comandos Vulkan de ~530 dibujos |
| `texture` | 0,59 | Caché de texturas, decodificación desde la GLM |
| `batch_own` | 0,38 | Gestión de lotes; incluía el hash de paleta por lote |
| `clut` | 0,13 | Carga del CLUT (memoria IN-485 ya existente) |
| **total** | **8,30–8,64** | |

GPU: 4,65 ms ocupada en 10,1 envíos por VBlank; espera de *fence* 0,79 ms. *Flushes* de lote por VBlank: CLUT 463,5 (dominante), textura 36,3, transferencia 12,5, alfa 9,2, primitiva 6,7. *Drains*/VBlank 1,01 (5,9 ms de GPU ociosa por *drain*).

### 4.2 Muestreo del hilo GS (Compás)

ntdll 47,9 % (esperas: anillo de render 35 %), IronGS 39 %, driver nvoglv 4,7 %, `wait_all_drained` vía `Gpu::Reduce` 4,6 %, esperas de presentación ~3 %. Funciones: `HostToLocalPageAligned` (subidas) 5,6 %, `clut::DecodeHalfwords` 4,45 %, `LocalMemory::writeRect` 3,15 %, `writeback::Translate` 2,5 %, `FrontEnd::Kick` 2 %, `GifParser::Transfer` 2 %, `ShouldDraw` 1,7 %, `PaletteRowOf` 1,5 %.

Con Núcleo, `DecodeHalfwords` desaparece de la lista; quedan subidas (7 %), `writeRect` (3,3 %, es la lectura de la sombra, no subidas) y el parseo GIF.

### 4.3 Clasificación por coste, potencial y riesgo

| Área | Coste medido | Potencial | Riesgo de regresión | Decisión |
|---|---|---|---|---|
| Paquetes GIF / registros / vértices | 2,3–2,4 ms | Bajo (trabajo inherente por vértice) | Alto (núcleo del *front end*) | No tocar en F10 |
| Estados gráficos / *flush* por CLUT | 463 *flushes*/VBlank | Medio (agrupar paletas exige segmentos de paleta, perfil de juego) | Medio-alto | Futuro (ya existe TASK-168 como opción de perfil) |
| Generación de comandos Vulkan / *batching* / *draw calls* | 0,9 ms, ~530 dibujos | Bajo-medio | Medio | No tocar |
| Barreras | Ya auditadas en Maxwell (F3, línea cerrada) | Bajo | — | Sin cambio |
| Sincronizaciones CPU–GPU (`Reduce`/`wait_all_drained`) | 1 *drain*/f, 0,78 ms espera | Medio en teoría | Alto | **Probado IN-545 → NO-GO** (§6.1) |
| Transferencias (subidas EE) | 1,14 ms | Bajo (el juego re-sube texturas; IN-450 ya detecta lo no cambiado) | Medio | No tocar |
| CLUT (decodificación + hash) | ~1 ms entre `translate` y `batch_own` | **Alto, exacto** | **Bajo** | **IN-546 + IN-547 → GO** |
| Caché de texturas / pipelines | 0,59 ms; caché de *pipelines* sin fallos en régimen | Bajo | Medio | Sin cambio |
| *Framebuffers* / memoria local GS | `writeRect` de la sombra ~0,3 ms CPU | Bajo (la ruta ya usa tablas por página; la rápida solo ~20 % más barata por byte) | Bajo | No compensa |
| *Fragment shader interlock* | GPU 4,6–5 ms/f de 16,67, no saturada | Nulo hoy | Alto | No tocar (sin evidencia de saturación) |
| Operaciones redundantes | Paletas (hecho) | — | — | Hecho |
| *Acquire/present* | Banco ~0,1 ms; Ally ≈ 3–3,6 ms/f | Medio | Medio | Hilo de presentación probado: no concluyente (§6.3) |

### 4.4 Referencias y procedencia del código

- IronGS es un *fork* de CoreGS (Apache-2.0) con regla de **sala limpia** (`irongs/IRONGS.md`): no se lee el código fuente de PCSX2, GSdx, paraLLEl-GS ni ARMSX2. En F10 **no se consultó código fuente de PCSX2 ni de paraLLEl-GS**; las referencias de arquitectura usadas fueron las públicas (documentación de Vulkan sobre sincronización y presentación, y la propia especificación CORE2 de IronGS). Todo el código nuevo es original y se publica bajo la licencia de IronGS. Nada incompatible con Apache-2.0 se incorporó.
- La técnica usada (memoización exacta por clave completa) es genérica y reutilizable para IronGS como PS2GS en PS2 Recomp Studio: no depende de Tekken 4 ni de perfiles de juego.

## 5. Fase C — cambios certificados

### 5.1 IN-546 · Memoria exacta de paletas decodificadas (`COREGS_CLUT_DECODE_MEMO=1`)

- **Problema demostrado:** el traductor decodifica la paleta CPU (256 entradas, expansión CT16/CT32 y TEXA, mínimos y máximos de alfa) en cada lote indexado; el *front end* lo repite para la traza de vértices. Tekken 4 recarga el CLUT ~460 veces por VBlank de combate; cada carga incrementa la generación del búfer aunque traiga las mismas entradas (la memoria IN-485 sirve los datos, pero la generación cambia), así que una caché por generación fallaría siempre.
- **Cambio:** `clut::DecodeHalfwords` (`irongs/src/clut/hw_clut.cpp`) guarda por hilo las 8 últimas paletas decodificadas con su clave **completa**: el búfer CLUT entero (512 medias palabras, comparadas con `memcmp`), número de entradas, CPSM, CSA y TEXA. Un acierto devuelve la misma paleta que la decodificación; no hay hash ni aproximación.
- **Control negativo:** `COREGS_CLUT_DECODE_MEMO=neg` (solo diagnóstico) deja el búfer fuera de la clave: las referencias lo detectan (§7.2).
- **Desactivación:** sin la variable (por defecto) el código es el de siempre.

### 5.2 IN-547 · Memoria exacta del hash de paleta (`COREGS_CORE2_PALETTE_KEY_MEMO=1`)

- **Problema demostrado:** `PaletteRowOf` calcula FNV-1a sobre 256 palabras (cadena de multiplicaciones en serie, ~0,4 µs) en cada lote indexado servido desde la GLM, para buscar su fila de paleta.
- **Cambio:** las 8 últimas paletas comparadas palabra a palabra (`memcmp`) devuelven el mismo hash sin recalcularlo (`core2_renderer.cpp`, `PaletteWordsHash`).
- **Efecto propio (2 rondas con `COREGS_PERF`, sobre IN-546):** `batch_own` 0,38 → 0,31 ms/VBlank en ambas rondas; CPU GS 8,58 → 8,31 ms/f.

### 5.3 Resultados A/B (Compás frente a Núcleo = IN-546 + IN-547), sesiones completas

Método: `tools/perf_baseline.py --route 480p --window --paced` (audio + DRC, 60 Hz, como se juega), configuraciones alternadas por ronda, afinidad de proceso heredada, telemetría PDH. «Combate» = fotogramas 1900–2400; «sesión completa» = los 2400 fotogramas (menús, cargas y combate).

**Ventana de combate**

| Topología (rondas) | Config | FPS | P99 | P99,9 | > 17,67 | > 20 | > 33 | GS tiempo | GS CPU | GPU |
|---|---|---|---|---|---|---|---|---|---|---|
| 16t (3, sin `PERF`) | Compás | 59,99 | 16,76 | 19,12 | 2 | 1 | 0 | 8,90 | 8,99 | 4,92 |
| | Núcleo (IN-546) | 60,00 | 16,75 | 16,82 | 0 | 0 | 0 | 8,42 | 8,13 | 5,41 |
| 8t (2) | Compás | 59,99 | 16,83 | 18,60 | 2 | 0 | 0 | 9,02 | 9,02 | 4,56 |
| | Núcleo | 59,73 | 20,00 | 24,49 | 9 | 7 | 0 | 8,80 | 8,50 | 3,85 |
| 4c4t (3) | Compás | 60,00 | 16,76 | 17,62 | 1 | 0 | 0 | 8,98 | 8,93 | 5,14 |
| | Núcleo | 60,00 | 16,77 | 17,10 | 0 | 0 | 0 | 8,48 | 8,20 | 5,25 |
| 2c4t (9) | Compás | 58,50 | 23,46 | 31,16 | 578 | 177 | 5 | 13,80 | 8,73 | 4,64 |
| | Núcleo | 58,50 | 24,26 | 32,55 | 495 | 195 | 4 | 12,86 | 8,40 | 4,52 |
| 2c2t (3) | Compás | 58,05 | 25,96 | 31,49 | 236 | 75 | 3 | 13,00 | 8,49 | 4,81 |
| | Núcleo | 58,61 | 23,48 | 30,88 | 164 | 53 | 3 | 12,05 | 8,06 | 4,84 |

(Columnas de fotogramas tardíos: suma de las rondas. P99/P99,9: media por ronda. ms/fotograma.)

**Sesión completa (menús y cargas incluidos)**

| Topología | Config | > 17,67 | > 33 | P99,9 | Máx. | VU perdidos |
|---|---|---|---|---|---|---|
| 16t | Compás / Núcleo | 471 / 463 | 0 / 0 | 21,8 / 20,1 | 25,1 / 20,8 | 0 / 0 |
| 8t | Compás / Núcleo | 313 / 326 | 0 / 0 | 20,2 / 25,8 | 29,0 / 32,0 | 0 / 0 |
| 4c4t | Compás / Núcleo | 468 / 468 | 0 / 0 | 20,1 / 20,1 | 22,0 / 22,2 | 0 / 0 |
| 2c4t (9) | Compás / Núcleo | 2091 / 2036 | 8 / 6 | 27,6 / 28,6 | 47,5 / 481,8* | 0 / 0 |
| 2c2t | Compás / Núcleo | 760 / 700 | 5 / 4 | 29,5 / 29,8 | 42,6 / 81,7 | 0 / 0 |

\* Parada del hilo anfitrión, no de IronGS (§6.4).

**Pares por ronda en 2c4t** (fotogramas de combate > 17,67 / CPU GS): Compás 62/8,85 · 103/8,63 · 93/8,66 · 47/8,70 · 67/8,73 · 45/8,78 · 76/8,75 · 34/8,73 · 45/8,73; Núcleo 36/8,21 · 38/8,42 · 25/8,33 · 89/8,49 · 96/8,47 · 28/8,35 · 113/8,60 · 42/8,43 · 20/8,28. La CPU del hilo GS baja **en las 9 rondas** (−0,13 a −0,64 ms); los fotogramas tardíos ganan en 5 y pierden en 4: en 2c4t (cuatro hilos ocupados sobre dos núcleos) manda la sobresuscripción y el ruido del planificador.

**Etapas de CORE2 con `COREGS_PERF`** (2 rondas): exclusivo total sin `readback` (que es espera): Compás 7,19 / 7,30 → Núcleo (IN-546) 6,65 / 6,69 ms/VBlank (−0,57 de media); `translate` 1,26 / 1,28 → 0,92 / 0,93.

**Lectura.** La reducción de CPU es real, constante y exacta. Se traduce en menos fotogramas tardíos cuando el hilo GS es el límite y tiene núcleo propio (16t, 4c4t; 2c2t mejora). En 8t una de las dos rondas de Núcleo tuvo una ráfaga de 7 fotogramas > 20 ms; con 2 rondas no se distingue del ruido (en 16t y 4c4t, con más rondas, Núcleo es igual o mejor). En la Ally X (8 núcleos/16 hilos, relojes bajos, GS saturado a 13 W) el caso se parece más a 16t/4c4t que a 2c4t; por eso la proyección es favorable, pero **solo el kit lo puede confirmar**.

## 6. Experimentos descartados

### 6.1 IN-545 · Almacenado parcial por GPU (quitar el *drain* por fotograma) — NO-GO medido

- **Causa raíz encontrada** (`COREGS_CORE2_STORE_TRACE=1`, ahora con el PSM del objetivo): en cada fotograma de combate (500/500) el mapa de sombras `bp=15200 bw=4 256×512 CT16` se lee de vuelta entero antes de que el juego suba texturas en su memoria (T4 128×128, T8 128×672 / 128×576 / 16×16). Las fusiones por GPU existentes (IN-512/IN-538) solo admiten objetivos de 32 bits. Con `COREGS_CORE2_WHOLE_BLOCK_WRITES=1` (IN-539) las escrituras de bloques enteros pasan a la GPU (5254 almacenados GPU, `gpu_busy` 4,65 → 3,41), pero queda un *readback* por fotograma por una escritura CT32 de 8×2 (64 bytes, un CLUT) y una T4 80×39.
- **Cambio probado:** IN-539 extendido a escrituras que llenan bytes enteros sin llenar bloques: solo los bytes escritos suben a la GLM sobre los objetivos materializados; sin sustitución 4.1 (si una escritura cubre un objetivo entero, ruta CPU). 3895 almacenados parciales por sesión.
- **Resultado (VBlanks de combate):** total CORE2 exclusivo 8,40 (Compás) / 8,79 (solo bloques enteros) / **10,01** (Núcleo parcial); espera «before write» 0,78 / 0,78 / **1,96** ms; `readback` 1,31 / 1,37 / 2,49.
- **Por qué:** un almacenado por CPU por fotograma deja la sombra «no dibujada» (la memoria la contiene) y las ~26 escrituras siguientes del fotograma ya no necesitan almacenado. El almacenado por GPU no puede hacer eso: repite materialización + parcheo de filas por cada escritura, y el *readback* que queda (la T4 80×39, con bytes de un solo nibble escrito) espera además a todo ese trabajo de GPU. El propio comentario de IN-539 ya lo anticipaba para George V. **Además, el control negativo `COREGS_CORE2_STORE_BEFORE_WRITE=0` dio imágenes idénticas en las 7 capturas**: los almacenados no cambian ningún píxel capturado; la espera es el precio de la corrección general, no un error visible.
- **Estado:** conmutador `COREGS_CORE2_PARTIAL_BLOCK_WRITES` apagado por defecto, solo A/B. La alternativa (fusión de nibbles en GPU para objetivos CT16, o mantener la sombra fuera de la GLM) requiere un *shader* nuevo y es una reescritura de la ruta de almacenado: fuera del alcance «sin reescrituras masivas injustificadas».

### 6.2 Escritura rápida de *readbacks* (`writeRect` por la ruta de subidas)

Descartado tras medir: `LocalMemory::writeRect` ya recorre tablas por página; la ruta rápida de subidas solo es ~20 % más barata por byte (7 % de muestras para 668 KiB frente a 3,3 % para 256 KiB). Ganancia esperada < 0,1 ms con riesgo en todos los formatos. No se implementó.

### 6.3 Hilo de presentación de IronGS (IN-544, `COREGS_HW_PRESENT_THREAD=1`) sobre Núcleo

| Topología | Config | FPS | > 17,67 | > 20 | P99,9 | GS CPU | *present*/*acquire* (ms/f) |
|---|---|---|---|---|---|---|---|
| 8t | Núcleo + hilo | 60,00 | 0 | 0 | 16,90 | 8,35 | 0,14 / 0,00 |
| 4c4t | Núcleo + hilo | 60,00 | 0 | 0 | 17,00 | 8,01 | 0,13 / 0,00 |
| 2c4t | Núcleo + hilo | 58,27 | 88 | 23 | 191,3* | 8,25 | 0,15 / 0,00 |
| 2c2t | Núcleo + hilo | 57,57 | 268 | 112 | 32,67 | 7,95 | 0,16 / 0,00 |

Anula las esperas de *acquire/present* del hilo GS (que en la Ally son ≈ 3–3,6 ms/f) y es la mejor fila en 8t y 4c4t, pero empeora en 2c2t (un hilo más compitiendo por dos núcleos) y en 2c4t tuvo una parada de 517 ms (\*, §6.4). **No se integra en Núcleo.** Queda como candidato para una medida física separada en la Ally (8 núcleos), no como cambio certificado.

### 6.4 Paradas aisladas del hilo anfitrión

Dos fotogramas aislados de 481,8 ms (Núcleo, 2c4t, fotograma 1049) y 517,1 ms (Núcleo + hilo de presentación, 2c4t, fotograma 2120). En ambos `work_ms` es normal (2,2 y 8,5 ms), el hilo GS estaba **ocioso** (`gs_idle` 476 y 495 ms) y el hilo VU también; el hilo de emulación/anfitrión consumió 22–36 ms de CPU fuera del trabajo del fotograma. Las memorias de paleta solo se ejecutan en el hilo GS, que estaba parado esperando trabajo, así que **no pueden causar** estas paradas. Una campaña de repetición dirigida (2c4t, 6 rondas más × 2 configuraciones) no reprodujo ninguna: 2 en 118 sesiones F10, 0 en 144 sesiones archivadas de F9.3. Se documentan como eventos del sistema no atribuidos [H] y se vigilarán en el kit (la columna `frame_ms` frente a `work_ms` las identifica).

### 6.5 Falso positivo de «despertar VU perdido»

El analizador contó 1 en Núcleo 2c2t con la regla antigua (sin `gs_idle > 20`): era un fotograma de inanición de CPU (GS ocupado 68 ms de pared para 12 ms de CPU). Con la regla refinada de F9.3 (y saltando el fotograma 0 de arranque) son **0 despertares perdidos en todas las configuraciones**.

## 7. Fase D — certificación Compás frente a Núcleo

### 7.1 Equivalencia y fidelidad gráfica

| Prueba | Modos | Resultado |
|---|---|---|
| 7 referencias Vulkan (`combat`, `combat_full`, `combat_paul`, `diag`, `mode_480p`, `mode_pal60`, `practice`) con `--expect-vk` y `--expect-sim` | secuencial, Compás, Núcleo (IN-546), secuencial + IN-546, Núcleo (IN-546 + IN-547) | **MATCH** en todos; ciclos EE idénticos (p. ej. `combat` 14 155 789 859, `combat_full` 67 829 810 777); rejilla 4×4 diferencia 0 |
| **Imagen completa** (SHA-256 de cada fotograma entero capturado, no solo la miniatura 4×4) | Núcleo y secuencial + memo frente a Compás | **216/216 idénticos** (24+46+24+6+24+24+24 por referencia) |
| Hashes de audio (`T4_AUDIO_HASH`) | secuencial, Compás, Núcleo | `combat` `891b20e4ebf1f9f8` y `mode_480p` `ef5c3dea0ece6f61` en los tres |
| Control negativo de la memoria (`COREGS_CLUT_DECODE_MEMO=neg`) | `combat`, `mode_480p`, `practice` | **Detectado:** las tres fallan (rc 1, rejilla 55–142 de diferencia, límite 12); solo 5–6 de 24 fotogramas completos idénticos |
| Control `COREGS_CORE2_STORE_BEFORE_WRITE=0` | `combat`, `mode_480p` | Imágenes idénticas: estas capturas no ejercitan el almacenado (no sirve como control negativo; dato útil para §6.1) |
| Control IN-545 parcial | `combat`, `mode_480p` | MATCH, 24/24 idénticos (correcto, pero descartado por rendimiento) |

Ficheros: `build/f10_nucleo/equiv_eq_*.json`, `equiv_eq2_*.json`, `equiv_neg2_*.json`, `equiv_ctl_*.json`, `equiv_aud_*.json` (con los SHA-256 de cada fotograma).

### 7.2 Audio y despertares

0 cortes de audio en todas las sesiones de todas las configuraciones; 0 despertares VU perdidos (regla refinada). Modo secuencial conservado (`T4_VU_THREAD=0`) y certificado con la memoria activa (`seqnu`).

### 7.3 Energía

Solo física: **no medida**. No se afirma ningún ahorro. En el banco la CPU del proceso baja con Núcleo en el kit de prueba (util 9,6–12,0 % → 8,2–9,0 %), lo que sugiere menos energía, pero no es una medida de la Ally.

## 8. Fase E — kit físico

- `build/kit_nucleo.zip` — 7 334 509 B — sha256 `adc3b28a398f35cbe8764e2c2fd380edc245220459c93db5677b99c680c26217`.
- Motor `build/f10_nucleo/bin/t4native.exe` — sha256 `c9ab57c8a83cc7b82f1dbeefe799bf75e2c05711b204a68bc894a260b6025cf1`.
- `medir.ps1 -Nucleo`: por ronda, `480p_juego_compas` (Compás final) y `480p_juego_nucleo` (Compás + `COREGS_CLUT_DECODE_MEMO=1` + `COREGS_CORE2_PALETTE_KEY_MEMO=1`), orden invertido en cada ronda (batería y temperatura no favorecen a ninguno); registros automáticos (`frametimes.csv`, `native_stats.json`, telemetría, batería). `tools/kit_report.py` conoce la ruta `480p_juego_nucleo`. LEEME con la sección F10.
- Instrucciones (Ally X, batería, primero 17 W y luego 13 W):
  `medir.cmd -Iso "D:\juegos\Tekken 4.iso" -Label nucleo_17w_bat -Rondas 4 -Nucleo`
  `medir.cmd -Iso "D:\juegos\Tekken 4.iso" -Label nucleo_13w_bat -Rondas 4 -Nucleo`
- Prueba en el banco (`build/f10_nucleo/kit_prueba_lab.txt`, 2 rondas): todas las ejecuciones `sim MATCH`, 60,0 FPS, 0 tardíos; GS Compás 8,94 / 8,86 ms/f, Núcleo 8,26 / 8,38; 0 *underruns* de audio.
- Criterio para el GO físico: en 13 W, Núcleo con menos fotogramas > 17,67 y menor tiempo GS que Compás en la mayoría de pares, sin cortes, sin paradas; en 17 W, igual o mejor. Energía: comparar la potencia media de batería por par.

## 9. Limitaciones

1. **Sin datos físicos nuevos.** Las cifras de la Ally son las provisionales del anexo; ninguna conclusión física se afirma.
2. Banco a 3,0 GHz fijos con una RTX 4080S: la GPU nunca limita; la Ally tiene GPU integrada y DVFS.
3. Las topologías por afinidad (2c4t, 2c2t…) emulan menos núcleos, no relojes bajos.
4. 8t con 2 rondas no es concluyente.
5. Las 7 referencias capturan 6–46 fotogramas cada una; la igualdad de imagen completa es exacta en esos fotogramas, no en todos los de la sesión.
6. Los objetivos de 15/13/11/8 ms de GS en la Ally no se pueden verificar en el laboratorio.

## 10. Techo técnico alcanzado en esta línea

Con Núcleo, el coste restante del hilo GS es trabajo **inherente** a la emulación exacta: parseo GIF por vértice (~2,35 ms/VBlank en el banco), *swizzle* de las texturas que el juego re-sube cada fotograma (~1,1), grabación de ~530 dibujos (~0,9), traducción (~0,93) y el almacenado de la sombra (~1,1, mitad espera). Bajar de forma importante requeriría (a) agrupar dibujos con varias paletas (segmentos de paleta, cambia la regla de un CLUT por lote: solo con perfil y certificación propia), (b) una fusión de nibbles en GPU para objetivos CT16, o (c) paralelizar el *front end*. Las tres son reescrituras de mayor riesgo que este mandato no autoriza. **La línea de redundancias de IronGS queda cerrada en F10.**

## 11. Commits, hashes y disco

| Elemento | Valor |
|---|---|
| Rama principal | `f10-nucleo`: `0f810fc` (código: submódulo, kit, `kit_report`) + commit de documentación (este informe y los cuatro documentos), solo local |
| Rama IronGS | `f10-nucleo`: `f38e201` sobre `c7f7e58`, solo local |
| Motor F10 | `c9ab57c8a83cc7b82f1dbeefe799bf75e2c05711b204a68bc894a260b6025cf1` |
| Kit | `build/kit_nucleo.zip` `adc3b28a398f35cbe8764e2c2fd380edc245220459c93db5677b99c680c26217` (7 334 509 B) |
| Referencias intactas | RC2 (`main`, `build/runtime`); Tridente `73db512`; Compás `d85ec88`, motor `1da6ad5d…`, kit `6a0c15f5…` |
| Disco | Proyecto 5,6 GB (< 15 GB); `build/f10_nucleo` 191 MB (118 sesiones archivadas en `perf/runs`, perfiles, equivalencias, motor y mapa); `build/kit_nucleo` 23 MB (kit extraído, sin resultados ni caché) + zip 7 MB |
| Conmutadores nuevos (todos apagados por defecto) | `COREGS_CLUT_DECODE_MEMO` (1 / `neg`), `COREGS_CORE2_PALETTE_KEY_MEMO`, `COREGS_CORE2_PARTIAL_BLOCK_WRITES` |

## 12. Veredicto y siguiente paso

**GO PARCIAL (laboratorio).** Núcleo reduce la CPU de IronGS de forma exacta y certificada y mejora la cadencia cuando el hilo GS es el límite; no resuelve las esperas de presentación de la Ally ni el *drain* de la sombra (este último, medido y documentado como más barato de pagar que de quitar). El GO físico depende del `kit_nucleo` a 17 W y 13 W con batería.

Siguiente operación prevista por el mandato: **ACERO PANORÁMICO**. Antes de integrarla, conviene traer los resultados del `kit_nucleo` (y, si se quiere, una medida física separada del hilo de presentación de IronGS en la Ally, por su efecto sobre el *acquire*).
