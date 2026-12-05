# Operación Puño de Acero — Informe F5: integración de IronGS (Vulkan)

Fecha: 2026-12-05. Autor: Claude 2 (Opus 5.5), para Isaaki87. Estado: CERRADA — GO CONDICIONADO para F6 (F6 no iniciada).

Marcas: **[V]** verificado con una ejecución o medición en esta fase; **[D]** deducido del código; **[P]** pendiente.

## 1. Resumen

- IronGS (`5aac648`, sin cambios) es ya el renderizador del juego. El host nativo `t4native` (SDL3) lo alimenta mediante un observador GS genérico añadido al runtime (parche 0003).
- **La simulación con IronGS es idéntica a la del GS por software [V].** Mismos fotogramas, ciclos EE, fallos (0) y fallos de traducción (0) en las 5 referencias certificadas de F3/F4:
  - `diag`, `combat`, `combat_paul`, `practice`;
  - `combat_full`: 11 500 fotogramas desde el arranque hasta GAME OVER y Mode Select, dos veces.
- **Ventana real [V]:** 4 500 fotogramas presentados con Vulkan (0 negros, 0 perdidos en FIFO). El ritmo sigue al guest: 50,00 fps en PAL50 y 60,00 fps en PAL60, con un monitor de 59 Hz.
- **Modos de vídeo [V]:** PAL50, PAL60 y Progresivo 480p, elegidos en el selector del propio juego, llegan los tres a un combate con vídeo de introducción y menús correctos.
- **Entrada [V, ruta lógica]:**
  - La ruta de entrada en vivo del host (mapa de teclado → `set_pad_*`) reproduce exactamente la referencia de Paul atacando: 20 pulsaciones de combate inyectadas como teclas.
  - La prueba con teclado y mando físicos queda **[P]**: la pantalla estaba bloqueada y no se pudieron enviar teclas a la ventana.
- **Rendimiento sin optimizar [V]:**

| Fase | fps (sin límite) |
|---|---|
| Menús y vídeo | 120–190 |
| Carga y VS | 26 |
| Combate | 16,5 |

  - El culpable del combate no es el GS (9,4 ms por fotograma): son ≈51 ms de EE/VU con ≈2 200 llamadas de VU1 interpretadas por fotograma.
  - Su solución es el AOT de VU1, que corresponde a F7 y no se ha tocado.
- **Audio [V, experimental]:**
  - SPU2 → SDL3 a 48 kHz.
  - Sigue al reloj del guest (47,9 s de audio por 48 s de juego) y no lo gobierna.
  - Satura en picos.
  - Habrá cortes allí donde la emulación vaya por debajo del tiempo real.
- **Referencias de software [V]:** `diag`, `combat`, `combat_paul` y `practice` dan MATCH con el `ps2run` recompilado con el parche 0003. Ninguna referencia se ha regenerado.
- **Referencias Vulkan nuevas [V]:** `games/tekken4/vulkan/*.lock.json`, con la simulación exacta más estadísticas de color 4×4 con tolerancia. Las imágenes de IronGS no son repetibles bit a bit (§8).
- **Recuperación desde GitHub:** `recovery_test.py` sobre `42c274c`: OK en 14,5 min. Desde un clon limpio, los parches 0001–0003 se aplican solos, SDL3 queda fijado, IronGS da 208/208 con SPIR-V idéntico, `ps2run` y `t4native` compilan, las referencias de software (`diag`, `combat`, `combat_paul`, `practice`) dan MATCH, y las referencias Vulkan (`vulkan/diag`, `vulkan/combat`) dan MATCH en la RTX 4080 SUPER. 0 rutas locales, 403 MB, directorio borrado.
- **Almacenamiento:** 4 978 855 240 B al cierre (≈4,64 GiB, de ellos 4,48 GB de la ISO), con un pico de ≈5,8 GB. Objetivo de 15 GB cumplido.

## 2. Arquitectura

```
EE/VU/IOP traducidos ── ps2-web-recomp runtime (d8a0a452 + 0001 + 0002 + 0003)
                         │  estado GS visible por el guest: CSR, SIGNAL/FINISH/LABEL, IMR, INTC, campo, transferencias
                         │  ps2::gs::Observer (0003): gif(path, bytes) · privileged(addr, v) · set_crt · vblank(odd) · read_image
                         ▼
             native/irongs_observer.cpp ── IronGS (coregs::Renderer, Vulkan)
                         │   gif_transfer · write_privileged · SMODE1/2 de la BIOS desde SetGsCrt
                         │   flush · set_display_field · next_frame · present(fase) · read_transfer_fifo
                         ▼
             native/host_sdl3.cpp (t4native): ventana SDL3 (HWND → attach_window), teclado, mandos,
             audio experimental, ritmo del guest, estadísticas; host/main.cpp del runtime sin modificar
```

- **F5.1, auditoría de la interfaz (D-F5-1):**
  - Tabla completa de PATH1/2/3, XGKICK, MFIFO, registros privilegiados, HOST→LOCAL, LOCAL→HOST, LOCAL→LOCAL, SIGNAL/FINISH/LABEL, interrupciones, VBlank y campo.
  - Todo lo que el guest observa sigue calculándolo el runtime. IronGS solo dibuja.
  - Lo único síncrono con la GPU es LOCAL→HOST. **Tekken 4 no hace ninguna lectura LOCAL→HOST [V]**: 0 lecturas en todas las ejecuciones, incluida la partida completa. Por tanto, IronGS nunca bloquea la emulación salvo al cerrar.
  - SIGNAL/FINISH/LABEL tampoco aparecen en el flujo (0 escrituras de los registros 0x60–0x62 en todas las ejecuciones con estadísticas del GS por software, incluidas las de combate [V]).
- **F5.2, adaptador:**
  - Sin copias: el observador recibe el puntero del runtime, también en PATH1.
  - En orden GIF, en un hilo (el modo certificado).
  - Tres backends seleccionables con `T4_GS`:
    - `irongs` (por defecto): el rasterizador por software se apaga;
    - `both`: el software dibuja y responde, e IronGS dibuja en paralelo para comparar;
    - `software`: la referencia de diagnóstico, mostrada en una textura SDL.
  - IronGS no se ha modificado (`5aac648`): no hizo falta ningún cambio y no se ha duplicado su código.
- **F5.3, SDL3** `release-3.4.22` (`4efb4a0d…`, fijado en `deps.lock.json` y descargado por `fetch_deps`, compilado estático):
  - ventana y pantalla completa (`--fullscreen`, F11);
  - teclado y mandos SDL3;
  - J2 al conectar un segundo mando;
  - cierre limpio (Esc o cerrar la ventana → `halt`, `wait_idle`, `detach_window`).
  - El núcleo (`irongs_observer.cpp`) es portable. La única pieza de Windows es obtener el `HWND`, porque IronGS crea hoy su superficie con `vkCreateWin32SurfaceKHR` (D-F5-3).
- **Ritmo:**
  - Reloj propio a la frecuencia del modo del guest (50 Hz PAL, 60 Hz NTSC/480p, como los cuenta el runtime), con `SDL_DelayPrecise`.
  - `present` en mailbox: nunca espera al monitor.
  - Un retraso de más de 3 periodos reinicia el reloj sin ráfagas de recuperación. Nunca supera la frecuencia del guest.
  - No se ha portado el pacer de Tekken Tag.
- **Compilación:**
  - `native/CMakeLists.txt` reúne el runtime (con `ps2run`), IronGS (solo bibliotecas) y SDL3.
  - `tools/build_runtime.py` genera `ps2run` y `t4native` en `build/runtime`, compilando el juego una sola vez. El árbol antiguo `build/runtime` se borró porque estaba configurado desde otra fuente.

## 3. Modificaciones

| Elemento | Cambio |
|---|---|
| `patches/ps2-web-recomp/0003-gs-observer-hook.patch` (`dc441376…`) | Cabecera `ps2/gs_observer.hpp` y 5 ganchos: `gif::render`, `gs::write_privileged`, `hw::gs_set_crt`, `gs::vblank`, `gs::render_read_image`. `cpu_raster()` pasa de `constexpr` a variable. Genérico, nada de Tekken 4 |
| `deps.lock.json` | Parche 0003; SDL3 pasa de «planificado» a dependencia fijada (`deps/SDL3`) |
| `native/` (nuevo) | `CMakeLists.txt`, `host_sdl3.cpp`, `irongs_observer.{hpp,cpp}` |
| `tools/build_runtime.py` | Árbol `native/`, dos ejecutables, comprobación de origen del árbol |
| `tools/run_diag.py` | `--gs`, `--window`, `--expect-sim`, `--write-vk-lock`, `--expect-vk`; estadísticas nativas y tiempos por fotograma en el resumen |
| `tools/recovery_test.py` | Reproduce también `vulkan/diag` y `vulkan/combat` (`--no-vulkan` para equipos sin Vulkan); busca rutas locales también en `native/` y `patches/` |
| `tools/compare_frames.py`, `tools/perf_baseline.py` | Comparación funcional software↔IronGS; línea base de rendimiento por fases |
| `games/tekken4/inputs/` | `mode_pal60.txt`, `mode_480p.txt` (selector → combate); `live_paul_nav.txt` + `live_paul_fight.txt` (prueba de la ruta de entrada en vivo) |
| `games/tekken4/vulkan/` | 5 referencias IronGS |

Commits: `efffc5b` (integración, parche 0003, SDL3, `native/`, herramientas, 4 referencias Vulkan), `42c274c` (referencia Vulkan de la partida completa), más el commit de cierre con este informe y los cuatro documentos. Rama `main` de `Isaaki87/Tekken4NativeRecomp` (privado). IronGS sigue en `5aac648`, sin commits nuevos.

## 4. Puesta en marcha progresiva (F5.4)

Todo con IronGS, desde la entrada del ELF y con el disco por ruta [V]:

| Etapa | Resultado |
|---|---|
| Selector de modo | Correcto. Software e IronGS: diferencia media 1,0/255, 0 % de píxeles muy distintos |
| Logo Namco y vídeo de introducción (IPU) | Correctos (PAL50, PAL60, 480p) |
| Dificultad, Mode Select, Arcade | Correctos |
| Choose Your Fighter, VS | Correctos (cuadrícula, retratos, transparencias) |
| Carga de escenario e intro del combate | Correctas; en un fotograma (1600) IronGS deja una franja negra abajo [P] |
| Combate | Correcto: personajes, iluminación, HUD, contadores. Mejor que el GS por software, que muestra moteado en los modelos |
| Entrada interactiva | Ruta en vivo certificada por la referencia de Paul (§6); dispositivo físico [P] |
| Fin de la partida y vuelta al menú | TIME UP ×2 → CONTINUE? → GAME OVER → récords Time Attack → Start → **Mode Select** (con su vista previa IPU) |

Comparación funcional en modo `both` (misma ejecución, dos renderizadores; `compare_frames.py`):
- `diag`: 6 de 6 funcionalmente iguales.
- `combat`: 23 de 24. El único a revisar es el 1600, por la franja de IronGS ya descrita. En combate, la diferencia media es 2,9/255 y el ≈1 % de los píxeles difiere mucho, casi todo por el moteado del GS por software.

## 5. Modos de vídeo (F5.5)

| Modo | SetGsCrt (interlace/modo/campo) | Frecuencia del guest [V] | Imagen (escaneo de IronGS) | Resultado |
|---|---|---|---|---|
| PAL50 (por defecto) | 1 / 0x03 / 1 | 50,00 Hz | 640×512 | Arranque → partida completa → menú |
| PAL60 | 1 / 0x02 / 1 (NTSC) | 60 Hz (59,94 real; el runtime cuenta 60) | 640×448 | Selector → confirmación «Start game? Yes» → vídeo → menús → combate |
| Progresivo | 0 / 0x50 / 1 (DTV 480p) | 60 Hz | 640×448 | Igual que PAL60 |

- **Escala y modo:** escala interna ×1. SetGsCrt no se fuerza: el modo lo elige el jugador en el selector del juego.
- **SMODE1:** IronGS recibe el SMODE1 que escribiría la BIOS (NTSC `0x740834504`, PAL `0x740836504`, 480p `0x1742890504`). Sin él, IronGS no conoce el modo y presenta negro.
- **Relación de aspecto:** imagen 4:3 centrada (`set_display_aspect`).
- **Pendiente de revisión visual en pantalla [P]:**
  - el entrelazado y la alternancia de campos en la ventana (desentrelazado automático de IronGS);
  - el recorte exacto de los bordes.
  - Los volcados de referencia usan el escaneo de VRAM, sin campo.
- El arranque progresivo directo queda para F6.

## 6. Pruebas y regresiones (F5.8)

**GS por software (referencias de F3/F4, `ps2run` nuevo):**

| Referencia | Resultado |
|---|---|
| `diag` | MATCH |
| `combat` | MATCH |
| `combat_paul` | MATCH |
| `practice` | MATCH |
| `combat_full` | No repetida con software (55 min, regla de 30 min). Su simulación queda certificada por las dos ejecuciones IronGS |

**IronGS frente a las referencias de software (`--expect-sim`: fotogramas, ciclos EE, fallos y fallos de traducción exactos):**

| Referencia | Resultado |
|---|---|
| `diag` | MATCH (varias veces) |
| `combat` | MATCH ×5 |
| `combat_paul` | MATCH ×2 |
| `practice` | MATCH ×2 |
| `combat_full` | MATCH ×3, de ellas 2 simultáneas |

- **Entrada en vivo:**
  - El guion de Paul se partió en dos: navegación por guion y 20 golpes por la ruta de teclado en vivo (`T4_INPUT_TEST`).
  - Resultado: MATCH con `combat_paul.lock.json`. Sin esos golpes, la simulación diverge desde el fotograma 2000 (control negativo de F4).
  - Esto prueba que el mapa de teclado → `set_pad_*` entrega exactamente la misma entrada.

**Referencias Vulkan nuevas** (`games/tekken4/vulkan/`; no sustituyen a las de software):
- Contenido: simulación exacta más, por fotograma, una cuadrícula 4×4 de medias RGB (48 bytes de estadística, no una imagen). Tolerancia: 12/255 por celda.
- Escritas y repetidas en réplica: `diag` 0, `combat` 1, `combat_paul` 0, `practice` 0, `combat_full` 1 (diferencia máxima entre ejecuciones).

## 7. Rendimiento (F5.7)

Ryzen 7 5700X3D, RTX 4080 SUPER, 32 GB. Ventana real, sin límite de ritmo, ruta Arcade PAL50, 2 400 fotogramas, nada más en ejecución (`perf_baseline.py`; simulación MATCH):

| Fase | Fotogramas | fps | P50 ms | P95 ms | P99 ms | Máx. ms | GS CPU ms/fot. | Resto (EE/VU/IOP) ms/fot. | VU1 interpretadas/fot. |
|---|---|---|---|---|---|---|---|---|---|
| Selector | 149 | 146,5 | 7,07 | 8,72 | 18,09 | 58,3 | 2,88 | 3,94 | 0 |
| Aviso | 150 | 189,9 | 5,15 | 5,51 | 7,13 | 16,3 | 1,54 | 3,73 | 0 |
| Vídeo de introducción | 401 | 119,5 | 4,71 | 20,41 | 21,19 | 24,4 | 1,18 | 7,19 | 0 |
| Menús | 431 | 138,4 | 7,09 | 8,63 | 15,93 | 27,7 | 3,00 | 4,23 | 0 |
| Carga y VS | 351 | 26,5 | 42,37 | 65,42 | 72,45 | 74,0 | 5,48 | 32,31 | 1 627 |
| Combate | 701 | 16,5 | 58,72 | 77,18 | 93,52 | 118,1 | 9,42 | 51,17 | 2 185 |

- **Proceso:** 0,98 núcleos de media (6,1 % de la máquina, un hilo). Memoria de trabajo máxima 1 450 MiB, privada 1 891 MiB.
- **GPU** (nvidia-smi, todo el sistema): 37 % de media, 83 % de máximo, 5,1 GiB de memoria de vídeo en uso en el sistema.
- **Presentación:** 0,33 ms por fotograma; 2 332 de 2 400 mostradas, 4 no mostradas, 0 negras. Espera de presentación en el hilo GS ≈0.
- **IronGS en CPU:** 10,6 s de los 67,2 s de la ejecución (16 %) (alimentación GIF, 2,85 GB en 2,43 M llamadas); `flush` 0,18 s. LOCAL→HOST: 0.
- **Ritmo con límite (ventana):**
  - PAL50: 50,00 fps en selector, vídeo y menús (P50 20,00 ms, P99 20,04–25,6 ms).
  - PAL60: 60,00 fps (P50 16,67 ms, P99 17,5–21,8 ms).
  - Monitor de 59 Hz: la velocidad del juego no depende de él.
- **Culpables (sin optimizar):**
  1. **VU1 interpretada** en carga y combate (`14A8`/`32A0`, F4: 81,5 % de las llamadas). Es el 80 % del tiempo del combate. Corresponde al AOT de VU1 de F7.
  2. El hilo único: EE, VU, IOP e IronGS en el mismo hilo. Los hilos de render/VU del runtime no se usan porque no están certificados.
  3. La CPU de IronGS en combate: 9,4 ms por fotograma.
  - El combate no llega al tiempo real (16,5 frente a 50 fps).
- **Contadores de GPU:** `render_counters()` de IronGS devuelve 0 en los contadores de GPU en esta integración [P]. El tiempo de GPU por fotograma no se pudo separar; sí la utilización global.

## 8. Problemas pendientes identificados

1. **Las imágenes de IronGS no son repetibles bit a bit en combate [V]:**
   - Entre ejecuciones cambian de 18 a 1 112 píxeles, siempre en el suelo (y ≥ 442), con diferencias de hasta 56/255. La simulación no cambia.
   - Probable carrera interna de IronGS (cachés o reescrituras de objetivos).
   - Las referencias Vulkan toleran la variación; se investigará en el repositorio de IronGS.
2. **Franja negra inferior** en el fotograma 1600 (cámara previa al combate) con IronGS; el software dibuja el suelo [P].
3. **Prueba física de entrada** con teclado y mando (y J2) en la ventana: necesita al usuario [P].
4. **Revisión visual en pantalla** del entrelazado, desentrelazado y recorte [P].
5. **Combate por debajo del tiempo real:** VU1 interpretada (F7).
6. **Audio:**
   - SPU2 sin reverberación (no modelada).
   - El mezclador satura en picos.
   - Cortes donde la emulación va lenta.
   - Sin escucha humana [P]. Una reimplementación de SPU2 corresponde a F6.
7. **IronGS solo crea superficies Win32:** para Linux o la Deck hace falta una entrada de superficie genérica en IronGS (F8).
8. **Contadores de GPU de IronGS a 0** en esta integración (§7).
9. **Restos de F4:** paquete VU 435443, Stage 2+, VS 2J (puerto 2 cableado en el host, sin probar).

## 9. Audio (F5.6)

- **[D]** SPU2 del runtime:
  - 2 núcleos × 24 voces, ADPCM, ADSR, ADMA y anillos de entrada.
  - Sin reverberación.
  - Lo programa el planificador del EE (`kJobSpuTick`, ciclos del guest), así que avanza con la simulación.
  - `set_audio_sink` entrega s16 estéreo a 48 kHz.
- **Salida experimental (`T4_AUDIO=1`)** → `SDL_AudioStream`:
  - si la cola pasa de 250 ms se vacía (nunca se espera al audio);
  - el audio no es el reloj maestro.
- **Medido [V]:**
  - 2 301 220 muestras estéreo en 2 400 fotogramas (47,94 s por 48 s de guest), 0 vaciados.
  - Volcado WAV: señal real en todas las secciones (RMS 986 en el selector y 4 900–7 600 en vídeo, menús y combate) con picos a fondo de escala (saturación).
  - En combate (16,5 fps) la tarjeta recibe un tercio del audio necesario: habrá cortes.
  - Desactivado por defecto.

## 10. Almacenamiento y limpieza

- **Total al cierre:** 4 978 855 240 B. Cierre de F4: 4 830 216 842 B, es decir +149 MB.
- **Desglose:**
  - ISO: 4 476 272 690 B.
  - `build/`: 259 MB. De ellos, `build/runtime` 130 MB (juego, runtime, IronGS y SDL3 en un solo árbol, con `ps2run` y `t4native`), `build/irongs` 36 MB (pruebas de IronGS) y los estados `skip.state`/`vs.state` de F4 (84 MB, ignorados por Git).
  - `deps/`: 201 MB (+67 MB de SDL3).
  - `generated/`: 21 MB; `logs/`: 12 MB; `build/diag`: 4 MB (solo resúmenes JSON y CSV).
- **Pico:** ≈5,8 GB (volcados de fotogramas de las ejecuciones más el clon de recuperación de 403 MB).
- **Borrado:**
  - el árbol antiguo `build/runtime` (configurado desde otra fuente);
  - todos los volcados de fotogramas, imágenes de comparación, WAV de audio y tarjetas de memoria de las ejecuciones (≈350 MB);
  - las salidas `.out`;
  - el clon de recuperación.
- No se han duplicado compilaciones del juego: `ps2run` y `t4native` comparten el mismo árbol.
- Campañas: la más larga fue la de las dos ejecuciones IronGS simultáneas de la partida completa (≈11 min), dentro de la norma de 30 min. No se repitió la campaña de software de 55 min.

## 11. Recuperación (F5.9)

**Resultado:** OK (`logs/recovery_test-20261205-204648.log`, 14,5 min). Partiendo de un clon con submódulos de `42c274c` (IronGS `5aac648`):
1. `bootstrap`.
2. `fetch_deps`: ps2-web-recomp fijado; parches 0001, 0002 y 0003 APPLIED (verified); Vulkan-Headers; **SDL3 `4efb4a0d`**; glslang verificado por SHA-256.
3. Verificación de la ISO y extracción del ELF por ruta (nada copiado de la instalación original).
4. IronGS: 208/208.
5. Recompilador y traducción con árbol MATCH.
6. `build_runtime` → `ps2run` + `t4native`.
7. `diag` MATCH.
8. En paralelo, `combat`, `combat_paul` y `practice` MATCH (GS por software), y `vulkan/diag` (diferencia 0) y `vulkan/combat` (diferencia 1, límite 12) MATCH con IronGS en Vulkan.
9. SPIR-V idéntico (38).
10. 0 rutas de esta máquina en ficheros versionados.
11. 403 370 126 B; directorio borrado.

`--no-vulkan` omite la parte Vulkan en equipos sin dispositivo.

## 12. Criterios GO

| # | Criterio | Estado |
|---|---|---|
| 1 | IronGS integrado | Sí [V] (parche 0003 + `t4native`; IronGS `5aac648` intacto) |
| 2 | Arranque desde la ISO | Sí [V] (ELF extraído de la ISO verificada; disco por ruta) |
| 3 | Imagen en ventana real | Sí [V] (4 500 y 2 400 presentaciones Vulkan en ventana, 0 negras). Sin mirada humana: pantalla bloqueada |
| 4 | Combate interactivo | Sí en lógica [V] (entrada en vivo → MATCH de Paul); a 16,5 fps; dispositivo físico [P] |
| 5 | Mando o teclado | Ruta de teclado [V]; dispositivo físico, teclado y mando [P] |
| 6 | Partida completa y vuelta al menú | Sí [V] (por guion, ×3, simulación MATCH) |
| 7 | Tres modos de vídeo evaluados | Sí [V] (revisión de campos en pantalla [P]) |
| 8 | Referencias de software válidas | Sí [V] (4 MATCH con el `ps2run` nuevo; `combat_full` por simulación IronGS) |
| 9 | Sin regresiones críticas | Sí [V] |
| 10 | Línea base de rendimiento | Sí [V] |
| 11 | Recuperación GitHub certificada | Sí [V] (`recovery_test.py` OK, con SDL3, IronGS y la prueba Vulkan) |
| 12 | Presupuesto de almacenamiento | Sí [V] (4,98 GB; pico ≈5,8 GB) |
| 13 | Estado del audio documentado | Sí [V] |
| 14 | Problemas pendientes identificados | Sí (§8) |

## 13. Veredicto

**GO CONDICIONADO para F6** (F6 no iniciada: necesita autorización).

**Se cumplen con verificación técnica:** los criterios 1, 2, 6, 7, 8, 9, 10, 11, 12, 13 y 14.

**Condiciones** (no se pudieron hacer sin una persona delante: la pantalla estaba bloqueada):
- **Criterios 3, 4 y 5:**
  - La imagen se presenta en una ventana real: 6 900 presentaciones Vulkan, 0 negras.
  - La ruta de entrada en vivo del teclado está certificada (la referencia de Paul da MATCH).
  - Falta la **prueba física del usuario**, ≈10 min:
    1. ejecutar `t4native` en ventana;
    2. comprobar la imagen, el modo PAL50/PAL60/480p y el aspecto;
    3. jugar un combate con teclado y con un mando SDL3;
    4. probar F11 y cerrar la ventana.

Si esa prueba sale bien, el veredicto pasa a GO sin cambios de código.

**Sobre los límites conocidos:**
- El combate a 16,5 fps (VU1 interpretada) no es una regresión: es el punto de partida medido para F7.
- La falta de repetibilidad bit a bit de IronGS y la franja del fotograma 1600 quedan como trabajo del repositorio de IronGS. No afectan a la simulación.

**Restricciones respetadas:**
- Sin WebGPU.
- IronRender 0.8.0 intacto.
- IronGS sin cambios.
- Simulación y ciclos del guest sin alterar.
- Sin optimizaciones, sin AOT de VU1, sin FSR ni filtros.
- Sin datos del juego publicados.
- Repositorios privados y recuperables.
- F6 y F7 no iniciadas.
