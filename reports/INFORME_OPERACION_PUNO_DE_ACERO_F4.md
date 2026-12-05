# Informe — Operación Puño de Acero, F4: primer combate nativo

**Estado: CERRADA. Veredicto: GO para F5** (F5 no iniciada: necesita la autorización del usuario).

Fecha: 2026-12-05. Redactado por Claude 1 (borrador) y Claude 2 (continuación y cierre). Marcas: [V] verificado con ejecución o medida; [H] hipótesis.

## 0. Resumen

- **Combate completo y vuelta al menú [V]:** desde la entrada del ELF y con un guion determinista, sin estados: Arcade → Kazuya contra Marduk (Stage 1) → ronda 1 (TIME UP, YOU LOSE) → ronda 2 (gana la CPU) → «CONTINUE?» 9…1 → GAME OVER (≈10900) → récords → Start → **Mode Select** (≈11300). Referencia `games/tekken4/combat_full.lock.json`: MATCH en dos ejecuciones recompiladas simultáneas (fullA escribe el lock, fullB es la réplica; 11 500 fotogramas, 67 829 810 324 ciclos, 46 hashes, 0 fallos, 0 fallos de traducción).
- **Entrada activa del jugador [V]:** Paul contra Marduk con J1 atacando. MATCH en las 4 ejecuciones de certificación (además de la de referencia). Control negativo sin entrada en combate: fotogramas idénticos hasta el 1900 y distintos desde el 2000. En el 2400, Marduk tiene ≈60 % de vida con entrada y el 100 % sin ella.
- **Segundo escenario [V]:** Practice, Kazuya contra Paul en el escenario de calle, con J1 caminando y golpeando (contador DAMAGE activo). `practice.lock.json`: MATCH ×4.
- **IPU IDEC [V]:** las 124 IDEC fallidas eran las vistas previas de Mode Select. El runtime no reconocía el código de inicio que sigue al último incremento de dirección de macrobloque. Corregido con el parche 0002: 0 errores. Impacto visible: ninguno, porque la salida ya era completa; fallaba la terminación (ECD y sin interrupción de fin). Nueva clase de fallo `ipu_bad_code`.
- **Referencias tras la corrección [V]:** F3 `diag.lock.json`, `combat.lock.json` y `combat_paul.lock.json` dan MATCH sin regenerarse (mismos ciclos y hashes). **Ningún valor de un lock certificado ha cambiado.** Solo se ha añadido el campo de metadatos `script`.
- **Recuperación desde GitHub [V]:** `recovery_test.py` sobre `3286525`: OK en 10 min. Parches 0001 y 0002 aplicados por `fetch_deps` y verificados. IronGS 208/208, traducción MATCH, SPIR-V idéntico (38). `diag`, `combat`, `combat_paul` y `practice` MATCH. 0 rutas locales, 261 MB, directorio borrado.
- **Almacenamiento:** 4 830 216 842 B al cierre (≈4,50 GiB, de ellos 4,48 GB de la ISO). Pico durante la fase ≈5,5 GB. Temporales borrados.

## 1. F4.1 Modos de vídeo [V]

| Modo | Entrada (fotograma:botón) | SetGsCrt | Ciclos/fotograma | Frecuencia |
|---|---|---|---|---|
| PAL50 | 150:cross 300:cross | (1, 3, 1) | 5 898 248 | 49,9999 Hz |
| PAL60 | 150:down 170:cross 260:left 280:cross | (1, 2, 1) | 4 915 284 | 59,999 Hz |
| Progresivo | 150:down 165:down 185:cross 260:left 280:cross | (0, 0x50, 1) | 4 915 284 | 59,999 Hz |

- El runtime da 60 Hz exactos a todo lo que no es modo 3 (`hw.cpp`). El hardware NTSC/480p es 59,94 Hz [H]. No se ha forzado ningún modo.
- Progresivo: la actividad del guest es idéntica a PAL60. El volcado 480p del GS de diagnóstico no decodifica DISPLAY (limitación del host).

## 2. F4.2 Recorridos [V]

**Arcade:** selector → aviso → namco → vídeo de introducción (IPU MPEG) → (Start) → dificultad → Mode Select → Arcade → Choose Your Fighter → VS «Stage 1» → intros → READY?/FIGHT! (≈1860) → combate.

**Fin de combate y vuelta al menú** (guion `arcade_kazuya_full.txt`, sin entrada en combate):

| Fotograma (≈) | Evento |
|---|---|
| 5550 | Ronda 1: reloj a 00, «TIME UP» |
| 5700 | «YOU LOSE» |
| 5850 | Ronda 2: «FIGHT!» |
| 9450 | Fin de la ronda 2 a favor de la CPU (reloj 00) |
| 9900–10850 | «CONTINUE? 9 … 1» (sin pulsar) |
| 10900 | «GAME OVER» |
| 11000–11250 | Récords de Time Attack y Best Survivors (atracción) |
| 11250 | Start |
| 11300 | **Mode Select** (cursor en Arcade) |

- Con otro Start empieza una nueva partida de Arcade (Choose Your Fighter). Verificado en la cadena de estados `endH`: 11 940 fotogramas, 0 fallos.

**Practice** (`practice_kazuya_paul.txt`):
1. Mode Select → cuatro veces abajo (VS Battle se salta) → Practice.
2. J1: Kazuya. Rival: tres a la derecha = Paul.
3. Selector de escenario: rota solo; en el fotograma 1520 queda el de calle.
4. «Command List» (se cierra con Start).
5. Combate contra Paul (maniquí): J1 avanza y ataca.

**Causa del bloqueo previo** (parche 0001, D-F4-1): DMA ch9 (toSPR) en cadena con TTE no escribía el tag en el SPR. El juego leía el QWC equivocado → basura en el anillo MFIFO → VIF1 `unknown command` → espera eterna.

## 3. F4.3 Determinismo y comparación con el intérprete [V]

Todas las ejecuciones parten de la entrada del ELF, sin estados.

| Referencia | Guion | Fotogramas | Ciclos del EE | Ejecuciones con MATCH |
|---|---|---|---|---|
| `diag.lock.json` (F3) | — | 600 | 3 538 947 437 | recompilado ×2, intérprete EE; **con 0002**: recompilado y recuperación |
| `combat.lock.json` | `arcade_kazuya_stage1.txt` | 2400 | 14 155 789 385 | recompilado ×3, intérprete EE, VU1 interpretado; **con 0002**: recompilado y recuperación |
| `combat_paul.lock.json` | `arcade_paul_attack.txt` (J1 ataca) | 2400 | 14 155 790 758 | cp2, cp3, intérprete EE, VU1 interpretado (además de cp1, la de referencia); **con 0002**: recompilado y recuperación |
| `practice.lock.json` | `practice_kazuya_paul.txt` (J1 ataca) | 2400 | 14 155 787 622 | pc2, pc3, intérprete EE, VU1 interpretado (además de pr1, la de referencia, con 0002); recuperación |
| `combat_full.lock.json` | `arcade_kazuya_full.txt` | 11 500 | 67 829 810 324 | fullA (referencia) + fullB (réplica simultánea): fotogramas, ciclos y fallos idénticos. Sin intérprete: a ≈3,5 fps costaría ≈1 h más; la equivalencia con el intérprete está certificada en los primeros 2400 fotogramas del mismo recorrido (`combat.lock.json`) |

- Intérprete EE: `--interp-range 180000,2b0000`.
- VU1 interpretado: `PS2_VU_INTERPRET=1` (JIT frente a intérprete).
- Se compara: número de fotogramas, ciclos del EE, hashes de los fotogramas volcados, todas las clases de fallo y los fallos de traducción.
- La cadena de estados (`vs.state` → `mid.state` → `end3000.state` → `endH`) y la ejecución desde el arranque: 16 de 17 fotogramas comunes idénticos (5250–11000). El 11250 difiere porque en la cadena el Start cayó en el 11240 (relativo a `end3000.state`, que está en el 8240), no en el 11250. Es decir, guardar y cargar estados es exacto.

**Cobertura certificada:**
- J1: Kazuya y Paul en Arcade, y Kazuya en Practice.
- Rivales: Marduk (CPU) y Paul (maniquí).
- Escenarios: Stage 1 de Arcade y la calle de Practice.
- PAL50, con un Arcade completo hasta el final de la partida.

**No se afirma equivalencia fuera de eso:** otros modos, Stage 2+, PAL60/480p en combate o 2 jugadores.

## 4. F4.4 Microprogramas VU en combate [V]

- **VU1:** una imagen de 16 KiB (sha256 `ad6526bd…`) con 16 entradas. Contiene los 18 paquetes MPG VU1 de `.vudata`.
- **Frecuencia de llamadas** (total 2,275 M):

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

- **Candidatas prioritarias para F7 (D-F4-8). No se optimizan en F4:**

| Entrada | Paquete MPG | Tamaño | Llamadas |
|---|---|---|---|
| `14A8` | 0x307218 | 0x3E8 B = 125 instrucciones | 61,5 % |
| `32A0` | 0x308C68 | 0x960 B = 300 instrucciones | 20 % |

  - Juntas suman el 81,5 % de las llamadas VU1.
  - [H] Transformación y XGKICK de mallas: PATH1 domina el GIF.
- **VU0:** 4 paquetes por VIF0; 962 MSCAL en combate.
- **Paquete 435443:** no se carga ni en el arranque ni en Arcade Stage 1 [H: otro modo]. Practice no se ha grabado con `--vu-record`.
- **JIT y AOT:**
  - VU1 va por JIT en el 100 % de las llamadas.
  - JIT e intérprete son equivalentes a nivel de sistema en las tres referencias de 2400 fotogramas.
  - El AOT de las 16 entradas es determinista (árbol `7148e47c…`), pero no se integra.

## 5. F4.5 Subsistemas en combate [V]

Medido en `cb1`, del arranque al fotograma 2400:

| Subsistema | Actividad |
|---|---|
| DMA ch0 / ch1 / ch2 | 961 / 7 045 / 4 792 |
| DMA ch3 / ch4 (IPU) | 73 778 / 583 |
| DMA ch5–7 (SIF) | 0 (SIF por HLE) |
| DMA ch8 / ch9 | 646 692 / 283 068 |
| GIF PATH1 | 6,55 M tags packed |
| GIF PATH2 | 429 k packed / 35 k reglist / 193 k image |
| GIF PATH3 | 12 k |
| GS | 8,98 M primitivas |
| IPU | BDEC/VDEC/FDEC OK; IDEC OK con el parche 0002 |
| IOP | 0 instrucciones desconocidas |
| CDVD | lectura directa de la ISO |
| SPU2 | no medido: host sin audio |

### 5.1 IPU IDEC (D-F4-6) [V]

**Qué son.** `cmd 0x10010000`: QSC 1, sin DTD, salida RGB32. CTRL `0x00600000`: tabla VLC intra 1, cuantificación no lineal, MPEG-2. Hay 124 en cada paso por el menú: son las vistas previas de 240×176 de Mode Select (15 × 11 = 165 macrobloques).

**Método.**
1. Compilación de laboratorio aparte (`build/ipulab`, ya borrada) con volcado del flujo de entrada (`PS2_IPU_DUMP`). El árbol fijado se restauró en el acto.
2. Reanálisis en Python con las tablas VLC del propio runtime.

**Causa.**
- Las 124 fallan en el macrobloque 166.
- Tras el macrobloque 165, el flujo trae `1` (incremento de dirección), relleno de ceros hasta el byte y `0x000001B0`.
- El runtime solo buscaba el código de inicio antes del MBAI. Leía el MBAI e intentaba otro `macroblock_type` sobre ceros → `BadCode`.

**Impacto real.**
- Salida completa antes y después: 1 309 440 qwords = 124 × 165 × 64. Fotogramas del menú idénticos.
- El error era de terminación: CTRL con ECD en lugar de SCD, y `busy` a 0 sin la interrupción INTC 8.
- En las ventanas medidas, el juego no depende de ello: las referencias de combate dan los mismos ciclos con y sin la corrección.

**Corrección.**
- Tras el MBAI, si siguen 8 bits a cero, se alinea al byte y se termina como con un código de inicio (9 líneas en `ipu.cpp`).
- Se versiona como `patches/ps2-web-recomp/0002-…`, fijado por SHA-256 y aplicado automáticamente.
- Se deriva solo del flujo observado; no se ha consultado código GPL.

**Clasificación.** `ipu_bad_code` es una clase de fallo de `run_diag` (D-F4-7). Hoy da 0 en todas las ejecuciones.

**Otros avisos.** Los 82 avisos del compilador son de gravedad baja: 80 `-Wdeprecated-declarations` del CRT y 2 en `gs.cpp`. Queda revisar `strncpy` de `state.hpp:40`.

## 6. F4.6 Interfaz GS e integración SDL3 (diseño, sin implementar)

La correspondencia de F3 §3.3 sigue vigente. Lo que añade el combate:

- **PATH1** domina: el sumidero debe aceptar `gif::transfer(1, …)` sin copias.
- **Orden de paths:** se conserva el que da el runtime con MFIFO; IronGS no reordena.
- **Lecturas de VRAM:** solo por `read_transfer_fifo`.
- **Interrupciones:** se respeta el orden «GS FINISH → interrupción».
- **SDL3:**
  - Una ventana y un swapchain Vulkan de IronGS.
  - El mando se mapea a los 16 botones y 4 ejes de `--press`/`--axis`. Hoy el runtime solo admite el mando 1.
  - Temporización por el vblank del guest.

No se ha modificado IronGS, no se ha activado Vulkan y no se ha iniciado F5.

## 7. F4.7 Publicación, recuperación y almacenamiento

- **GitHub (privado):** `Isaaki87/Tekken4NativeRecomp` `main` = `3286525` (código, parches y locks; recuperación certificada) + commit de documentación y `combat_full.lock.json` de cierre. IronGS sin cambios (`5aac648`).
- **Qué se publica:** código propio, parches, guiones, locks (solo hashes) y documentos. Nunca estados, fotogramas, microprogramas ni código generado.
- **`recovery_test.py` (D-F4-9), pasos:**
  1. Clona el repositorio.
  2. Comprueba que `fetch_deps` aplicó cada parche fijado (SHA-256 y `git apply --reverse --check`).
  3. Compila IronGS con las pruebas completas.
  4. Regenera la traducción y la compara con su lock.
  5. Enlaza el runtime y reproduce el lock F3.
  6. Reproduce en paralelo las tres referencias de combate.
  7. Busca rutas locales y mide el disco.
- **Resultado:** OK (`logs/recovery_test-20261205-183743.log`, 10 min). Parches APPLIED (verified), 208/208, árbol `2d115344…` MATCH, SPIR-V `a45610fa…` idéntico, 4 locks MATCH, 0 rutas locales, 261 070 153 B, borrado. `combat_full.lock.json` (≈50 min de reproducción) no entra en la prueba por defecto, para respetar campañas cortas.
- **Almacenamiento:** Total 4 830 216 842 B (cierre de F3.0: 4 742 845 922 B; +87 MB). Desglose: ISO 4 476 272 690; `build/` 181,7 MB (runtime 57, irongs 35,7, recomp 4,9, `skip.state` y `vs.state` 84, ignorados por Git y con memoria del juego); `deps/` 133,9 MB; `generated/` 20,9 MB; `cache/` 2,0 MB; `logs/` 8,8 MB; `.git` 0,6 MB. Borrado: la compilación de laboratorio `build/ipulab` (153 MB, con volcados IPU), todo `build/diag` (≈0,5 GB de fotogramas y estados intermedios), `after_logo.state`, las salidas `.out`, los scripts de certificación y 4 logs de trazas exploratorias (22 MB). Por debajo del objetivo de 15 GB. Nota: la campaña `combat_full` duró ≈55 min, por encima de la norma de 30 min (el combate va a ≈3,5 fps en el GS por software); no se repetirá por inercia.

## 8. Criterios de aceptación

| # | Criterio | Estado |
|---|---|---|
| 1 | Combate completo hasta el fin y vuelta al menú | Sí [V]: desde el arranque, sin estados, hasta GAME OVER y Mode Select; `combat_full.lock.json` MATCH ×2 |
| 2 | Modos de vídeo originales comprobados | Sí [V] |
| 3 | Determinismo de combate evaluado | Sí [V]: 4 referencias de combate y la F3, MATCH en todas las réplicas |
| 4 | Comparación con el intérprete documentada | Sí [V]: EE y VU1 en las tres referencias de 2400 fotogramas |
| 5 | Microprogramas VU de combate inventariados | Sí para Arcade Stage 1 [V]; 435443 sin localizar (no bloquea) |
| 6 | Subsistemas activos auditados | Sí [V]; IDEC diagnosticado y corregido |
| 7 | Problemas y limitaciones documentados | Sí (§9) |
| 8 | Recuperación desde GitHub certificada, con parches automáticos | Sí [V]: `recovery_test.py` OK con parches automáticos y 4 locks |

Prioridades del relevo:
1. Combate completo y vuelta al menú: Sí [V]: desde el arranque, sin estados, hasta GAME OVER y Mode Select; `combat_full.lock.json` MATCH ×2.
2. Paul con entrada activa: sí.
3. Otros escenarios: sí (Practice).
4. Investigar IDEC: sí.
5. IPU en la clasificación: sí.
6. Repetir las referencias F3 y F4: sí.
7. 14A8 y 32A0 para F7: sí.
8. Recuperación desde GitHub: Sí [V]: `recovery_test.py` OK con parches automáticos y 4 locks.
9. Almacenamiento: sí.
10. Documentos: sí.

## 9. Limitaciones y riesgos abiertos

- **Sin audio:** SPU2 no medido; el host de diagnóstico no tiene audio. Corresponde a F5.
- **480p:** el GS de diagnóstico no vuelca el progresivo. Se verificará con IronGS.
- **Paquete VU 435443:** sin localizar (Tekken Force u otro modo [H]).
- **Entrada:** solo hay entrada en el mando 1, así que VS Battle (2J) queda sin cubrir.
- **Cobertura de combate:**
  - El rival de Practice es un maniquí.
  - La Stage 2+ de Arcade no se ha alcanzado: hay que ganar con un guion.
- **60 Hz:** el runtime modela 60 Hz exactos frente a los 59,94 Hz del hardware NTSC [H]. A revisar con el pacer en F5.
- **Velocidad:** 4–13 fps de pared en el host de diagnóstico (GS por software). No representa el rendimiento final.

## 10. Veredicto

**GO para F5.**

- Se cumplen los 8 criterios de aceptación y las 10 prioridades del relevo.
- Las limitaciones de §9 no bloquean F5; varias son objetivos de F5–F7.
- F5 (sonido y vídeo) no se ha iniciado: necesita la autorización del usuario.
- No se ha activado Vulkan.
- IronGS e IronRender siguen intactos.
- Ningún valor de una referencia certificada ha cambiado.
