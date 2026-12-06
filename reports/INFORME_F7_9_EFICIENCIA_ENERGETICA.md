# Informe F7.9 — «Vértigo de Acero: eficiencia energética»

Operación Puño de Acero, Tekken 4 Native Recomp. Fecha: 2026-12-06. Autor: Claude 1, relevo de Claude 2.

**Objetivo:** 60 fps estables en la ROG Ally X con batería y el perfil manual de 13 W, sin perder fidelidad gráfica, audio, modo progresivo ni equivalencia de la simulación.

**Marcas:**
- [V]: verificado por medición o prueba en este trabajo.
- [H]: hipótesis o estimación sin medición directa.

## 0. Resumen

- **Auditoría** [V]: hay 4 de los 5 ZIP pedidos. Falta `results_turbo_ac(1).zip` (17 W con cargador), y no está en ninguna ruta del proyecto.
  - Con cargador, 13 W y Turbo rinden igual (`480p_max` 67,7 frente a 67,6 fps): con cargador el perfil no limita la pelea 480p.
  - Con batería y 13 W: 52,3 fps, 19,13 ms de trabajo. Las partes suben de forma desigual (resto EE+VIF+DMA +41 %, hilo GS +65 %) mientras el reloj efectivo de CPU baja solo un 5,6 %.
  - [H] Con batería, la plataforma penaliza el tráfico de memoria (estados de energía de memoria/fabric), no solo el reloj de núcleo.
- **Dos optimizaciones exactas certificadas y publicadas:**
  - G1, parche 0012: el hilo GS deja de recorrer los datos GIF por el GS de software cuando IronGS es el único rasterizador. Hilo GS ocupado −12 %.
  - E1, parche 0013: avance en forma cerrada de los bucles de sondeo de temporizador del EE. Trabajo de la pelea −7 %, fps +7,6 %.
- **Kit nuevo en el banco** (480p sin limitador, frente al ejecutable del kit F7.7B en la misma sesión) [V]:

  | métrica | F7.7B | F7.9 | cambio |
  |---|---:|---:|---:|
  | `480p_max` | 66,4 fps | 73,5 fps | +10,7 % |
  | trabajo | 15,06 ms | 13,60 ms | −9,7 % |
  | `480p_ritmo` P99 | 19,3 ms | 16,0 ms | |
  | fotogramas >16,67 ms | 31,5 | 2 | |
  | CPU del proceso a 60 Hz | 76–102 % | 62–64 % | |

- **13 W con batería no está demostrado.** Proyección [H]: 19,13 ms × 0,903 ≈ 17,3 ms, todavía por encima de 16,667 ms. Solo la campaña física lo decide; el kit F7.9 está preparado.
- **Recomendación:** GO CONDICIONADO para cerrar F7 en v0.1.0, tras la campaña física (sección 9).

## 1. Punto de partida

- Commits de partida:
  - proyecto `d47166c` (F7.7B);
  - IronGS sin cambios en F7.9 (el último de F7.7B, `c7f7e58`, IN-544).
- Documentos leídos: ESTADO, DECISIONES, RELEVO y HOJA.
- Se conserva todo el avance de Claude 2: parches 0001–0011, AOT de VU1, flags perezosos, `vfix`, hilo GS, audio por defecto y kit F7.7B.
- Referencia del banco (RTX 4080S, 16 procesadores lógicos; pelea 480p sin limitador, 3 ejecuciones):
  - 64,1 / 64,6 / 64,0 fps;
  - trabajo 15,5 ms: VU1 7,1, resto 6,3, IOP 0,72, SPU2 0,52;
  - hilo GS ocupado ≈11,1 ms.

## 2. Auditoría de los ZIP

Herramienta nueva: `tools/f79_audit.py` (versionada).
- Solo cuenta los fotogramas de pelea.
- Da por perfil: P50/P95/P99/P99.9 y peor fotograma, tiempos exclusivos del hilo de emulación (VU1, VU0, IOP, SPU2, resto = EE+VIF+DMA), hilo GS, GPU, espera del hilo de emulación (lag), subdesbordamientos y telemetría (reloj efectivo, núcleo más cargado, 3D de la GPU, temperatura, descarga de batería).
- Salidas en `build/f79/audit4.{txt,json,csv}` (locales).

Cómo leer el perfil:
- El perfil se identifica por el **esquema de energía medido** en `system.json`, no por la etiqueta del usuario.
- La etiqueta no prueba el límite de potencia efectivo, y Windows no expone el PPT/TDP real del APU. No se inventa.
- La única potencia medida es la **descarga de la batería**: es el consumo de **toda la consola** (APU, pantalla, memoria, ventilador). No es la potencia del APU ni el límite del perfil.

### 2.1 Pelea 480p (`480p_max`, sin presentación; 3 rondas)

| ZIP (etiqueta del usuario) | esquema medido | batería | fps | trabajo medio | P50/P95/P99/P99.9/peor (ms) | VU1 | IOP | SPU2 | resto EE+VIF+DMA | hilo GS | GPU | reloj efectivo / núcleo máx. | descarga |
|---|---|---|---:|---:|---|---:|---:|---:|---:|---:|---:|---|---|
| `results_turbo.zip` (Turbo) | Turbo | sí (82 %) | 60,49 | 16,55 | 16,8/18,5/19,7/23,5/24,2 | 7,41 | 0,82 | 0,55 | 7,77 | 12,81 | 6,51 | 2206 / 2601 MHz | 13,3 W |
| `results_turbo_ac.zip` (Turbo, cargador) | Performance | no | 67,59 | 14,80 | 14,9/16,8/18,1/19,3/19,5 | 7,13 | 0,69 | 0,49 | 6,48 | 9,18 | 5,25 | 3271 / 3279 MHz | — |
| `results_w13_ac.zip` (13 W, cargador) | Silent | no | 67,69 | 14,77 | 14,8/16,7/18,2/19,9/20,4 | 7,17 | 0,68 | 0,49 | 6,43 | 9,01 | 5,25 | 2658 / 2754 MHz | — |
| `results_w13_bateria.zip` (13 W, batería) | Silent | sí (98 %) | 52,28 | 19,13 | 19,1/23,0/27,7/48,0/51,7 | 8,54 | 0,91 | 0,62 | 9,06 | 14,84 | 6,77 | 2510 / 2606 MHz | 11,1 W |
| `results_turbo_ac(1).zip` (17 W, cargador) | **falta** | — | — | — | — | — | — | — | — | — | — | — | — |

VU0 de microprograma: 0 en todos. Tekken solo usa macros VU0, que cuentan dentro del EE.

### 2.2 Pasadas a ritmo (60 Hz con audio, `480p_ritmo`)

| perfil | fps | trabajo medio | P99 / P99.9 / peor (ms) | fotogramas >16,67 ms (de 501) | subdesbordamientos |
|---|---:|---:|---|---:|---:|
| Turbo, batería | 58,50 | 16,47 | 19,8 / 21,4 / 22,0 | 195 | 0 |
| Turbo, cargador | 59,93 | 14,96 | 16,8 / 20,3 / 21,8 | 7,7 | 0 |
| 13 W, cargador | 59,92 | 15,14 | 17,1 / 18,6 / 19,1 | 8,7 | 0 |
| 13 W, batería | 52,38 | 18,90 | 29,4 / 45,2 / 47,2 | 338 | 0 |

Las cifras preliminares de ChatGPT coinciden con las medidas en todos los perfiles presentes. La de 17 W no se puede comprobar sin su ZIP.

| perfil | ChatGPT (`max` / `ritmo`) | medido |
|---|---|---|
| Turbo, batería | 60,50 / 58,51 | 60,49 / 58,50 |
| Turbo, cargador | 67,58 / 59,96 | 67,59 / 59,93 |
| 13 W, cargador | 67,72 / 59,92 | 67,69 / 59,92 |
| 13 W, batería | 52,31 / 52,39 | 52,28 / 52,38 |

- **Audio:** 0 subdesbordamientos en todas las pasadas de todos los ZIP.
- **Simulación:** MATCH en todas las pasadas (`kit_report`: fotogramas y ciclos frente al lock Vulkan).
- **Presentación:** el ≈60 de `480p_libre` es el límite de la presentación (D-F7-16), no del emulador.
- **Hilo de presentación** (`480p_hilo`): no mejora en ningún perfil, así que sigue desactivado por defecto.

### 2.3 Por qué los perfiles enchufados rinden igual [V]

- Con cargador, 13 W y Turbo dan el mismo trabajo (14,77 frente a 14,80 ms) aunque Windows informa 2658 frente a 3271 MHz efectivos.
- La pelea usa ≈1,45 núcleos: el hilo de emulación y el hilo GS.
- Con dos núcleos activos, el APU no llega al límite de potencia de ninguno de los dos perfiles. El trabajo lo marca la latencia de memoria y de caché, no el reloj máximo.
- El contador de reloj efectivo de Windows (`% Processor Performance` × base) no es fiable para un solo hilo: promedia todos los núcleos.

### 2.4 Diagnóstico de la pérdida con batería

Paso de cargador a batería, con el mismo perfil (13 W, esquema Silent):

| parte | cargador (ms) | batería (ms) | cambio |
|---|---:|---:|---:|
| VU1 (cálculo en registros, poca memoria) | 7,17 | 8,54 | +19 % |
| IOP | 0,68 | 0,91 | +34 % |
| SPU2 | 0,49 | 0,62 | +27 % |
| resto EE+VIF+DMA (mucho acceso a memoria y E/S) | 6,43 | 9,06 | **+41 %** |
| hilo GS (recorre los paquetes GIF y copia datos) | 9,01 | 14,84 | **+65 %** |
| GPU | 5,25 | 6,77 | +29 % |
| reloj efectivo informado | 2658 MHz | 2510 MHz | −5,6 % |

- Turbo con batería → 13 W con batería, en cambio, sube todo por igual (≈+16 %): es el efecto puro del reloj.
- **Conclusión [V en los datos, H en la causa]:** con batería no solo baja el reloj de núcleo. Lo que más castiga es el código con más tráfico de memoria. Encaja con un estado de energía de memoria/fabric más bajo con batería, que los ZIP no permiten medir (no hay contador de reloj de memoria en Windows).
- **Consecuencia:** conviene reducir trabajo y tráfico de memoria, sobre todo en el resto del EE y en el hilo GS. Con batería, el hilo GS (14,8–15,9 ms) también estaba cerca del límite.
- **Temperatura:** 43,8–51,4 °C según la zona térmica de Windows. No hay estrangulamiento térmico: la temperatura es más baja con batería.

## 3. Investigación y candidatos

### 3.1 Perfil del banco (muestreo del hilo de emulación desde el fotograma 1900)

- VU1 AOT: 40 %.
- EE: 29 %, de ello macros VU0 ≈17 % (`maddbc` 7,6, `macro_flags` 4,2).
- `hw`: 6,2 %. VIF: 5,9 %. SPU2: 3,8 %.

Muestreo nuevo del hilo GS (`T4_SAMPLE_GS`):
- 25 % de espera.
- ≈11 % en el recorrido `gif::render` → `gs::kick` del GS de software, que nadie usa con IronGS.

### 3.2 Aceptados

| id | qué | evidencia | resultado | decisión |
|---|---|---|---|---|
| G1 | Parche 0012: `gs::render_walk_needed()`. Con IronGS solo, `gif::render` sale tras el observador. `PS2_GS_WALK=1` fuerza el recorrido (A/B y control). | 11 % del hilo GS | Hilo GS ocupado 11,11 → 9,78 ms (−12 %, rangos sin solapar, 3+3 en un mismo binario); emulación −1,1 % (ruido); simulación MATCH 6/6 | GO, D-F7-17 |
| E1 | Parche 0013: el traductor reconoce `lw; slti/sltiu; bne` hacia sí mismo y llama a `hw::spin_wait_timer`. Este salta en forma cerrada las vueltas de sondeo de `T*_COUNT` que seguro vuelven sin llegar a un punto de interrupción. | 34 978 569 lecturas de `T0_COUNT` en 500 fotogramas, todas del bucle 0x00196C98 (7 ciclos por vuelta), ≈1,3 ms por fotograma | Trabajo 17,05 → 15,86 ms (−7 %), fps +7,6 %, resto EE −11,8 %; E1 gana las 3 parejas; simulación MATCH 6/6; `hw` pasa del 6,2 % al 0,3 % de las muestras | GO, D-F7-18 |

E1 es exacto por construcción y por prueba:
- `tests/timer_spin_test.cpp`: 400 000 estados aleatorios, que incluyen:
  - los 4 temporizadores y los 4 divisores (incluido HBLANK);
  - temporizadores parados;
  - cuentas junto a 0xFFFF;
  - eventos vencidos o dentro del tramo;
  - costes de 1 a 400 y presupuestos de hasta 300 000.
- El bucle original y la versión con avance dan 0 diferencias en salida, último valor leído y presupuesto final.
- Control negativo (saltar una vuelta más): detectado en 21 820/21 820.

### 3.3 Rechazados o descartados

- **MAC/STATUS de las macros VU0 por bloque:** descartado sin implementar.
  - Los bits pegajosos de STATUS acumulan cada resultado. El EE tiene 1 lector de STATUS y 4 de MAC (`cfc2`).
  - Quitar el cálculo exige un análisis interprocedural: no es exacto bloque a bloque.
- **Vectorizar las macros VU0:** ya rechazado en D-F7-9. No se repite: no hay datos nuevos (distribución de operandos y máscaras).
- **Otros bucles de sondeo (CHCR de DMA):** D8 CHCR se lee 0,88 M veces en 500 fotogramas, ≈1 760 por fotograma, unos 35 µs. Sin beneficio medible.
- **Hilo de presentación por defecto:** los ZIP lo confirman neutro o peor (sección 2.2).
- **PGO, LTO u orden de funciones:** sin una hipótesis medible nueva (la línea PGO ya se cerró sin beneficio), no se abre.

### 3.4 Líneas agotadas o abiertas (perfil final, G1+E1)

| línea | peso | estado |
|---|---:|---|
| VU1 AOT (4 programas: 15,9 / 9,6 / 8,5 / 6,9 %) | 44 % | Ya optimizada en F7.4–F7.6: flags perezosos, mezclas de carriles, `vfix`. Lo siguiente sería asignar registros por programa: es una reescritura de `vurecomp`, fuera del alcance de F7.9. |
| macros VU0 (`maddbc` 8,5 %, `macro_flags` 3,9 %) | ≈12 % | Cerrada: D-F7-9 y 3.3. |
| intérprete VIF `run` | 4 % | Abierta; ≈0,55 ms. `unpack_fast` ya está especializado. |
| mezcla SPU2 | 4 % | Abierta; ≈0,55 ms. Cualquier cambio exige equivalencia bit a bit del audio. |
| `hw` | 0,3 % | **Agotada** por E1. |

## 4. Antes / después en el banco [V]

| medida | F7.7B (kit anterior) | F7.9 (G1+E1) |
|---|---:|---:|
| `480p_max`, pelea (kit, misma sesión, 2 rondas) | 66,44 fps (65,1 / 67,8) | **73,53 fps** (73,3 / 73,8) |
| trabajo medio | 15,06 ms | **13,60 ms** |
| trabajo P99 / P99.9 / peor | 19,95 / 22,7 / 24,0 ms | 15,3 / 17,2 / 18,2 ms |
| resto EE+VIF+DMA | 6,95 ms | 5,68 ms |
| `480p_ritmo`, fps | 59,64 | 59,97 |
| `480p_ritmo` P99 del fotograma | 21,6 / 17,2 ms | 17,3 / 17,1 ms |
| fotogramas >16,67 ms de trabajo (`480p_ritmo`) | 42 / 21 | 3 / 1 |
| CPU del proceso a 60 Hz (`480p_ritmo`) | 102 % / 76 % | **62 % / 64 %** |
| `pal50_ritmo` | — | 50,00 fps, trabajo 10,1 ms |
| simulación / subdesbordamientos | MATCH / 0 | MATCH / 0 |

Proxies de afinidad (máscara de proceso; pelea 480p sin limitador; 2 ejecuciones por lado):

| máscara | F7.7B fps | G1+E1 fps | cambio |
|---|---:|---:|---:|
| 2C4T | 64,6 / 64,2 | 68,6 / 68,9 | +6,8 % |
| 4C4T | 66,9 / 67,4 | 71,6 / 73,4 | +8,0 % |

Objetivos sobre el trabajo de la pelea en el banco:
- 16,667 ms: cumplido en el banco (13,6 ms).
- 14 ms intermedio: cumplido en media (13,6), no en P99 (15,3).
- 12 ms principal: no cumplido.
- 8 ms experimental: no justificado.

En la Ally con batería a 13 W solo hay proyección [H]: ≈17,3 ms (19,13 × 0,903). Si el tráfico de memoria pesa más con batería, G1 y E1 podrían ganar algo más. No se afirma sin medirlo.

## 5. Certificación [V]

Banco; `PS2_VU_CHECK=1`, `T4_VU1_AOT=1`; G1+E1 juntos.
- **5 referencias por software** (`ps2run`): `combat`, `combat_paul`, `mode_480p`, `mode_pal60`, `practice`. MATCH, comparando hashes de fotograma, ciclos y estado.
- **7 referencias Vulkan** (`t4native --gs irongs --expect-vk`): `diag`, `mode_480p`, `mode_pal60`, `combat`, `combat_paul`, `practice`, `combat_full` (11 500 fotogramas).
  - Simulación MATCH.
  - Rejilla de color 4×4 con diferencia mayor 0 (`practice`: 4) frente a un límite de 12; 0 fotogramas fuera.
- **Diferencial VU1:** 0 divergencias, 0 escapes, en 34 626 941 llamadas comprobadas.
- **Prueba nueva** `timer_spin_test`: 0 fallos y control negativo 21 820/21 820. Las pruebas del runtime se compilan con `-DPS2_BUILD_TESTS=ON`.
- **Regeneración determinista:** `gen_recomp --check-determinism`, árbol `938b6b52…` IDÉNTICO y MATCH con `generated.lock.json`.
- **A/B:**
  - G1: 3+3 en un mismo binario.
  - E1: 3+3 alternas frente a G1.
  - Kit frente a F7.7B: 2 rondas alternas.
  - Afinidad: 2+2 por máscara.
- **Audio y limitador:** `480p_ritmo` y `pal50_ritmo` con audio, 0 subdesbordamientos, relación de velocidad 0,9988–0,9995, pacer a 59,97/50,00 fps.
- **Alcance:**
  - No se tocan el modo progresivo, la resolución x1, la velocidad del juego ni los ciclos.
  - No hay saltos de fotograma.
  - No se usa WebGPU ni IronRender.
  - El hilo de presentación sigue desactivado.
  - No hay instrucciones AVX2/AVX-512 obligatorias: todo es C++ portable, así que la ruta ARM64 no cambia.

## 6. Kit privado para la Ally X y campaña física

- **Ruta:** `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\kit_ally.zip`, 14 531 008 bytes.
  - SHA-256 del ZIP: `b94a447daa8c65e44401a3d4f0a19046bdc59e23017238d8d890258d11a4ae71`.
- **Contenido:**
  - `t4native.exe` (F7.9): SHA-256 `60ee2810199d8e9ef95e3841ea4f65503032cb067ae4946ed2eb9fee6941c2e5`.
  - `t4native_base.exe` (F7.7B, referencia): SHA-256 `606e69ae3516e3893575952eb7c68fcdc31e49b221d6d36e14ab00c58edad286`.
  - Guiones, `medir.ps1`/`medir.cmd`, telemetría y `LEEME.txt`.
  - No incluye nada del disco; el ELF se lee de la ISO del usuario y se comprueba su hash.
  - Es **privado**: los ejecutables llevan código del juego traducido. No se publica.
- **Novedad F7.9:**
  - `480p_max` y `480p_ritmo` se ejecutan con los dos ejecutables, alternados en la misma sesión, y el orden de cada pareja cambia en cada ronda. Así la carga y la temperatura de la batería afectan igual a los dos.
  - Además, `pal50_ritmo`.
  - Probado de extremo a extremo en el banco: 10/10 pasadas MATCH, 0 subdesbordamientos, ZIP de resultados correcto.
- **Telemetría:** la misma de F7.7B (PDH, nombres en inglés, ≈1 Hz). No se añade la potencia del APU porque Windows no la expone de forma fiable sin controladores de terceros.
- **Campaña, en este orden:**
  1. **13 W manual con batería** (prioritaria), con más del 60 % de carga: `medir.cmd -Iso "<ruta>\Tekken 4.iso" -Label w13_bateria -Rondas 3`.
  2. Turbo con batería (control): `-Label turbo_bateria -Rondas 3`.
  3. 17 W manual con cargador (control; sustituye al ZIP que falta): `-Label w17_ac -Rondas 1`.

  Unos 5 minutos por ronda. Análisis con `python tools/f79_audit.py results_*.zip` y `python tools/kit_report.py`.
- La mejora en el banco (−9,7 % de trabajo, P99 de `480p_ritmo` 19,3 → 16,0 ms, −20 a −40 % de CPU a 60 Hz) justifica pedir esta campaña física.

## 7. Reutilización en Tekken Tag

Tekken Tag (`operaci-n-pu-o-de-hierro`) **no se ha modificado**. Ideas reutilizables, sin portarlas en esta fase:
- **E1** es genérico para cualquier traductor estático con presupuesto de ciclos: reconoce bucles de sondeo de temporizador y los avanza en forma cerrada.
  - Muchos juegos de PS2 esperan así a `T*_COUNT`.
  - La prueba diferencial `timer_spin_test` sirve como plantilla.
- **G1** sirve en cualquier host donde un observador GPU sustituya al rasterizador de CPU.
- **Diagnóstico de batería:** comparar la subida por subsistema (cargador frente a batería con el mismo perfil) con la del reloj. Sirve para separar «menos reloj» de «memoria más lenta».

## 8. Commits, publicación y recuperación

- **Proyecto** (privado, `https://github.com/Isaaki87/Tekken4NativeRecomp`):
  - `b877ba6`, F7.9: parches 0012 y 0013, locks, diagnóstico del host (`T4_SAMPLE_GS`, `gs_idle_ms`), `tools/f79_audit.py`, D-F7-17 y D-F7-18.
  - `a018c03`, F7.9: kit con antes y después en la misma sesión.
  - Publicados con `git push`; `git ls-remote` da `a018c036…` en `main`.
  - `a492e6e` y `8813a63`: `recovery_test` comprueba la serie de parches completa.
  - Documentación y este informe: commit siguiente, publicado en `main`.
- **IronGS:** sin cambios en F7.9.
- **No se ha subido:** la ISO, el código generado, ejecutables con contenido protegido, credenciales ni los ZIP privados. El parche 0013 solo contiene código del runtime y la prueba sintética.
- **Recuperación desde un clon limpio de GitHub** (`tools/recovery_test.py --quick-tests`, ISO del usuario y dependencias fijadas): **OK** (2026-12-06 23:27, commit `8813a63`). Con `--quick-tests`, el clon limpio de GitHub en un directorio temporal, ya borrado, dio:
  - los 13 parches del runtime aplicados como serie y verificados (`checkout == pin + serie`);
  - IronGS: 134/134 pruebas de CPU;
  - traducción determinista IDÉNTICA y MATCH (árbol `938b6b52…`);
  - `diag`, `combat`, `combat_paul`, `practice`, `mode_480p` y `mode_pal60` por software MATCH;
  - `vulkan/diag` y `vulkan/combat` MATCH;
  - SPIR-V idéntico (38 sombreadores);
  - 412 MB en disco.
- Se corrigió `tools/recovery_test.py` (commits `a492e6e`, `8813a63`). Comprobaba cada parche invirtiéndolo por separado, y el 0003 ya no se invierte solo porque el 0012 toca su contexto. Ahora comprueba la serie completa, igual que `fetch_deps`.

## 9. Limitaciones

- **Sin certificación física.** Ninguna cifra de este informe sale de la Ally X con el código nuevo; los resultados físicos son los ZIP de F7.7B.
- **Falta un ZIP:** `results_turbo_ac(1).zip` (17 W con cargador) no se ha recibido.
- **Potencia:** Windows no da la potencia del APU ni el límite efectivo del perfil. La única potencia medida es la descarga de batería de toda la consola.
- **Causa de la pérdida con batería** (memoria/fabric): es una hipótesis compatible con los datos, no medida.
- **13 W con batería:** la proyección (≈17,3 ms) no llega a 16,667 ms. 60 fps estables en ese perfil no están garantizados.
- **Banco:** las métricas tienen ruido entre rondas (una pareja lenta en los dos lados en el A/B de E1). Por eso se usan siempre comparaciones alternas.

## 10. Decisión: GO / NO-GO para cerrar F7

- **GO CONDICIONADO** para cerrar F7 en v0.1.0.
- **Hecho:**
  - Con cargador (13 W, 17 W y Turbo), la Ally ya iba a ≈60 fps en `480p_ritmo` con F7.7B.
  - Ahora hay más margen: −9,7 % de trabajo, P99 dentro del presupuesto en el banco y menos CPU por fotograma, que con batería se traduce en menos consumo.
- **Condición:** la campaña física de la sección 6.
  - Debe confirmar que no hay regresión (simulación MATCH, 0 subdesbordamientos) en los tres perfiles.
  - Debe medir 13 W con batería.
- **Si 13 W con batería queda por debajo de 60 fps estables:** se recomienda cerrar F7 igualmente para v0.1.0 y documentar «13 W con batería» como limitación conocida, con Turbo o 17 W como recomendados en batería.
  - El siguiente salto exige reescribir la asignación de registros de la VU1 AOT (44 % del hilo de emulación). Es trabajo de una fase propia, no de un ajuste.
