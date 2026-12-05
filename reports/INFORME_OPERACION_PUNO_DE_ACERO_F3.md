# Informe — Operación Puño de Acero, F3: activación del runtime nativo

Fecha: 2026-12-05 · Autor: Claude (Opus 5.5) · Estado: **F3 CERRADA — GO definitivo** (F3.0 cerrada: CI de IronGS en verde en Windows y Linux; recuperación completa desde GitHub MATCH).

Leyenda: **[V]** verificado en esta sesión · **[H]** hipótesis · **[P]** pendiente del usuario.

---

## 0. Resumen

| Criterio de aceptación | Resultado |
|---|---|
| 1. Código generado compilado | **Sí** [V]. Las 75 unidades + `table.cpp` (76 objetos) compilan con clang 23.1.4 en Windows x64 sin modificar ps2-web-recomp ni el código generado. 82 avisos, 0 errores |
| 2. Ejecutable enlazado | **Sí** [V]. `build/runtime/ps2run.exe` (13 978 624 B): runtime ps2-web-recomp `d8a0a452` + `ps2game.lib`. Sin WebGPU y sin SDL; GS de diagnóstico por software |
| 3. Entrada guest alcanzada y verificada con trazas | **Sí** [V]. Desde la entrada del ELF (`0x00180088`) hasta el **selector de modo de vídeo del juego** (PAL50/50 Hz · PAL60/60 Hz · Progressive Scan), 600 fotogramas, sin fallos. Deterministas, e **idénticos al intérprete** con todo el `.text` del EE interpretado |
| 4. Subsistemas necesarios identificados | **Sí** [V]. Ver §4: actividad medida de DMA/MFIFO, VIF0/1, GIF, VU0/1, IOP/SIF, CDVD, IPU, temporizadores y vblank |
| 5. Bloqueos documentados sin falsos éxitos | **Sí**. F3.0 cerrada con causa raíz y corrección mínima (§2); el resto de límites, en §9 |
| 6. Recuperación reproducible desde GitHub | **Sí** [V]. `recovery_test.py` desde GitHub (`d6a11f0`, IronGS `5aac648`), en limpio: 208/208 de IronGS, árbol generado MATCH, SPIR-V idéntico, `ps2run` enlazado y ejecución de referencia **MATCH** |
| 7. Almacenamiento controlado | **Sí** [V]. 4 742 845 922 B al cierre de F3.0: +61 MB sobre el cierre de F2 y +267 MB sobre la línea base previa a F2. Objetivo < 15 GB |
| CI de IronGS (F3.0) | **Sí** [V]. GitHub Actions en verde en Windows (LLVM 23.1.4 fijado) y Linux (§2) |
| **Veredicto para la F4** | **GO definitivo**; F3 cerrada (§10). No se ha iniciado la F4 |

---

## 1. Commits y revisiones

| Repositorio | Commit | Contenido |
|---|---|---|
| Tekken4NativeRecomp (`main`, privado) | `09cdd0e7af7847814f8c8b9b454791486aa5a9b1` | `build_runtime.py`, `run_diag.py`, `vu_overlays.py`, `games/tekken4/diag.lock.json`, `recovery_test.py` ampliado y README. Publicado y verificado con `git ls-remote` |
| Tekken4NativeRecomp | `472abde075378a88929916ecf5ce242e9e2af3ec` | Informe F3 y documentos de continuidad (F3 salvo F3.0) |
| IronGS (`main`, privado) | `5aac648ea39aa544bb1396ad1884462e0927ccb0` (F3.0) | Solo `.github/workflows/build.yml`: LLVM 23.1.4 fijado para el job de Windows. Renderizador sin cambios. Antes: `737b4d8` |
| Tekken4NativeRecomp | `d6a11f062f7f8ccbc00c2366d5f913ca545f733c` (F3.0) | Submódulo `irongs` → `5aac648`. Publicado y verificado con `git ls-remote` |
| Tekken4NativeRecomp | commit siguiente | Cierre de F3.0 en este informe y en los cuatro documentos de continuidad |
| ps2-web-recomp | `d8a0a452274447b8e1da984bba1a82f7716e3e8f` | Usado **sin modificar** (no hace falta fork) |

---

## 2. F3.0: incidencia de CI de IronGS — CERRADA [V]

| Comprobación | Resultado |
|---|---|
| Causa raíz (captura del log real aportada por el usuario) [V] | El runner `windows-latest` compila con su **Clang 20** preinstalado. La MSVC STL de la imagen (**14.52.37025**) exige Clang 22 o superior: `STL1000: Unexpected compiler version, expected Clang 22 or newer`. En local se usa Clang 23.1.4, por eso la reproducción local pasaba. El upstream `7b9a763c` pasó el 2026-11-06 con una imagen anterior |
| Corrección (solo `.github/workflows/build.yml` de IronGS, commit `5aac648`) | Paso **«LLVM (pinned)»**: descarga `LLVM-23.1.4-win64.msi` de la release oficial `llvmorg-23.1.4`, comprueba el SHA-256 publicado (`15e49aca…9127`) y lo extrae con `msiexec /a` en `RUNNER_TEMP` (sin instalar en el sistema ni tocar el LLVM preinstalado). Falla si `clang-cl --version` no es 23.1.4. **Configure** pasa `-DCMAKE_CXX_COMPILER=<LLVM fijado>/clang-cl.exe` y falla si CMake no identifica la versión 23.1.4. Paso **«Compiler report»**: registra el clang-cl usado, los preinstalados, el toolset MSVC y el Windows SDK |
| Lo que no cambia | Comprobaciones de compatibilidad de la MSVC STL activas (no se define `_ALLOW_COMPILER_AND_STL_VERSION_MISMATCH`); renderizador, CMake del proyecto y pruebas intactos; job de Linux sin cambios |
| Disponibilidad de la versión [V] | Release oficial LLVM 23.1.4 (2026-10-20): `LLVM-23.1.4-win64.msi`, 639 641 329 B. Descarga, hash y extracción correctos en el runner (32 s) |
| Compilador efectivo en Windows (log del run) [V] | `D:\a\_temp\llvm-23.1.4\LLVM\bin\clang-cl.exe`, `clang version 23.1.4 (llvm-project 7a941dfb)`, `x86_64-pc-windows-msvc`. CMake: `CMAKE_CXX_COMPILER` = esa ruta, `CMAKE_CXX_COMPILER_VERSION "23.1.4"`, enlazador `lld-link.exe` y `llvm-lib.exe` del mismo directorio. **No usados:** `C:\Program Files\LLVM\bin\clang-cl.exe` y el Clang de Visual Studio 18 (`VC\Tools\Llvm\x64\bin`). MSVC toolset 14.52.37025 (Visual Studio 18 Enterprise), Windows SDK 10.0.26100.0, glslangValidator 16.2.0 con el hash fijado |
| **Resultado real de GitHub Actions** [V] | run #2 `47535488322` de `build.yml` sobre `5aac648`: **Success** (2 min 47 s). **Windows** 2 min 44 s: 208/208 (142 superadas y 66 fixtures de GPU omitidos con código 77, porque el runner no tiene driver Vulkan; mismo diseño que el upstream). **Linux** 2 min 3 s: GCC 15.2.0, glslang 16.2.0 de la distribución, Lavapipe, 137/137 |
| Aviso no bloqueante | GitHub avisa de que `actions/checkout@v4` e `ilammy/msvc-dev-cmd@v1` apuntan a Node.js 20 y se ejecutan forzados en Node.js 24. No falla; queda como riesgo R7 |
| Submódulo | `irongs` → `5aac648` en el repositorio principal (`d6a11f0`), publicado y verificado con `git ls-remote` |

---

## 3. F3.1 y F3.4: integración del EE y ejecutable de diagnóstico

### 3.1 Compilación y enlace [V]

- `tools/build_runtime.py`:
  - comprueba que ps2-web-recomp está en el commit fijado, que no existe `third_party/wgpu-native` (WebGPU prohibido) y que `generated/tekken4` coincide con el lock;
  - configura `PS2_GENERATED` y compila el objetivo `ps2run`.
- Primer intento sin cambios: **0 errores de compilación y 0 de enlace**. Se compilan 76 objetos: 75 unidades más `table.cpp` (la tabla de despacho). El fichero 77 es una cabecera.
- Tiempo de compilación: unos 30 s en paralelo (16 hilos).
- Despacho: el runtime registra las funciones traducidas con `register_generated_code()`.
  - Los saltos indirectos se resuelven por la tabla de entradas de cada unidad (`dispatch.cpp`).
  - Si falta código traducido, se detiene con «missing code» y anota `--misses`. Activar el intérprete requiere `PS2_INTERP` o `PS2_INTERP_RANGE` explícitos, así que **no se oculta nada**.

### 3.2 Ejecución controlada (`tools/run_diag.py`) [V]

- Registra en `build/diag/<etiqueta>/summary.json`:
  - fotogramas y ciclos del EE, ciclos por fotograma y frecuencia implícita;
  - histograma de syscalls;
  - contadores de GS, DMA, VIF, GIF e IPU;
  - siete clases de fallo: syscall no tratada, acceso no mapeado, instrucción IOP desconocida, comando IPU sin implementar, CMSAR1, «missing code» y fallo del IOP;
  - misses de traducción, estado de los hilos del EE y del IOP al parar (PC guest) y SHA-256 de los fotogramas volcados. Las imágenes se borran salvo con `--keep-frames`.
- Log completo en `logs/run_diag-*.log`. La ISO se lee por ruta.

| Ejecución (600 fotogramas) | Resultado |
|---|---|
| `recomp-a` / `recomp-b` (traducido) | 3 538 947 437 ciclos; **50,0000 Hz implícitos**; 0 fallos; 0 misses; 33 tipos de syscall. Fotogramas, syscalls, contadores, ciclos y programa VU grabado **IDÉNTICOS** entre las dos ejecuciones |
| `interp-ee` (`PS2_INTERP_RANGE=180000,2b0000`, todo el `.text` del EE interpretado) | **Fotogramas, syscalls, contadores y ciclos IDÉNTICOS al traducido.** Tarda 61 s frente a 19 s, lo que confirma que se interpretó. Verifica registros, memoria, excepciones (syscalls, manejadores DMAC/INTC) y saltos indirectos en el camino ejercitado |
| `reference` → `games/tekken4/diag.lock.json` | Lock de referencia (solo hashes y contadores). `check` y la recuperación desde GitHub: **MATCH** |

- Velocidad: 31–32 fotogramas del guest por segundo de reloj con el GS de software. El reloj del guest es exacto: 5 898 245,7 ciclos por fotograma, es decir, 294,912 MHz / 50 Hz.
- **La velocidad de simulación PAL se conserva.** El modo lo programa el juego (`SetGsCrt interlace 1 mode 3 field 1`); no se fuerza nada (`--pal`/`--ntsc` no se usan).
- Primeros eventos del guest:
  - `SetupThread` y `SetupHeap` (desde 0x1800E4 y 0x180100);
  - creación de semáforos e hilos;
  - `SetSyscall` (0x5A–0x5B, 0x54–0x59, 0x83);
  - `SifSetDChain`;
  - reinicio del IOP con `rom0:UDNL cdrom:\IRX\IOPRP243.IMG;1`;
  - carga desde buffers EE de sio2man, padman, mcman, mcserv, Sound_Device_Library y zsiopdrv;
  - `GsPutIMR` y `AddIntcHandler`;
  - vblank.
- Estado al parar: el hilo principal está listo y el hilo 2 espera un semáforo (normal). En el fotograma 100 la imagen ya es el **selector de modo de vídeo**, que espera la entrada; los fotogramas 100–600 tienen el mismo hash `8f535a2e…`.
- **Hallazgo:** el juego ofrece de forma nativa **PAL60/60 Hz** y **Progressive Scan**. Resuelve la incógnita de F1: el modo de 60 Hz se investiga eligiéndolo en el menú (F4+), nunca forzando el vblank.
- Inconveniente menor: el `argv[0]` que ve el guest es la ruta del host, no `cdrom0:\SCES_508.78;1`. Hasta el selector no influye [H]; se revisará si el juego lo usa.

### 3.3 SDL3 e IronGS

- **SDL3:** no hace falta para el diagnóstico sin ventana; queda fijado en `deps.lock.json` (`release-3.4.22`) para cuando haya ventana y entrada. El runtime trae un host SDL2 opcional que **no** se compila (no se encuentra SDL2).
- **Interfaz con IronGS** (diseño; sin cambios en IronGS ni en el runtime): el GS del runtime y la API de IronGS se corresponden uno a uno.

| Runtime ps2-web-recomp | IronGS (`coregs::Renderer`) |
|---|---|
| `gif::transfer(path, data, qwc)` | `gif_transfer(path, bytes, qwc*16)` |
| `gs::write_privileged(addr, v)` / `read_privileged` | `write_privileged(addr, v)` (registros privilegiados y CSR) |
| Lectura LOCAL→HOST (`gs::read_image`) | `read_transfer_fifo(dst, bytes)` |
| SIGNAL / FINISH / LABEL (`gs::signal`) | `set_stream_event_handler` |
| `gs::vblank(start)` y campo entrelazado | `set_display_field(odd)`, `end_frame` / `present` |
| Escritura de pantalla | `attach_window` (SDL3 creará la ventana nativa) |

El punto de inserción será un sumidero de GS en el host. Esto se detalla en `DECISIONES_TECNICAS.md` §10.

---

## 4. F3.2: subsistemas PS2 (auditoría con actividad medida) [V]

Contadores de 600 fotogramas del arranque y el selector:

| Subsistema | Implementación existente (ps2-web-recomp) | Actividad observada | Estado |
|---|---|---|---|
| Memoria del EE | `memory.cpp` (RAM, scratchpad, regiones, PS2_WATCH) | 0 accesos no mapeados | Suficiente |
| DMA | `dmac.cpp` | Arranques: ch1 VIF1 = 1 783, ch2 GIF = 1 190, ch8 fromSPR = 17 816, ch9 toSPR = 15 420, ch0 VIF0 = 1 | Activo |
| **MFIFO** | `dmac.cpp` (D_CTRL.MFD, RBOR/RBSR, espera de VIF1) | **En uso**: ch8 llena el anillo de 0x100000–0x11xxxx (`.mfifo`) y VIF1 encadena con `tadr` dentro del anillo (trazado con `PS2_TRACE_DMA`) | Activo, sin fallos |
| VIF0 | `vif.cpp` | 4 MPG, una cadena desde 0x3095A0 (microcódigo VU0) | Activo |
| VIF1 | `vif.cpp` | 99 546 NOP, 30 295 STCYCL, 20 192/18 918 UNPACK, **18 MPG**, MSCAL/MSCNT | Activo |
| GIF | `gs/gif.cpp` | PATH2: 192 010 packed, 83 292 reglist, 89 598 image. PATH3: 2 378 packed. PATH1: 0 | Activo |
| GS | `gs/gs.cpp` + `raster.cpp` (software, solo diagnóstico) | 95 660 primitivas; `SetGsCrt` PAL entrelazado | Sustituto previsto: IronGS |
| VU0 | `vu_micro.cpp` | Microcódigo cargado por VIF0; `cfc2` observado | Activo |
| VU1 | `vu_micro.cpp` + `vu_jit.cpp` (JIT nativo) e intérprete | Un programa grabado (`C056DFA1FB56FF07_0010`) que contiene los 18 paquetes VU1 | Activo; AOT en F4 |
| IOP y SIF | `iop/cpu.cpp` (intérprete R3000), `iop/kernel.cpp`, `libs.cpp`, `sif.cpp` | IOPRP243 cargado del disco; 6 módulos del juego cargados; 0 instrucciones desconocidas; SIF sin paquetes pendientes | Activo |
| Temporizadores e interrupciones | `hw.cpp`, `kernel.cpp` (INTC, DMAC, vblank) | `AddIntcHandler`, `AddDmacHandler`×5, vblank a 50 Hz exactos | Activo |
| CDVD | `disc.cpp`, `iop/cdvd.cpp`, `cdvdfsv.cpp` | Lectura **directa de la ISO por ruta** (7 ficheros, 2 185 680 sectores); IOPRP y módulos leídos | Activo, sin copia de la ISO |
| IPU | `ipu/ipu.cpp` | Solo comandos de inicialización (0, 5, 6, 9); 0 sin implementar | Se medirá con los vídeos (F4/F5) |
| SPU2 | `iop/spu2.cpp` | Sound_Device_Library cargada; actividad de audio no medida (host sin audio) | Pendiente F5 |

**Conclusión:** el runtime fijado ya contiene todos los subsistemas que exige el camino de arranque. **No se ha reinventado ninguno.** Se ha comprobado lo ejercitado (arranque y selector), no la cobertura total.

---

## 5. F3.3: microprogramas VU (`tools/vu_overlays.py`) [V]

- **Autoridad: los 23 paquetes VIF MPG de `.vudata`** (EE 0x305E88–0x30A520, 17 672 B).
- Las 23 secciones `.DVP.overlay..*` suman los mismos bytes, pero quedan **fuera de los segmentos cargables** y **ningún paquete coincide byte a byte con ellas**. Sirven como mapa de nombres y direcciones VU. Esto corrige la lectura de F1 [H→V].

| Grupo (nombre DVP) | Paquetes | Destino | Carga observada |
|---|---|---|---|
| `55299` + `436315` (3 MPG para el bloque de 0x328) | 18 (VU 0x0000–0x3E90) | **VU1** (16 KiB) | Cadena DMA de VIF1 desde `tadr` 0x305E50 al arrancar. Los **18 están en la imagen VU1 grabada** en su dirección |
| `55283` | 4 (VU 0x0000–0x0EB8) | **VU0** (4 KiB) | Cadena de VIF0 desde 0x3095A0 hasta 0x30A310: 4 MPG |
| `435443` | 1 (440 B, VU 0x0000) | Desconocido | **No se carga** en arranque y selector [H: modo de juego] |

- Captura: `run_diag.py --vu-record` (`PS2_VU_RECORD`) graba cada programa VU1 nuevo (16 KiB más entrada) en `build/`.
- Traducción: `vu_overlays.py translate` ejecuta vurecomp dos veces: 3 ficheros, árbol `45609a9c…`, **IDÉNTICO**. No se integra en el build hasta capturar el conjunto completo en combate (F4); ahora mismo el JIT ejecuta VU1.
- No se ha aplicado ninguna optimización.

---

## 6. Recuperación desde GitHub [V]

Cierre de F3.0: `logs/recovery_test-20261205-161923.log`, de 16:19:23 a 16:24:10 (4 min 47 s), sin `insteadOf`. La ejecución anterior (`09cdd0e`, IronGS `737b4d8`, `logs/recovery_test-20261205-160703.log`) también pasó.

| Paso | Resultado |
|---|---|
| Clon de `https://github.com/Isaaki87/Tekken4NativeRecomp.git` con submódulos | `d6a11f06…` OK; IronGS `5aac648e…` OK |
| bootstrap, fetch_deps, ISO por ruta (verify y extract-elf) | OK |
| IronGS | **208/208** en serie |
| Árbol generado | `2d115344…` **MATCH** e IDENTICAL |
| SPIR-V | 38/38 **IDENTICAL** (`a45610fa…`) |
| `build_runtime.py` | `ps2run.exe` enlazado, 76 objetos traducidos |
| `run_diag.py --expect games/tekken4/diag.lock.json` | **MATCH**: 600 fotogramas, ciclos, 6 hashes de fotograma, 0 fallos y 0 misses |
| Rutas locales en lo versionado | 0 |
| Disco del clon | 260 949 113 B; directorio borrado |

---

## 7. Errores encontrados y corregidos (herramientas propias)

| Error | Corrección |
|---|---|
| `vu_overlays.py` (versión 1) buscaba los overlays en la VMA de la sección (0) y en las secciones DVP. Daba coincidencias espurias en desplazamientos impares por patrones repetidos | Reescrito sobre los paquetes MPG de `.vudata`, comparando en la dirección VU |
| Heredoc de Bash: `\n` y `\\` dentro de Python se colapsaron (cadena sin cerrar en `run_diag.py`) | Corregido con Edit; regla ya documentada en RELEVO |
| `cmake --build … -k 0` no es válido en CMake 4.4 | Se usa `-- -k 0` |

No hay errores pendientes en el runtime ni en el código generado.

---

## 8. Almacenamiento

| Medición | Valor |
|---|---|
| Línea base previa a F2 | 4 476 342 811 B |
| Cierre de F2 | 4 681 897 587 B |
| Cierre de F3 (salvo F3.0) | 4 742 265 561 B (+60,4 MB) |
| **Cierre de F3.0** | **4 742 845 922 B** (+0,58 MB: logs) |
| Desglose de `build/` | `runtime` 56,6 MB (`ps2run` y objetos), `irongs` 35,7 MB, `recomp` 4,9 MB, `vu` 0,02 MB (informes) |
| Temporales eliminados | `build/ci-win` (31 MB), `build/diag` (fotogramas y grabaciones VU), `build/vu/gen` (código VU generado), `deps/glslang-…-linux` (27 MB), build de WSL, script del scratchpad. Clones de recuperación borrados automáticamente. F3.0: salida temporal de la recuperación borrada; el MSI de LLVM solo existe en el runner (se borra tras extraerlo) |
| Libre en C: | 323,5 GB |

Nada protegido está versionado.
- `ps2run.exe`, `generated/`, `cache/` y `build/` están en `.gitignore`.
- Las imágenes de fotograma no se conservan.
- `diag.lock.json` solo contiene hashes.

---

## 9. Riesgos y tareas pendientes

| # | Tipo | Descripción |
|---|---|---|
| P1 | Resuelto [V] | F3.0: CI de IronGS en verde en Windows y Linux (§2) |
| R1 | Cobertura | Solo se ha ejercitado arranque más selector (600 fotogramas). Menús, combate, vídeos, audio y tarjeta no se han ejecutado: hace falta entrada (`--press`), lo que es F4 |
| R2 | Técnico | El GS de software es solo diagnóstico (unos 31 fps); la salida final será IronGS (Vulkan) mediante el sumidero de §3.3 |
| R3 | Técnico | El paquete VU `435443` no se ha cargado; el AOT de VU1 necesita captura en combate |
| R4 | Técnico | `argv[0]` del guest es la ruta del host [H: sin efecto hasta ahora] |
| R5 | Técnico | Linux y ARM64 del runtime y del juego, sin probar (F8/F9) |
| R6 | Jurídico | Sin cambios respecto a F2 (salvedad de sala limpia de CoreGS) |
| R7 | CI | Acciones con Node.js 20 obsoleto (`actions/checkout@v4`, `ilammy/msvc-dev-cmd@v1`): hoy solo aviso. Las pruebas de GPU de Windows se omiten en CI por falta de driver (ya era así); la cobertura de GPU la dan las ejecuciones locales 208/208 |

Tareas para F4 (no iniciadas):
- selección del modo en el menú con `--press`;
- trazas de menús y combate;
- captura completa de VU1 y AOT;
- sumidero de GS hacia IronGS con ventana SDL3;
- medición de IPU y SPU2.

---

## 10. Veredicto GO/NO-GO para la F4

**GO definitivo. F3 CERRADA.**

- Los criterios 1–7 se cumplen y están verificados:
  - código generado compilado y ejecutable enlazado;
  - entrada del guest alcanzada y verificada con trazas, determinista e idéntica al intérprete;
  - subsistemas identificados;
  - recuperación desde GitHub;
  - almacenamiento controlado.
- **F3.0 cerrada:** causa raíz identificada (Clang 20 del runner frente a la MSVC STL 14.52), corregida solo en el workflow de IronGS con LLVM 23.1.4 fijado por versión y hash. GitHub Actions pasa en **Windows y Linux** (run `47535488322`), y la recuperación completa desde GitHub (`d6a11f0` / IronGS `5aac648`) coincide con `diag.lock.json` y con la referencia.
- No se ha iniciado la F4 (necesita autorización), no se ha modificado el renderizador ni IronRender, no se han desactivado pruebas ni comprobaciones de la STL, la ISO no se ha duplicado y no se ha publicado nada protegido.
