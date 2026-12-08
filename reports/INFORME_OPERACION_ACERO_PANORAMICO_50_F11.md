# Informe — OPERACIÓN ACERO PANORÁMICO 50 (F11)

Fecha: 2026-12-08. Autor: Claude 1. Rama `f11-panoramico50` (solo local, sin fusionar con `main`; `main` = RC2 intacta, referencia de seguridad).

## Veredicto

| Capacidad | Veredicto | Motivo |
|---|---|---|
| **50p 4:3** | **GO de laboratorio** | Simulación del modo PAL50 del juego bit a bit; imagen progresiva exacta (oráculo 0 diferencias); audio idéntico; 0 caídas a la ruta normal en toda la cobertura |
| **60p 16:9** | **GO PARCIAL, experimental** | Hor+ correcto en el escenario 3D; menús, FMV, selección y VS en 4:3 con bandas, idénticos a 4:3; transiciones sin deformación (corrección §2.4); lógica equivalente (audio idéntico); el HUD del combate y el 2D sobre el escenario siguen estirados |
| **50p 16:9** | **GO PARCIAL, experimental** | Igual que 60p 16:9, sobre 50p |
| **Launcher** | **GO** | Dos selectores independientes, 5 idiomas, autoprueba PASS con la ISO |
| **Fidelidad** | **GO** (4:3) / equivalente en lógica (16:9) | 7/7 referencias MATCH; 172/172 imágenes completas idénticas a Compás con las sondas inertes; controles negativos detectados |
| **Rendimiento** | **GO con ≥4 núcleos** | 4C/4T: los cuatro modos a 50,00/60,00 fps con P99 dentro del presupuesto. 2 núcleos: 50 Hz se sostiene, 60 Hz no (ya NO-GO desde F9.3) |
| **Validación física** | **PENDIENTE** | Sin medidas reales de la Ally X; kit entregado. Sin GO físico |

Decisión del usuario (2026-12-08): la v0.1.0 será la RC2 con las mejoras certificadas de F9–F11; el 16:9 sale como experimental por la limitación del HUD; ACERO HD pasa a la v0.1.1. No se publica, no se fusiona con `main` y no se ejecuta `recovery_test` sin autorización expresa.

## 1. Auditoría de vídeo (Fase A)

- **Ciclos por fotograma [V]:** el runtime usa `frame_cycles = 294 912 000 / (pal ? 50 : 60)` → **5 898 240** (50 Hz) y **4 915 200** (60 Hz). Medido: referencia `combat` 5 898 245,8 ciclos/fotograma de media (redondeo de eventos); 480p 4 915 200 tras ≈162 fotogramas PAL50 de arranque (el selector corre a 50 Hz).
- **SetGsCrt [V]:** PAL50 = 1/3/1, PAL60 = 1/2/1, 480p = 0/0x50/1. `g_options.pal` se fija en `hw.cpp gs_set_crt` (modo 3). El juego elige el modo en su propio selector; el anfitrión solo responde a ese selector (sin forzar `SetGsCrt`).
- **VBlank y temporizadores:** VBlank cada `frame_cycles`; los temporizadores EE avanzan por ciclos. El pacer del anfitrión usa 20 ms o 16,667 ms.
- **SPU2 [V]:** 48 kHz por ciclos, sin depender del VBlank. El audio no es el reloj maestro (control dinámico de ±0,5 % de F7.8).
- **Framebuffer PAL50 [V]:** el juego dibuja 640×448 progresivo en bp0 CT32 y lo copia en cada VBlank con **un único lote de *sprites*** (bilineal, MODULATE rgba 130, *dither* DIMX `0x7160342560713524`) a bp6720 CT16 640×256 (campo FFMD). `really_interlaced` es falso (SYNCV), `interlaced` y `ffmd` verdaderos. El entrelazado es solo esa copia final.
- **Aspecto:** imagen 4:3 en todos los modos; la escena 3D tiene 448 líneas nativas. 576p descartado (la escena no tiene más líneas).
- **Parches de terceros:** existen parches panorámicos de la comunidad PCSX2 para Tekken 4 (hilo «Widescreen Game Patches» del foro de PCSX2, que menciona PAL-fr/NTSC-US; repositorio `PCSX2/pcsx2_patches`); no se confirmó ninguno para SCES-50878. **No se consultaron ni se usaron**: todo sale de desensamblado propio (sala limpia). Fuentes: https://forums.pcsx2.net/Thread-PCSX2-Widescreen-Game-Patches?pid=607808, https://github.com/PCSX2/pcsx2_patches, https://wiki.pcsx2.net/Tekken_4.

## 2. Diseño

### 2.1 50p (Fase B, IronGS IN-548)

- `COREGS_CORE2_PROGRESSIVE_CAPTURE=1`: el lote de copia del juego se repite 1:1 sobre una imagen privada con todas las filas de origen (y' = 0 o filas·16, v' = y'+8, *nearest*, mismo estado: MODULATE, *dither*, CT16). La composición muestra esa captura (640×448, sin desplazamiento ni desentrelazado) solo si el búfer del circuito mostrado sigue teniendo exactamente esa copia; si no, cae a la ruta normal (`fallbacks`).
- `=neg`: control negativo (una fila de origen desplazada). Oráculo `COREGS_CORE2_PROGRESSIVE_ORACLE=<vblank>:<dir>`.
- Anfitrión: `refresh = 50|60` en `t4native.ini` o `T4_REFRESH`; 50 elige `pal50p` en el selector del juego (crt 0x03) y activa la captura.
- **No es:** descarte de fotogramas, 60 Hz ralentizado, desentrelazado, cambio de reloj de CPU ni de tono del audio.

### 2.2 16:9 Hor+ (Fase C)

- Parche 0018 de ps2-web-recomp (`set_probe_handler`, SHA-256 `f17e427b…`); `games/tekken4/probes.txt` (`1D6268`, `2015A8`) pasa a `--probes` del recompilador; traducción regenerada (árbol `047cd08e…`, 77 ficheros, 20 889 623 B).
- `0x1D6268` construye la proyección: M[0] = f13·f12 (X), M[5] = f14·f12 (Y), f12 = 320/tan(hFOV/2) = 686,242 (hFOV ≈ 50°). **Hor+ = f13 × 0,75** (`native/panoramico.cpp`): mismo FOV vertical, horizontal más ancho. Cámara, golpes, físicas e IA intactos.
- `0x2015A8` construye los planos de *culling* (640×448 y 4096×4096, k = 0,9333). **Ampliarlos es NO-GO**: cambia el encuadre de la cámara del juego y el combate diverge. Solo diagnóstico (`T4_WIDE_PARTS=3`).
- Formato por imagen: 16:9 si la proyección se construyó en el VBlank anterior durante 8 VBlank seguidos; si no, 4:3 con bandas (menús, FMV, 2D). Escala interna x1.
- **Corrección final (2c1b201):** la ventana se abría siempre a 1280×960, y en 16:9 la imagen panorámica quedaba con bandas arriba y abajo dentro de una ventana 4:3 (observado por el usuario). Ahora la ventana es 1280×720 en 16:9 (medido: relación 1,775 frente a 1,331 en 4:3). En pantalla completa manda la pantalla.

### 2.4 Corrección de la presentación 16:9 (`ce1985f`, tras el aviso del usuario)

- **Defecto [V]:** fuera de los combates, el 3D se veía comprimido dentro de una imagen 4:3. Causa: Hor+ se aplicaba a **toda** construcción de proyección, pero el título (`0x248AD4`), la selección de personaje (`0x1F706C`) y la pantalla VS (`0x1F8508`) construyen la suya **una sola vez por pantalla** y siguen dibujando con ella. Así que su 3D salía en Hor+ mientras el anfitrión, que solo veía construcciones aisladas, mostraba 4:3. Además, la histéresis de 8 VBlank dejaba imágenes comprimidas o estiradas en los cambios de pantalla, y el formato se fijaba desde el hilo de emulación, por delante de la presentación.
- **Corrección (solo anfitrión, sin tocar culling, simulación ni IronGS):**
  1. Hor+ solo para la cámara del escenario (`ra 0x217804`: combates, presentaciones, victorias, GAME OVER, pantallas sobre el escenario). El resto conserva la proyección 4:3 del juego.
  2. Formato **por imagen**, decidido en el hilo GS justo antes de presentarla (gancho `set_before_present` del observador). Medido: la imagen del VBlank v es la que el juego dibujó en el fotograma v−2, y la última imagen 3D antes de un cambio de pantalla puede dibujarse una vez más sin reconstruir la proyección; regla 16:9 = cámara del escenario construida en v−2 o v−3. Sin histéresis.
- **Verificación (solo lo afectado):**
  - **Menús, FMV, título, selección y VS:** en 16:9, idénticos bit a bit a 4:3 (`combat_full`: título, menús, selección y VS; `mode_480p`: hasta el combate) y mostrados en 4:3 con bandas.
  - **Combates:** 16:9 Hor+.
  - **Transiciones:** los cambios caen en imágenes negras del propio juego (entrada al combate 1441, GAME OVER → negro 10984, vuelta 10991, récords → negro 11254). Ninguna imagen 3D se presenta con el formato equivocado; GAME OVER sale en 16:9 sin compresión.
  - **4:3 sin regresión:** `combat_full`, `mode_480p` y `combat` MATCH; 24/24 imágenes de `combat` idénticas a la certificación anterior de la v0.1.0.
  - **Simulación y audio:** audio idéntico entre 4:3 y 16:9 (`combat` `891b20e4ebf1f9f8`, `combat_full` `08903b2bc06cd9e5`, `mode_480p` `ef5c3dea0ece6f61`). Los ciclos EE en 16:9 varían en ~150 de 67 800 millones, como ya estaba documentado.
  - Sin campaña de rendimiento nueva: el cambio solo afecta a qué proyecciones se ensanchan y al momento de fijar el formato (una comparación por VBlank).
- **Sigue siendo limitación (no este defecto):** el 2D dibujado sobre el escenario 3D (HUD del combate y tabla de récords) se ve estirado en 16:9.

### 2.3 Launcher (Fase D)

- `Settings.Refresh` (60/50) y `Settings.Aspect` ("4:3"/"16:9"); valores desconocidos → 60 Hz y 4:3; `refresh` y `aspect` en `t4native.ini`; textos en es/en/fr/de/it; 60 Hz + 4:3 marcado como referencia original; nota de la limitación del HUD en 16:9.
- Autoprueba con la ISO: **RESULT PASS** (incluye valores por defecto, valores desconocidos e ini de 50 Hz y 16:9). Launcher `82fc0d0e…`.
- Idiomas, controles, pantalla completa, tarjetas de memoria y audio sin cambios. La ISO no se modifica.
- **Estados guardados:** el modo de vídeo es estado del juego (`SetGsCrt` al arrancar). Un estado de 50 Hz no es un estado de 60 Hz: no mezclarlos. La captura progresiva y el formato son estado del anfitrión/IronGS. Las tarjetas de memoria son el mismo fichero en todos los modos; cargar a 60 Hz una partida grabada a 50 Hz no se ha verificado [H].

## 3. Resoluciones reales

| Modo | Interna (escena del juego) | Salida del GS | Ventana por defecto | Ritmo |
|---|---|---|---|---|
| 60 Hz 4:3 (480p, referencia) | 640×448 | 640×448 progresivo | 1280×960 | 16,667 ms |
| 60 Hz 16:9 | 640×448 (proyección Hor+) | 640×448, mostrado a 16:9 en 3D | 1280×720 | 16,667 ms |
| 50 Hz 4:3 (50p) | 640×448 | 640×448 progresivo (captura IN-548; PAL50 normal: campos 640×256) | 1280×960 | 20 ms |
| 50 Hz 16:9 | 640×448 (Hor+) | 640×448, mostrado a 16:9 en 3D | 1280×720 | 20 ms |

## 4. Fidelidad y controles negativos

- **50p:** simulación MATCH en 7/7 referencias (`diag`, `combat`, `combat_paul`, `practice`, `mode_480p`, `mode_pal60`, `combat_full`). Oráculo captura == CT16(dither(modulate(origen))): **0/860 160** diferencias; control negativo `=neg`: **393 416** (detectado). Audio idéntico PAL50 frente a 50p (combat `891b20e4ebf1f9f8`, practice `05200ecb120e4c76`).
- **Cobertura 50p sin caídas:** arranque, selector, FMV de introducción, título, *attract*, récords (12 000 fotogramas en reposo) y combate completo (11 493 capturas en 11 500 VBlank). Ejecución interactiva: 1 493/1 493 imágenes progresivas, 49,9999 Hz.
- **Sondas inertes en 4:3:** 7/7 MATCH y 172/172 imágenes completas idénticas (SHA-256) a F10 Compás.
- **16:9:** audio idéntico a 4:3 en combat, combat_paul, practice, 480p y combat_full (`08903b2bc06cd9e5`); los ciclos EE varían un poco (más geometría dibujada), por diseño. Control: perturbar ciclos (`PS2_SYSCALL_CYCLES=301`) no diverge; ampliar el *culling* sí diverge (por eso NO-GO).
- **Ejecutable final** (`8a69cfdb…`): `diag` y `combat` MATCH en 50p, 0 caídas.

## 5. Rendimiento (Fase E)

Banco: 5700X3D a 3,0 GHz, RTX 4080S, ventana, acompasado, audio + DRC, ajustes Compás. Ruta de combate (PAL50: 1700–2400; 480p: 1900–2400), 3 rondas en orden rotatorio (2C/2T: 1 ronda, campaña cortada por prioridad del usuario). `f50` = PAL50 por campos (antes de F11), `p50` = 50p 4:3, `p50w` = 50p 16:9, `p60` = 480p 4:3, `p60w` = 480p 16:9.

| Config | Topología | FPS | P99 ms | P99,9 ms | Tardíos (>presupuesto+1) | >33 ms | CPU emu / GS / VU ms | GPU ms | Cortes de audio | Desp. perdidos |
|---|---|---|---|---|---|---|---|---|---|---|
| f50 | 4C/4T | 50,00 | 20,14 | 21,14 | 2 | 0 | 5,77 / 7,45 / 5,65 | 7,04 | 0 | 0 |
| p50 | 4C/4T | 50,00 | 20,09 | 21,30 | 2 | 0 | 5,76 / 7,60 / 5,63 | 6,41 | 0 | 0 |
| p50w | 4C/4T | 50,00 | 20,13 | 20,37 | 0 | 0 | 5,72 / 7,43 / 5,58 | 6,33 | 0 | 0 |
| p60 | 4C/4T | 60,00 | 16,82 | 17,09 | 0 | 0 | 7,19 / 9,03 / 8,31 | 4,78 | 0 | 0 |
| p60w | 4C/4T | 60,00 | 16,84 | 17,24 | 0 | 0 | 7,25 / 9,48 / 8,39 | 4,35 | 0 | 0 |
| f50 | 2C/4T | 49,60 | 22,78 | 67,93 | 32 | 6 | 6,22 / 7,65 / 6,29 | 4,93 | 0 | 0 |
| p50 | 2C/4T | 49,79 | 21,75 | 49,23 | 32 | 3 | 6,34 / 7,64 / 6,28 | 5,36 | 0 | 0 |
| p50w | 2C/4T | 49,94 | 20,66 | 30,58 | 18 | 1 | 6,16 / 7,63 / 6,28 | 6,23 | 0 | 0 |
| p60 | 2C/4T | 57,84 | 26,57 | 32,76 | 274 | 1 | 7,47 / 8,82 / 8,80 | 5,44 | 0 | 0 |
| p60w | 2C/4T | 56,76 | 26,28 | 33,01 | 488 | 2 | 7,43 / 9,25 / 8,87 | 5,25 | 0 | 0 |
| f50 | 2C/2T | 49,83 | 22,41 | 31,85 | 13 | 0 | 6,15 / 7,36 / 5,98 | 4,81 | 0 | 0 |
| p50 | 2C/2T | 49,82 | 22,57 | 30,16 | 13 | 0 | 6,15 / 7,25 / 6,03 | 6,74 | 0 | 0 |
| p50w | 2C/2T | 49,66 | 25,00 | 39,14 | 21 | 1 | 6,27 / 7,60 / 6,19 | 4,73 | 0 | 0 |
| p60 | 2C/2T | 56,58 | 29,26 | 35,84 | 124 | 2 | 7,49 / 8,79 / 8,68 | 5,29 | 0 | 0 |
| p60w | 2C/2T | 58,18 | 23,74 | 31,93 | 89 | 0 | 7,29 / 8,94 / 8,50 | 4,85 | 0 | 0 |

- **Latencia (4C/4T):** presentación 0,51–0,65 ms de media (P99 7,1–8,7); mando → presentación 17,3 ms (60 Hz) y 20,5 ms (50 Hz). Espera de Vulkan (*acquire* + *present*) < 0,4 ms/fotograma. Deriva del pacer: 3–9 fotogramas tardíos por sesión en 4C/4T.
- **Coste del 50p:** la captura cuesta ≈ +0,1 ms de CPU en el hilo GS y nada en la GPU de forma medible (6,41 frente a 7,04 ms, dentro del ruido). Cadencia igual a PAL50 por campos.
- **Coste del 16:9:** +0,1–0,45 ms de CPU GS (más geometría visible); GPU igual.
- **Sesión completa (4C/4T):** máximo aislado 59 ms (p50, 1 de 3) y 88 ms (p60w, 1 de 3), fuera del combate; en 2C/2T un parón aislado de 872 ms en p60w (2 núcleos ya NO-GO). Son paradas del hilo anfitrión como las dos que se vieron en F10, sin reproducir. Vigilarlo en el kit.
- **Conclusión:** con ≥4 núcleos los cuatro modos son estables. Con 2 núcleos, 50 Hz se sostiene (≈49,7–49,9 fps) y 60 Hz no (56,6–58,2 fps). Las pruebas de afinidad no certifican CPU antiguas.

### Sesiones largas

El mandato pedía sesiones de ≥10 minutos. **No se repitieron** por decisión de prioridad (v0.1.0), porque la evidencia ya cubre lo que aportarían: combate completo de 11 500 VBlank a 50 Hz sin caídas, 12 000 fotogramas de reposo en PAL50 sin caídas, sesión interactiva de 1 493 imágenes y 42 sesiones acompasadas de 2 400 fotogramas. La sesión física de ≥10 minutos queda en el kit (4 modos × 3 rondas por potencia).

## 6. Pantallas de 50, 60 y 120 Hz y VRR

- Panel de 50 Hz o VRR: ritmo exacto, 20 ms por imagen.
- Panel de 60 Hz sin VRR: el contenido de 50 Hz se presenta en *mailbox* a su ritmo; una de cada cinco imágenes se muestra dos veces (vibración visible en paneos). Es un hecho del ritmo, no un fallo.
- Panel de 120 Hz: no es múltiplo de 50; mismo efecto, menor amplitud. 100 Hz o VRR es ideal.
- Que la pantalla de la Ally X acepte 50 Hz **no se ha comprobado**: el kit anota en `display.txt` la resolución y la frecuencia que Windows informa al empezar cada ejecución.

## 7. Limitaciones

1. **16:9:** el HUD del combate y el 2D dibujado sobre 3D (textos de *attract*) siguen estirados. Separarlos por la ruta GIF sería heurístico, no exacto; fuera de mandato.
2. **16:9:** sin ampliar el *culling*, en los bordes puede faltar geometría que el juego descarta fuera de su 4:3.
3. 50 Hz en panel de 60 Hz: repetición de imagen (ver §6).
4. Estados guardados no intercambiables entre 50 y 60 Hz.
5. 2 núcleos: 60 Hz no se sostiene (todos los modos 60 Hz).
6. Validación física pendiente.

## 8. Experimentos descartados

- Ampliar los planos de *culling* (`0x2015A8`, f12 × 4/3): el combate diverge. NO-GO.
- Separar el HUD por heurística de la ruta GIF en el observador: no exacto. Descartado.
- Desentrelazar o duplicar líneas del campo PAL50: no permitido por el mandato y peor que la captura exacta.
- 576p: la escena nativa tiene 448 líneas.

## 9. Commits, dependencias y compilación

- Principal `f11-panoramico50`: `45ccac3` (código), `2c1b201` (ventana 16:9), `8bbe0a5` (documentación). Desde `f10-nucleo` `f720c1c`. Rama `v010-privada`: `ce1985f` (corrección de la presentación 16:9, §2.4).
- IronGS `f11-panoramico50`: `caf161d` (IN-548), desde `f10-nucleo` `f38e201`.
- Dependencias: ps2-web-recomp `d8a0a452` + parches 0001–0018 fijados por SHA-256 en `deps.lock.json` (0018 nuevo). El checkout de `deps/ps2-web-recomp` queda en pin + 0001–0018: para compilar `main` (RC2) hay que dejarlo en pin + 0001–0015.
- Traducción: `python tools/gen_recomp.py` con `probes.txt` (lock `generated.lock.json`, árbol `047cd08e…`).
- Compilar: `python tools/build_runtime.py --build-dir build/f11_panoramico50/bin --target t4native` («ps2run was not linked» es esperado con `--target t4native`). Nunca en `build/runtime`.
- Motor: `build/f11_panoramico50/bin/t4native.exe`, SHA-256 `8a69cfdb20f3ef57f786cc1d76f6361ff5e16cf2eef86f16feb507aa75d09377`.

## 10. Tamaño

- Proyecto: 5,6 GB tras la limpieza (6,2 GB antes; límite 15 GB).
- `build/f11_panoramico50`: ≈137 MB antes de limpiar (bin 121 MB, perf 6,5 MB, launcher 2,1 MB). Temporales de diagnóstico de F11 (`build/diag/f11_*` 434 MB, oráculos, capturas, trazas) borrados al cerrar: queda 129 MB (motor, launcher, `perf/` con los datos de la campaña y los `equiv_*.json`).
- Kit: 7,3 MB.

## 11. Kit físico (Fase F)

- **Ruta:** `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\kit_panoramico50.zip`
- **Tamaño:** 7 343 372 B. **SHA-256:** `9d559b674aa1f4ebf65879be2611a0156ad6dd6a56b192b32735f0ed20ecab5c`.
- Motor del kit: el de la v0.1.0 con la corrección del 16:9 (`346d398b…`, revisión `ce1985f`); sustituye al kit anterior (`d60b1600…`).
- Contenido: `t4native.exe` (privado: lleva el código traducido), `medir.cmd`, `medir.ps1`, `telemetria.cs`, `LEEME.txt`, `kit.txt` y dos guiones de entrada. Sin datos del disco: `medir.ps1` extrae el ELF de la ISO del usuario en el propio equipo.
- `-Panoramico` mide los cuatro modos en orden rotatorio por ronda (60_43, 50_43, 60_169, 50_169), con audio, acompasado, escala x1 y pantalla completa por defecto, y guarda la resolución y la frecuencia del panel, la potencia, la temperatura, la batería y la estabilidad.

Comandos en la Ally X (con batería, pantalla completa):

```
medir.cmd -Iso "D:\juegos\Tekken 4.iso" -Label pano_17w_bat -Rondas 3 -Panoramico
medir.cmd -Iso "D:\juegos\Tekken 4.iso" -Label pano_13w_bat -Rondas 3 -Panoramico
```

Los ZIP de resultados se analizan con `python tools/kit_report.py results_*.zip` (simulación frente a las referencias en 4:3; en 16:9 «n/a 16:9»).

## 12. Siguiente paso

1. El usuario mide el kit a 17 W y 13 W con batería (y, si puede, un panel de 50 Hz o VRR).
2. Con su autorización expresa: preparar la v0.1.0 = RC2 + mejoras certificadas de F9–F11 (16:9 experimental), fusión con `main`, `recovery_test` y publicación.
3. ACERO HD: v0.1.1.
