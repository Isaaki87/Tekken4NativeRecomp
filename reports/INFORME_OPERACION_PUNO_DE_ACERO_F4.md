# Informe — Operación Puño de Acero, F4: primer combate nativo

**Estado: EN CURSO (no cerrada, sin GO).** Este informe se actualiza a medida que avanza la fase; el estado al minuto está en `docs/RELEVO.md`.

Marcas: [V] verificado con ejecución o medida; [H] hipótesis.

## 0. Resumen

- **Primer combate nativo [V]:** desde el arranque del ELF, con entrada determinista por guion, el juego llega a Arcade → selección de luchador → VS → carga de escenario → «READY?/FIGHT!» → combate en marcha (Kazuya vs Marduk y Paul vs Marduk, Stage 1), sin fallos.
- **Causa del bloqueo previo [V]:** fallo del runtime ps2-web-recomp `d8a0a45` en DMA ch9 (toSPR) en cadena con TTE: no escribía el tag en el scratchpad. Corregido con un parche propio fijado por hash (`patches/ps2-web-recomp/0001-…`, D-F4-1).
- **Determinismo [V]:** referencia de combate `games/tekken4/combat.lock.json`: MATCH en 3 ejecuciones recompiladas, con el intérprete del EE y con VU1 interpretado.
- **Pendiente para cerrar:** combate completo hasta fin de ronda/combate y vuelta al menú; varios escenarios; IDEC de la IPU; recuperación desde GitHub con las pruebas de combate; limpieza.

## 1. F4.1 Modos de vídeo [V]

| Modo | Entrada (fotograma:botón) | SetGsCrt | Ciclos/fotograma | Frecuencia |
|---|---|---|---|---|
| PAL50 | 150:cross 300:cross | (1, 3, 1) | 5 898 248 | 49,9999 Hz |
| PAL60 | 150:down 170:cross 260:left 280:cross | (1, 2, 1) | 4 915 284 | 59,999 Hz |
| Progresivo | 150:down 165:down 185:cross 260:left 280:cross | (0, 0x50, 1) | 4 915 284 | 59,999 Hz |

- El runtime da 60 Hz exactos a todo lo que no es modo 3 (`hw.cpp`); el hardware NTSC/480p es 59,94 Hz [H]. No se ha forzado ningún modo.
- Progresivo: actividad del guest idéntica a PAL60; el volcado 480p del GS de diagnóstico no decodifica DISPLAY (limitación del host).
- Arranque directo en progresivo: hoy solo por macro de entrada en el selector. La alternativa (parche sobre la variable del selector) está sin investigar.

## 2. F4.2 Recorrido hasta el combate [V]

Selector → aviso → namco → vídeo de introducción (IPU MPEG; se ve correctamente con el parche) → (Start) → dificultad (solo con tarjeta nueva en algunos recorridos) → Mode Select → Arcade → Choose Your Fighter → VS «Stage 1» → intros → READY?/FIGHT! (≈ fotograma 1860) → combate.

Causa del bloqueo en la carga de escenario (antes del parche):
1. El juego (0x257678–0x2576AC) copia una entrada de lista con ch9+TTE al SPR.
2. Lee el QWC del tag en SPR y lanza ch8 hacia el anillo MFIFO.
3. Sin el tag, el QWC era 1636 → basura en el anillo → VIF1 `unknown command` (con bit de interrupción) → espera eterna en 0x233210.

Descartado: EE (idéntico con el intérprete) y JIT de VU (idéntico interpretado).

## 3. F4.3 Determinismo y comparación con el intérprete [V]

| Referencia | Guion | Ejecuciones con MATCH |
|---|---|---|
| `diag.lock.json` (F3, regenerada D-F4-5) | — (600 fotogramas) | recompilado ×2, intérprete EE |
| `combat.lock.json` | `inputs/arcade_kazuya_stage1.txt`, 2400 fotogramas | recompilado ×3, intérprete EE `180000,2b0000`, `PS2_VU_INTERPRET=1` |
| `combat_paul.lock.json` | `inputs/arcade_paul_attack.txt`, 2400 fotogramas, J1 atacando | ver `docs/RELEVO.md` |

Se compara: fotogramas, ciclos del EE, hashes de 24 fotogramas, clases de fallo y fallos de traducción. No se comparan registros ni memoria completa: el runtime no lo expone sin instrumentación.

Cobertura: dos personajes de J1, un rival y un escenario, PAL50. **No se afirma equivalencia fuera de eso.**

## 4. F4.4 Microprogramas VU en combate [V]

- VU1: una sola imagen de 16 KiB (sha256 `ad6526bd…`) con 16 entradas. Contiene los 18 paquetes MPG VU1 de `.vudata` en su dirección.
- Frecuencia de entradas en 2,275 M llamadas:

| Entrada | Llamadas |
|---|---|
| 14A8 | 1,40 M |
| 32A0 | 455 k |
| 0298 / 0158 | 74 k |
| 1DC8 | 58 k |
| 0000 | 47 k |
| 2C68 | 47 k |
| 0328 | 44 k |
| 1BE8 | 30 k |
| 18C0 | 21 k |
| 1F68 | 19 k |
| 22B0 | 5 k |
| 1890 | 3 k |

- VU0: microcódigo cargado por VIF0 (4 paquetes); 962 MSCAL en combate.
- **Paquete 435443:** no se carga ni en el arranque ni en combate (Arcade Stage 1). [H] Lo usa otro modo (Tekken Force u otro).
- JIT: 100 % de las llamadas VU1 (no hay AOT enlazado). Equivalencia JIT/intérprete a nivel de sistema: MATCH (cbV).
- AOT: `vu_overlays.py translate` de las 16 entradas da 4 ficheros, árbol `7148e47c…`, idéntico ×2. No se integra y el JIT de producción no se toca.

## 5. F4.5 Subsistemas en combate [V]

Medido en `cb1`, del arranque al fotograma 2400:

| Subsistema | Actividad |
|---|---|
| DMA ch0 / ch1 / ch2 | 961 / 7 045 / 4 792 |
| DMA ch3 / ch4 (IPU) | 73 778 / 583 |
| DMA ch5–7 (SIF) | 0 (SIF por HLE) |
| DMA ch8 / ch9 | 646 692 / 283 068 |
| GIF PATH1 | 6,55 M tags packed (XGKICK de VU1) |
| GIF PATH2 | 429 k packed / 35 k reglist / 193 k image |
| GIF PATH3 | 12 k |
| GS | 8,98 M primitivas |
| IPU | BDEC/VDEC/FDEC OK (vídeo) |
| IOP | 6 módulos; 0 instrucciones desconocidas |
| CDVD | lectura directa de la ISO |
| Tarjeta de memoria | mcserv cargado; tarjeta nueva sin formatear |
| SPU2 | no medido: host sin audio |

**Problemas reales abiertos:**
- **IPU IDEC.** Las 124 IDEC fallan con `bad code` (cmd 0x10010000 → ECD). Sin diagnosticar.

**Limitaciones del host de diagnóstico** (no son fallos del juego):
- volcado 480p;
- sin audio;
- 6–30 fps de pared.

**Avisos del compilador (82):**
- 80 `-Wdeprecated-declarations` del CRT;
- 2 en `gs.cpp`;
- 0 en código generado.

Gravedad baja. Revisar `strncpy` en `state.hpp:40`.

## 6. F4.6 Interfaz GS e integración SDL3 (diseño, sin implementar)

La correspondencia de F3 §3.3 sigue vigente. Lo que el combate añade:

- **PATH1 domina** (6,55 M tags): el sumidero debe aceptar `gif::transfer(1, …)` desde XGKICK sin copias intermedias.
- **PATH3 y MFIFO:** se mantiene el orden de los paths que da el runtime; IronGS no reordena.
- **Lecturas de VRAM:** solo vía `read_transfer_fifo`. En el combate no se han observado transferencias LOCAL→HOST [H: a medir con traza].
- **SIGNAL/FINISH/LABEL y vsync:** el bucle de espera del juego depende de interrupciones DMAC (ch1/ch2), no del GS. Hay que conservar el orden «GS FINISH → interrupción» que ya modela el runtime.
- **SDL3:**
  - una ventana y un swapchain Vulkan de IronGS (`attach_window`);
  - el mando SDL3 se mapea a los 16 botones y 4 ejes de `--press` / `--axis`;
  - temporización por el vblank del guest (50/60 Hz), nunca por el refresco del monitor.

No se ha modificado IronGS ni se ha activado Vulkan.

## 7. F4.7 Publicación, recuperación y almacenamiento

Pendiente. Solo se versiona código propio, guiones de entrada, locks (hashes) y documentos. Nunca estados, fotogramas, microprogramas ni código generado.

## 8. Criterios de aceptación

| # | Criterio | Estado |
|---|---|---|
| 1 | Primer combate completo ejecutado | Parcial: ronda 1 completa (TIME UP → YOU LOSE → ronda 2) [V]; falta fin de combate y vuelta al menú |
| 2 | Modos de vídeo originales comprobados | Sí [V] |
| 3 | Determinismo de combate evaluado | Sí, con cobertura limitada [V] |
| 4 | Comparación con el intérprete documentada | Sí [V] |
| 5 | Microprogramas VU de combate inventariados | Sí para Arcade Stage 1 [V]; 435443 sin localizar |
| 6 | Subsistemas activos auditados | Sí; IDEC abierto |
| 7 | Problemas y limitaciones documentados | Sí (en curso) |
| 8 | Recuperación desde GitHub certificada | Pendiente |

**Veredicto: sin GO.** F4 sigue en curso.
