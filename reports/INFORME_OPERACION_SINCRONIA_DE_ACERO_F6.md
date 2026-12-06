# Operación Puño de Acero F6 — Operación Sincronía de Acero

Fecha: 2026-12-06. Autor: Claude (Opus 5.5), para Isaaki87. Estado: **CERRADA — GO para F7** (capa audiovisual certificada; F7, F8 y F9 no iniciadas).

Marcas: **[V]** verificado con una ejecución o medición en esta fase; **[D]** deducido del código; **[P]** pendiente.

## 1. Resumen

| Bloque | Antes | Después |
|---|---|---|
| Prueba física (F5) | pendiente | teclado, mando (DualSense en el puerto 1), imagen y F11: todo correcto según el usuario [V] |
| F6.1 modo de vídeo | el selector del juego espera al usuario en cada arranque | progresivo 480p por defecto, elegido en el propio selector del juego; PAL60, PAL50 y selector como opciones [V] |
| F6.2 audio SPU2 | sin reverberación, VMIX/MMIX ignorados, núcleo 0 fuera de la ruta del hardware, vaciado de 250 ms, 75 cortes en 140 s incluso a tiempo real | reverberación (preajuste SPACE de Tekken 4), compuertas y ruta del hardware (parche 0004); cola cebada a 40 ms: 0 cortes a tiempo real [V] |
| F6.3 ritmo | ráfagas de recuperación tras retrasos < 3 periodos | plazo por fotograma, sin recuperación, holgura 0,5 ms; PAL50 P99 20,08 ms, deriva 38 ms en 140 s [V] |
| F6.4 gráficos ×1 | `combat_full` Vulkan sin repetir | 3 modos revisados; referencias exactas nuevas para 480p y PAL60; `vulkan/combat_full` recertificada y renovada con evidencia (la antigua, anterior a IN-542, se alejaba hasta 105 del software; la nueva ≤ 5) [V] |
| F6.5 configuración | solo variables de entorno | `t4native.ini` portable junto al ejecutable [V] |
| F6.6 instrumentación | GPU = 0; sin tiempos por subsistema | IronGS IN-543 (`f3c0d5a`); parche 0005 (IOP, SPU2, VU0, VU1); VU1 «JIT» de F4 aclarado [V] |

- Simulación sin cambios: las referencias de software y Vulkan dan MATCH con los parches 0004 y 0005 [V].
- IronGS: CTest 211/211 (210 + `hw_core2_gpu_time`) [V].
- Restricciones respetadas: sin WebGPU, IronRender 0.8.0 intacto, sin FSR ni filtros ni escala > ×1, F7/F8/F9 no iniciadas.

## 2. Punto de partida y prueba física

- Base: IronGS `b096d2e`, proyecto `5e45404`, 210/210, determinismo exacto, combate 17,04 fps.
- **Prueba física del usuario (condición de F5) [V]:** con `build/jugar.cmd` (no versionado):
  - teclado: todo correcto;
  - mando: todo correcto; el registro muestra «DualSense Wireless Controller» en el puerto 1;
  - imagen y pantalla completa (F11): todo correcto.
  - Queda registrada en `docs/ESTADO_PROYECTO.md` y en `docs/RELEVO.md`.
- **CI de GitHub Actions (Windows y Linux):** no verificable desde aquí. No hay `gh`; el navegador integrado no tiene sesión en GitHub y Claude in Chrome no estaba conectado. [P] Revisar en `https://github.com/Isaaki87/IronGS/actions`.

## 3. F6.1 — Arranque directo en progresivo

**Decisión (D-F6-1):** opción 2, automatización controlada del selector original.
- La opción 1 no es viable: el selector aparece en cada arranque, en el fotograma 100, antes de cualquier acceso a la tarjeta, y el juego no guarda la elección [V].
- La opción 3 no hace falta.

**Funcionamiento:**
- `t4native` pulsa en el selector del juego lo mismo que el usuario.
- El juego llama a SetGsCrt por sí mismo; el host solo lo confirma.
- El mando pasa al usuario al terminar la secuencia: fotograma 306 en 480p y PAL60, 156 en PAL50.

**Restricciones cumplidas:**
- sin SetGsCrt forzado;
- sin parches al ELF;
- sin tocar la lógica de combate;
- PAL50 no se acelera.

| Modo | Secuencia | SetGsCrt confirmado | Frecuencia del guest medida |
|---|---|---|---|
| progresivo (defecto) | `100:down 125:down 150:cross 250:left 300:cross` | 0 / 0x50 / 1 | 59,9996 Hz (10 638 fotogramas) |
| PAL60 | `120:down 150:cross 250:left 300:cross` | 1 / 0x2 / 1 | 60,000 Hz |
| PAL50 | `150:cross` | 1 / 0x3 / 1 | 50,000 Hz (6 995 fotogramas) |
| selector | ninguna | queda esperando al usuario | — |

- **60,000 Hz frente a 59,94 Hz:** el runtime modela `kEeClock/60`, 60 Hz exactos; la consola real da 59,94 Hz. Es el modelo del runtime y no se cambia, porque afectaría a todos los ciclos y a las referencias [D].
- **Arranque, vídeos, menús y combate en progresivo [V]:**
  - ejecución con ventana de 5 min con audio: el vídeo de introducción, los menús y la demo de combate del modo atracción;
  - ruta `mode_480p` hasta el combate de Arcade.
- **Referencias exactas nuevas [V]:**
  - `games/tekken4/mode_480p.lock.json` y `mode_pal60.lock.json` (software): MATCH en réplica, 11 955 772 068 y 11 955 772 537 ciclos;
  - sus equivalentes Vulkan en `games/tekken4/vulkan/`: diferencia 0 en réplica;
  - PAL50 sigue cubierto por `combat.lock.json`.
- **Referencias antiguas intactas:** `run_diag.py` fija `T4_CONFIG=none` y `T4_VIDEO_MODE=selector`. Los guiones existentes, los estados cargados y la ejecución sin ventana no reciben la automatización.

## 4. F6.2 — Fidelidad de audio SPU2

### 4.1 Auditoría [V]

Ruta de combate con `PS2_TRACE_SPU2`, `PS2_SPU2_LEVELS` y `PS2_DUMP_AUDIO`.

| Área | Estado en el runtime `d8a0a452` | Uso en Tekken 4 |
|---|---|---|
| ADPCM (filtros 0–4, redondeo, banderas de bucle) | correcto; el desplazamiento 13–15 no se trataba como 9 | — |
| ADSR (ataque, decaimiento, sostenimiento, liberación, modo exponencial) | correcto según psx-spx | — |
| Interpolación | lineal en lugar de la gaussiana de 4 puntos | todas las voces |
| Mezcla de voces, volumen y panorama (fijo o barrido) | correcto | — |
| VMIXL/R y VMIXEL/ER (seco y húmedo por voz) | **ignorados** | seco: las 24 voces; húmedo: subconjuntos que cambian |
| MMIX (rutas de núcleo) | **ignorado**; el núcleo 0 se sumaba a la salida | 0x0FF0 en el núcleo 0; 0x0FFC en el núcleo 1 (núcleo 0 → seco del núcleo 1) |
| Reverberación (ESA/EEA, 22 direcciones, 10 volúmenes, EVOL) | **sin modelar**; los volúmenes no tenían registro | activa en los dos núcleos (ATTR bit 7), preajuste SPACE, EVOL 0x2800 |
| ADMA y audio de vídeo | modelado | no se usa (BVOL = 0); el vídeo suena por voces |
| PMON y ruido | sin modelar | no se usan (0) |
| Saturación | solo al final, tras sumar los núcleos | 2 772 muestras recortadas en 48 s |
| Frecuencia | 48 000 Hz, 768 ciclos de IOP por muestra, lotes de 32 | — |
| Búferes SDL3 | vaciado de toda la cola al pasar de 250 ms; sin cebado | — |

Los volúmenes de reverberación escritos son exactamente los del preajuste SPACE de psx-spx: vIIR 7E00, COMB 5000/B400/B000/4C00, WALL B000, APF 6000/5400, IN 8000/8000. Los desplazamientos son los del preajuste en medias palabras, en un área de 0xF6C0 bytes. Eso confirma la disposición de los registros y la media frecuencia.

### 4.2 Correcciones [V]

**Parche 0004 del runtime** (`patches/ps2-web-recomp/0004-spu2-reverb-and-mmix-routing.patch`, fijado por SHA-256 en `deps.lock.json`):
- **Reverberación:**
  - a 24 kHz, con el algoritmo documentado en psx-spx: IIR mismo lado y cruzado, 4 peines y 2 pasatodos;
  - FIR de media banda de 39 coeficientes (suma 0x8000) para diezmar y para interpolar;
  - direcciones en palabras desde ESA, que avanzan una por paso y envuelven en EEA.
- **Ruta del hardware:**
  - compuertas VMIX y MMIX;
  - la salida del núcleo 0 (tras su MVOL) entra en el núcleo 1 por AVOL, y solo el núcleo 1 llega a la salida.
- **Saturación:** a 16 bits en el bus del núcleo antes de MVOL.
- **ADPCM:** desplazamiento 13–15 = 9.
- **Estados:** versión 8. Un estado v7 carga con la reverberación a cero hasta que el juego la reescribe.

Fuentes independientes, sin código de emuladores GPL: la documentación pública psx-spx (fórmula, preajustes y tabla del FIR) y el registro de este juego.

**Host:**
- el dispositivo suena al tener 40 ms en cola y se pausa al vaciarse (subdesbordamiento contado);
- un lote que pasaría de 100 ms se descarta entero; ya no se vacía la cola;
- estadísticas `audio_queue_bytes_max/mean`, `audio_underruns` y `audio_frames_dropped`.

### 4.3 Medidas [V]

- **Combate, 48 s, antes → después:**
  - RMS por ventanas de 4 s iguales hasta que el juego activa EVOL;
  - después, +2 a +8 %: la mitad húmeda que faltaba;
  - reverberación ≈ 10 dB por debajo de las voces (RMS 1 000–1 450 frente a 3 700–4 700);
  - recortes de salida: 2 772 → 0;
  - saturación en el bus del núcleo, como en el hardware: 157 eventos en 48 s;
  - sin bajar el volumen.
- **Sin cambio de simulación:** `diag`, `combat`, `combat_paul`, `practice` y Vulkan `combat` MATCH con 0004.
- **Cortes:**

| Ejecución (con ventana, audio activo) | Guest | Subdesbordamientos | Descartes | Cola media |
|---|---|---|---|---|
| PAL50 140 s, host anterior | 49,97 fps (tiempo real) | 75 | 0 | 12 ms |
| PAL50 140 s, host F6 | 49,97 fps (tiempo real) | **0** | 0 | 33 ms |
| 480p 312 s (vídeo, menús, demo de combate), host intermedio | 34,6 fps de media | 10 930 | 0 | 9 ms |

- **Distinción:**
  - Con el guest a tiempo real no hay cortes: los defectos del SPU2 y del host están corregidos.
  - En los modos de 60 Hz este PC no alcanza el tiempo real: menús 56–59 fps, combate 12–17 fps. Esos cortes son de rendimiento (F7).
- **Decisión:** el audio sigue **desactivado por defecto** (`audio = 0`) hasta que F7 lleve los 60 Hz a tiempo real (D-F6-3).
- **Desviaciones restantes [P]:**
  - interpolación gaussiana: falta una tabla de 512 entradas verificada de una fuente independiente;
  - PMON y ruido, que el juego no usa;
  - KON cuantizado a 32 muestras.

## 5. F6.3 — Reloj, cadencia y presentación

**Auditoría:**
- El ritmo anterior ya usaba `steady_clock` y la frecuencia del guest, sin depender del audio ni del monitor.
- Permitía ráfagas de recuperación tras retrasos de menos de 3 periodos: fotogramas por encima del objetivo.

**Corrección:**
- Un plazo por fotograma; un fotograma tardío descarta el tiempo perdido (holgura 0,5 ms), sin recuperar.
- Medidas nuevas: `pace_frames_late`, `pace_lost_ms_total`, `pace_drift_ms`, `guest_hz_current_mode` y `audio_*`.
- VSync configurable: FIFO; por defecto Mailbox. Simulación, render y presentación siguen separados.

| Medida [V] | PAL50, 140 s | 480p, 312 s (vídeo + menús + demo) | 480p VSync FIFO, 52 s |
|---|---|---|---|
| fps | 49,97 | 34,6 (menús 56–59; demo ≈12) | 57,1 |
| P50 / P95 / P99 / máx (ms) | 20,000 / 20,000 / 20,08 / — | 16,78 / 83,5 / 87,5 / 105,0 | 16,67 / 20,6 / 21,9 / — |
| Fotogramas tardíos | 1 (el primero) | 4 565 (guest lento) | 690 |
| Deriva | 38 ms (ese fotograma) | = tiempo perdido por el guest | 1,9 s |
| Presentados / no mostrados | 6 993 / 7 | 10 792 / 8 | 2 998 / 2 |
| Bloqueo de presentación | 0,38 ms/fotograma | 0,30 ms/fotograma | 1,32 ms/fotograma |
| Frecuencia del guest | 50,000 Hz | 59,9996 Hz | 59,9994 Hz |

En menús y vídeo a 480p el P50 es exactamente 16,67 ms. Las subidas a ≈ 20 ms son del guest: trabajo P50 14,7 ms. No se exige 60 fps en combate (F7).

## 6. F6.4 — Fidelidad gráfica a ×1

- **Revisados en los tres modos [V]:**
  - vídeo IPU (volcán y logotipo);
  - menús con transparencias (CHOOSE YOUR FIGHTER);
  - HUD y texto;
  - combate con sombras e iluminación.
- **Resoluciones:**
  - 480p: 640×448 progresivo;
  - PAL60: 640×448 entrelazado;
  - PAL50: 640×512 entrelazado.
- **Presentación:** 4:3, sin bordes espurios ni peinado visible.
- **Conservado [V]:** IN-541, IN-542 y el determinismo exacto de F5.1. Las réplicas Vulkan de 480p y PAL60 tienen diferencia 0.
- **`combat_full` Vulkan [V]:** 11 500 fotogramas, 11 min. Se cerró sin dividirla.
  - **Simulación:** exacta (67 829 810 324 ciclos).
  - **Color frente a la referencia antigua:** 14 de 46 fotogramas fuera del límite 12. Diferencias: 31 en 1750, 104 en 4250, 82 en 11250.
  - **Diagnóstico:** igual que `combat` y `combat_paul` en F5.1. La referencia antigua es anterior a IN-542 y contiene la franja.
  - **Evidencia:** el GS por software sobre la misma ruta, 30 fotogramas comparables, del 250 al 7 500. Esa ejecución auxiliar se detuvo a los 30 min por presupuesto.

| Comparación (cuadrícula 4×4, 30 fotogramas) | Máximo | Fuera de 12 |
|---|---|---|
| referencia antigua – software | 105 | 9 |
| ejecución nueva – software | 5 | 0 |
| ejecución nueva – su réplica (46 fotogramas) | 0 | 0 |

  - **Acción:** `games/tekken4/vulkan/combat_full.lock.json` renovada con la ejecución nueva. Mismos metadatos y simulación; límite sin tocar (D-F5.1-4).
- **Tolerancias sin cambios** (límite 12).

## 7. F6.5 — Configuración del usuario

`t4native.ini` junto al ejecutable. Se crea con los valores por defecto si falta. Las variables `T4_*` tienen prioridad; `T4_CONFIG=none` la ignora.

| Clave | Valores | Defecto |
|---|---|---|
| `video_mode` | progressive, pal60, pal50, selector | progressive |
| `fullscreen` | 0/1 | 0 |
| `vsync` | 0/1 (FIFO; si no, Mailbox) | 0 |
| `audio` | 0/1 | 0 |
| `volume` | 0–100 (ganancia del flujo) | 100 |
| `gamepad` | auto o parte del nombre del mando (puerto 1) | auto |

Probado [V]:
- con `pal60, fullscreen 1, vsync 1, audio 1, volume 50, gamepad dualsense`: pantalla completa, FIFO, DualSense en el puerto 1, SetGsCrt 1/0x2/1;
- valores por defecto: 480p en ventana.

Sin rutas absolutas en ficheros versionados. Aspecto 4:3 y escala ×1, sin opción de escalado (F7).

## 8. F6.6 — Instrumentación para F7

- **GPU = 0:**
  - CoreGS 2.0 toma marcas de tiempo GPU en cada envío.
  - `render_counters()` salía antes de copiarlas, por eso valían 0.
  - Corregido en IronGS IN-543 (`f3c0d5a`): `gpu_busy_ns`, `gpu_draw_pass_ns`, `gpu_fence_wait_ns` y `gpu_submissions`.
  - Prueba `hw_core2_gpu_time`: 12 envíos con tiempo, 0,25 ms.
- **Tiempos por subsistema:**
  - Parche 0005 del runtime: tiempo de pared del IOP (con el SPU2 dentro), del SPU2 y de los microprogramas VU0 y VU1. No vuelve a la emulación.
  - `T4_STATS` da los totales (`time_*_ms_total`, `irongs_gpu_*`).
  - `T4_FRAMETIMES` da las columnas por fotograma `iop_ms, spu2_ms, vu0_micro_ms, vu1_micro_ms`.
- **Exclusivo frente a inclusivo:**
  - el IOP incluye el SPU2;
  - las VU van en el hilo de emulación, porque `t4native` no usa hilo de VU;
  - EE ≈ trabajo − IOP − VU0 − VU1 − GS (CPU) − esperas;
  - las instrucciones VU0 en modo macro van dentro del código del EE.

Medido con `T4_STATS` y `T4_FRAMETIMES` en la ruta Arcade PAL50, IronGS, 2 400 fotogramas [V]:

| ms por fotograma | Vídeo de introducción (400–800) | Combate (1950–2400) |
|---|---|---|
| Trabajo total del hilo de emulación | 8,37 | 60,14 |
| VU1 (microprogramas, intérprete) | 0,00 | **48,80** (81 %), 2 192 llamadas |
| GS en CPU (IronGS: GIF, privilegiados, VBlank, presentación) | 0,97 | 9,12 |
| IOP incluido el SPU2 | 0,78 | 0,80 |
| — de ello SPU2 (con reverberación) | 0,56 | 0,59 |
| VU0 (microprogramas) | 0,00 | 0,00 (el juego no los llama aquí) |
| EE y resto (diferencia) | ≈ 6,6 | ≈ 1,4 |
| GPU (media de toda la ruta) | — | 4,0 |
| Esperas de la CPU a vallas de GPU (ruta completa) | 1 943 ms en total | — |

El cuello de botella del combate sigue siendo la VU1 interpretada (F7), y el SPU2 cuesta un 1 %.

- **VU1 «JIT» (F4) frente a «interpretada» (F5) [D]:**
  - En la compilación nativa `jit::mode()` vale siempre 0: el JIT de VU es solo para WebAssembly/Emscripten, y no hay AOT enlazado.
  - Las llamadas que F4 llamó «JIT» y las que F5 cuenta en `vu1_interpreted_calls` son las mismas llamadas del intérprete.
  - La comparación de F4 entre «JIT» y `PS2_VU_INTERPRET=1` comparaba el intérprete consigo mismo.
  - Sin AOT ni paralelización en F6.

## 9. Certificación

| Criterio | Resultado [V] |
|---|---|
| IronGS | CTest 211/211 (210 + `hw_core2_gpu_time`); también en la recuperación |
| Referencias de software | `diag`, `combat`, `combat_paul`, `practice` MATCH con 0004; con 0004 + 0005 MATCH en la recuperación, más `mode_480p` y `mode_pal60` |
| Tres modos con hashes exactos | 480p y PAL60: referencias nuevas, réplica MATCH (SHA-256 por fotograma, ciclos exactos); PAL50: `combat` MATCH |
| Determinismo gráfico exacto | IronGS 480p ×2: 0/2 400 fotogramas divergentes en SHA-256 de imagen y de memoria GS (`T4_HASHES`, `T4_HASH_VRAM`); réplicas Vulkan con diferencia 0 (480p, PAL60, `combat_full` 46/46) |
| Simulación, ciclos y comportamiento | ciclos exactos en todas las referencias; parches 0004/0005 sin efecto en el EE (audio y medidas) |
| Referencias Vulkan | `diag`, `combat` diferencia 0; `combat_full` renovada con evidencia (§6); `mode_480p`, `mode_pal60` nuevas |
| Prueba física | registrada (§2) |
| Recuperación desde GitHub | OK (§12) |
| Almacenamiento < 15 GB | 5,00 GB (§13) |
| Datos del juego | ninguno versionado: las referencias son hashes y estadísticas 4×4 |

`combat_full` por software (11 500 fotogramas) no se repitió entero: necesita ≈ 45 min y se cortó a los 30. Su referencia no cambia y el EE no cambió (los mismos ciclos en todas las demás).

## 10. Rendimiento

Ryzen 7 5700X3D, RTX 4080 SUPER, `perf_baseline.py --window`, ruta Arcade PAL50, 2 400 fotogramas, simulación MATCH [V]:

| Ejecución | Combate fps | P50 ms | P99 ms | GS CPU ms/fot. | Menús fps | Vídeo fps | GPU media |
|---|---|---|---|---|---|---|---|
| F5.1 (corrección, 2 ejecuciones) | 17,04 | 58,49–58,53 | 72,7–74,2 | 9,27–9,30 | 118–120 | — | 24–25 % |
| F6 | 16,74 | 59,58 | 73,60 | 9,11 | 116,9 | 92,6 | 24,9 % |

- **Combate:** −1,8 %, P50 +1,1 ms. Coincide con el coste del SPU2 con reverberación (0,59 ms/fotograma) más las marcas de tiempo.
- **GS en CPU:** igual.
- **Lectura:** F6 busca fidelidad, no rendimiento. El coste es pequeño y medido, y no se compensa.
- **Memoria:** pico privado 1 889 MiB.

## 11. Commits y publicación

- **IronGS `f3c0d5a`** «core2: report GPU time in render_counters (IN-543)»: prueba de regresión incluida. Publicado en `main` (`git ls-remote` verificado).
- **Proyecto `a76293d`** «F6: progressive by default, SPU2 reverb, pacer, user config, F7 instrumentation»:
  - submódulo IronGS en `f3c0d5a`;
  - parches 0004 y 0005 fijados por SHA-256 en `deps.lock.json`;
  - `native/`, `tools/run_diag.py` y `tools/recovery_test.py`;
  - referencias nuevas y renovada.
  - Publicado en `main` (`git ls-remote` verificado).
- **Documentación de cierre:** este informe y los 4 documentos de continuidad, en el commit siguiente, también publicado.
- Autoría Isaaki87, con coautoría de Claude.

## 12. Recuperación desde GitHub

`tools/recovery_test.py` desde `https://github.com/Isaaki87/Tekken4NativeRecomp.git`, en un directorio temporal limpio. OK en 13,2 min [V]:

- **Revisiones:** `a76293d` con IronGS `f3c0d5a`.
- **Parches:** 0001–0005 aplicados por `fetch_deps` y verificados después.
- **Traducción:** 77 ficheros, árbol `2d115344…`, IDÉNTICO ×2 y MATCH.
- **IronGS:** 211/211; SPIR-V idéntico (38 módulos, `a45610fa…`).
- **Referencias de software MATCH:** `diag`, `combat`, `combat_paul`, `practice`, `mode_480p`, `mode_pal60`.
- **Referencias Vulkan:** `diag` y `combat` con diferencia 0.
- **Rutas:** 0 referencias a la ruta local en ficheros versionados.
- **Tamaño del clon:** 404 MB, borrado al terminar.

## 13. Almacenamiento

- **Proyecto:** 4 999 825 459 B (5,00 GB) frente a 4 997 MB al cierre de F5.1 (+2,8 MB: parches, referencias, código). Límite 15 GB.
- **Temporales propios borrados [V]:**
  - `build/f6` (1,6 MB);
  - `build/diag/f6_*` (34 MB, incluidos 29 MB de fotogramas de software);
  - volcados PNG de revisión (73 MB);
  - WAV y registros del SPU2 en el área temporal de la sesión.
- **Pico de temporales:** ≈ 110 MB.
- **No versionado** (sin datos del juego): `build/jugar.cmd` (prueba física) y `t4native.ini`, que se crea al ejecutar.

## 14. Problemas pendientes

- CI de Actions de IronGS (`b096d2e` y `f3c0d5a`) sin revisar desde aquí [P].
- Audio en 60 Hz: cortes mientras el guest no llegue a tiempo real (F7). Audio desactivado por defecto.
- SPU2: interpolación gaussiana, PMON y ruido sin modelar; KON cuantizado a 32 muestras [P].
- 60,000 Hz del runtime frente a 59,94 Hz del hardware: modelo documentado, sin cambiar.
- Escucha física del audio con reverberación (2026-12-06, PAL50, `jugar.cmd audio`) [V]: «suena bien» según el usuario. Estadísticas de la sesión: 216,6 s, 9 424 fotogramas (43,5 fps de media), 1 690 fotogramas tarde (28,9 s perdidos), 292 subdesbordamientos y 0 lotes descartados. Los subdesbordamientos coinciden con los tramos por debajo de tiempo real (combate, VU1 interpretada), no con un fallo del sumidero. Sigue desactivado por defecto hasta que el guest llegue a tiempo real en 60 Hz (F7).

## 15. Veredicto

**F6 CERRADA — GO para F7.**

La capa audiovisual es fiable, configurable y fiel a ×1:
- **Vídeo:** arranca en progresivo desde el selector del propio juego, con los tres modos certificados por hash exacto.
- **Audio:** el SPU2 reproduce ya la reverberación y la ruta de mezcla del hardware que Tekken 4 usa, sin cortes cuando el guest va a tiempo real.
- **Ritmo:** no acelera por encima del objetivo.
- **Configuración y medidas:** son portables, y F7 dispone de tiempos por subsistema y de GPU.

Lo que falta es rendimiento: combate a 16,7 fps con la VU1 interpretada en el 81 % del fotograma. Es el objeto de F7 y no se ha confundido con fidelidad.

Condiciones que no bloquean:
- el usuario revisa el CI de Actions de IronGS;
- el audio sigue desactivado por defecto hasta que F7 lleve los 60 Hz a tiempo real.

F7, F8 y F9 no se han iniciado.
