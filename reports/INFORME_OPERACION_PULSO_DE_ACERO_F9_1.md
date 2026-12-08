# Operación Pulso de Acero — F9.1: diagnóstico de las caídas de FPS

Fecha: 2026-12-08. Base: RC2 `v0.1.0-rc2` (motor `b38fdf93…`, repositorio `d798824`). Banco: Ryzen 7 5700X3D + RTX 4080 SUPER, monitor 3840×2160 a 59 Hz (Windows), esquema Equilibrado.

Leyenda:
- **[V] demostrado:** medido y repetido.
- **[H] hipótesis:** compatible con los datos, sin prueba.
- **[I] inconcluso:** los datos no deciden.

## 0. Resumen

- **[V] La causa principal es la falta de margen de CPU, no un fallo del pacer ni del audio.** En la pelea 480p el hilo de emulación usa de media 14,0 ms de los 16,67 del fotograma en el banco.
  - Las causas medidas son el trabajo del hilo de emulación por encima del presupuesto y, con menos frecuencia, la espera al hilo GS.
  - En la Ally X Turbo (datos físicos de F7, motor F7.9 equivalente en rendimiento):
    - el trabajo P99 es de 17,9 ms con cargador;
    - con batería, el trabajo medio es de 17,0 ms, el hilo GS está ocupado 16,0–16,25 ms de 16,67 y la pelea da 57,0 fps.
  - Los dos hilos están en el límite. Cada fotograma que se pasa es un tirón visible, porque el pacer descarta el tiempo perdido y no lo recupera (decisión F6.3).
- **[V] El trabajo por fotograma lo fija sobre todo el contenido.** Correlación fotograma a fotograma entre pasadas: 0,83.
  - Hay un pico fijo al empezar el combate: los fotogramas 1967–1984 piden 15,5–16,2 ms de emulación en el banco (mediana de 18 pasadas), a 0,5–1,2 ms del presupuesto.
  - [H] En la Ally X esa racha se pasa seguro. Es la «caída pequeña» más probable al inicio de cada asalto. Se comprueba con el kit nuevo.
- **[V] El audio no marca el ritmo del juego.** El sumidero de audio nunca bloquea y el pacer solo sigue el reloj monotónico.
  - Sin audio, la emulación del SPU2 cuesta lo mismo (0,54 ms), porque solo se apaga la salida.
  - Sin audio no se gana nada y empeora: 4 de 6 pasadas entran en un modo de presentación lento (ver A.3).
- **[V] El DRC de audio es necesario.** Sin DRC hubo 15 cortes de audio (*underruns*) en 6 pasadas; con DRC, 0 en 21.
  - [V] Un corte no provoca caídas: la prueba con una parada inyectada de 80 ms no produce cascada.
- **[V] La RC2 no cuesta más que la RC1 por recuperar voces y efectos.** SPU2: 0,54 frente a 0,53 ms por fotograma. Peor fotograma del SPU2 en pelea: 0,85 frente a 1,12 ms.
- **[V] La VSync (FIFO) no mejora en el banco.** Da más fotogramas tarde (8,3 frente a 3,3 de media) y +1 ms de latencia mediana.
- **Mayor palanca encontrada:** el runtime ya trae un modo con la VU1 en hilo propio, que el host oficial del runtime usa por defecto y `t4native` nunca activó.
  - Podría sacar hasta unos 7 ms del hilo crítico.
  - No se pudo medir: requiere compilar un ejecutable de diagnóstico, y la compilación sobre `build/runtime` quedó bloqueada para no sobrescribir el binario idéntico a la RC2.
  - Se pide autorización (§9, P1).

## 1. Alcance, restricciones y método

### Restricciones cumplidas

- Sin `recovery_test` ni recuperaciones desde GitHub.
- RC2 intacta:
  - paquete y zip `9d7c23d0…` sin tocar;
  - `build/runtime/t4native.exe` sigue siendo `b38fdf93…`;
  - el cambio de diagnóstico en `native/host_sdl3.cpp` se revirtió antes de compilar nada.
- Nada publicado.
- Ni Tekken Tag, ni IronRender, ni IronGS tocados.
- Sin 50 Hz progresivo, 16:9, escalado ni HLE.
- La emulación no se alteró: todas las pasadas con pacer mantienen el límite de 60 fps.

### Pasadas

- Ruta: 480p (`games/tekken4/inputs/mode_480p.txt`), ventana, pacer a 60 Hz.
- Fases: menús 1000–1500, carga/VS 1600–1850, pelea 1900–2400 (501 fotogramas).
- Herramientas: `tools/perf_baseline.py`, con telemetría de GPU (`nvidia-smi`) y de CPU (PDH con nombres en inglés, `kits/ally/telemetria.cs`).
- Dos campañas alternadas con orden rotado por ronda, 30 pasadas de unos 44 s:

| config | qué cambia | pasadas |
|---|---|---:|
| `base` | RC2 como sale: audio, DRC y mailbox | 6 |
| `noaud` | sin salida de audio (`T4_AUDIO=0`) | 6 |
| `nodrc` | audio a ritmo fijo (`T4_AUDIO_DRC=0`) | 3 |
| `vsync` | presentación FIFO (`T4_VSYNC=1`) | 3 |
| `rc1` | motor RC1 `0afa8101…` (solo como referencia), extraído del zip RC1 a una carpeta temporal y luego borrado | 3 |
| `dly`, `dlyn`, `dlyq` | parada de 80 ms en el fotograma 2100 (`T4_DELAY_TEST`): con DRC, sin DRC y sin audio | 3 + 3 + 3 |

### Perfiles

- `T4_SAMPLE` y `T4_SAMPLE_GS` (muestreo de ~1 ms de los hilos de emulación y GS, desde el fotograma 1900), con pacer y sin pacer.
- `PS2_VU_PROFILE` (llamadas y tiempo por entrada de la VU1).

### Artefacto de medida

- `perf_baseline` vuelca un fotograma cada 100 (lectura de la GPU).
- Eso produce esperas en los fotogramas x01 de menús y carga (hasta 30 ms en el 1101).
- No ocurre en el juego. Los contadores de esta sección lo separan («dump»).

## 2. A — Reloj, pacer, presentación y audio

### A.1 Auditoría de código [V]

**Reloj y pacer** (`on_vblank`, `native/host_sdl3.cpp`)
- Un fotograma del invitado se libera por periodo (16,667 ms) del `steady_clock`. Nunca sigue al monitor ni al audio.
- Un fotograma tarde (más de 0,5 ms) se libera al momento. El siguiente vence un periodo después de esa liberación: el retraso se descarta y no se recupera con ráfagas.
- Consecuencia: no hay deriva acumulada distinta del tiempo perdido.
  - `pace_drift_ms` (57–91 ms en 40,6 s) coincide con `pace_lost_ms_total` (57–95 ms) en las pasadas `base`.
  - Cada fotograma tarde es un desfase permanente y un tirón visible.

**Espera del pacer**
- Usa `SDL_DelayPrecise`. En Windows hace sueños de 1 ms con temporizador de alta resolución, uno tras otro, y termina con un bucle de espera activa (pausa de CPU) hasta la hora exacta.
- En el banco, en pelea:
  - espera media de unos 2,6 ms por fotograma (13,4 % de las muestras del hilo, en `SDL_SYS_DelayNS`);
  - espera activa de alrededor del 1 % (`SDL_GetPerformanceCounter` dentro de `SDL_DelayPrecise`), unos 0,17 ms por fotograma.
- Supone unos 2–3 despertares por fotograma en el banco, y hasta unos 15 cuando el margen es mayor (menús).

**Un fotograma en vuelo**
- Antes del pacer, el hilo de emulación espera a que el hilo GS haya presentado el VBlank anterior (`wait_vblanks`).
- Esa espera (`lag_ms`) cuenta dentro del «trabajo» del hilo de emulación.
- La cola del GS (anillo de 32 MiB) nunca se llenó: `time_emulation_waited_ms_total` = 0.

**Presentación**
- IronGS en mailbox (`vsync = 0`, por defecto) con 3 imágenes, o FIFO.
- Las esperas en el hilo GS (valla, *acquire*, *submit* y *present*) se miden aparte (`irongs_gs_*`).

**Audio**
- El SPU2 entrega lotes de 32 muestras (48 kHz, 768 ciclos del IOP por muestra), siempre a ritmo del invitado.
- El sumidero (`SDL_PutAudioStreamData`) no bloquea:
  - arranca con 40 ms en cola;
  - descarta un lote si la cola pasaría de 100 ms;
  - pausa el dispositivo si la encuentra vacía (corte contado).
- El DRC ajusta solo la velocidad de consumo del dispositivo (±0,5 %, objetivo 50 ms). Nunca toca las muestras ni la emulación.
- Por construcción, el audio no puede frenar la emulación.

### A.2 Resultados A/B en pelea (fotogramas 1900–2400; media y rango de las pasadas)

| config | n | fps | frametime P95 / P99 / P99.9 (ms) | tarde (>17,67 ms) | >20 ms | >33,3 ms | trabajo emulación medio / P99 | hilo GS IronGS | latencia liberación→presentación P50 / P99 | cortes de audio |
|---|---:|---|---|---:|---:|---:|---|---:|---|---:|
| `base` (RC2) | 6 | 59,92 (59,71–59,99) | 17,02 / 17,51 / 19,95 | 3,3 (0–9) | 1,0 (0–5) | 0 | 14,04 / 17,18 | 9,44 | 2,83 / 12,1 | 0 |
| `noaud` | 6 | 59,18 (58,17–59,97) | 18,64 / 20,76 / 25,92 | 30,3 (1–69) | 15,5 (1–39) | 0 | 14,51 / 20,66 | 11,71 | 6,70 / 15,5 | — |
| `nodrc` | 3 | 58,87 (56,76–59,94) | 18,89 / 26,20 / 37,23 | 14,7 (2–39) | 11,7 (1–32) | 3 (0–9) | 14,39 / 25,96 | 9,70 | 2,90 / 12,9 | 7 / 0 / 1 |
| `vsync` | 3 | 59,78 (59,48–59,96) | 17,07 / 18,43 / 22,94 | 8,3 (3–18) | 4,0 (0–10) | 0 | 14,14 / 18,32 | 10,21 | 3,85 / 13,0 | 0 |
| `rc1` | 3 | 59,68 (59,40–59,87) | 17,10 / 19,91 / 23,45 | 13,3 (8–22) | 5,7 (2–10) | 0 | 14,20 / 19,91 | 9,36 | 2,87 / 10,5 | 0 |

- Con 501 fotogramas, P99.9 equivale al peor fotograma. El P50 del frametime es 16,67 ms en todas.
- Con el pacer, el fps de la pelea baja 1/60 de fotograma por cada fotograma tarde. Por eso el fps sirve poco aquí y la métrica útil son los fotogramas tarde.
- Prueba de parada de 80 ms en el fotograma 2100:

| config | cortes de audio | qué pasa tras la parada |
|---|---|---|
| `dly` (DRC) | 0 | el fotograma siguiente vuelve al ritmo |
| `dlyq` (sin audio) | 0 | el fotograma siguiente vuelve al ritmo |
| `dlyn` (sin DRC) | 2 / 1 / 4 (el de 2100 incluido) | no hay cascada |

### A.3 Lectura

1. **El audio no condiciona el ritmo [V].**
   - El código lo descarta, y el A/B también: `base` es la configuración más estable.
   - El coste del SPU2 es idéntico con y sin salida (0,54 ms), porque `T4_AUDIO=0` solo apaga la salida SDL.
2. **Sin salida de audio se presenta peor [V, asociación; mecanismo H].**
   - 5 de 9 pasadas sin audio (`noaud` 1, 2, 5, 6 y `dlyq` 5) entran en un modo distinto:
     - *acquire* de IronGS de 2,9–3,9 s por pasada, frente a 0,02–0,32 s;
     - hilo GS +2,3 ms por fotograma;
     - latencia P50 de 8–9 ms, frente a 2,8 ms;
     - el hilo de emulación pasa 6–7 s más esperando al GS (`gs_lag_wait` 7,9 s frente a 1,9 s);
     - 30–69 fotogramas tarde.
   - Ninguna de las 18 pasadas con audio y mailbox (`base`, `nodrc`, `rc1`, `dly`, `dlyn`) entra en ese modo.
   - La frecuencia de GPU no lo explica: hay pasadas malas a 1013 MHz.
   - [H] El driver de NVIDIA bloquea `vkAcquireNextImageKHR` (ya visto en F7). La actividad periódica del audio podría mantener el sistema o la composición en otro estado de energía o temporización.
   - Consecuencia práctica: **no ofrecer «audio desactivado» como modo de rendimiento.**
3. **El DRC es necesario [V].**
   - Sin DRC la cola media cae a 31–37 ms, frente a 43–46 ms con DRC, y aparecen cortes. Con DRC hubo 0 cortes en 21 pasadas con audio.
   - Ratio medio del DRC: 0,9988–0,9994. Corrige el déficit de audio del mismo orden que el tiempo perdido por fotogramas tarde (0,14–0,23 %).
   - Los cortes son **consecuencia** de fotogramas tarde: el 1972 sigue a la racha pesada 1967–1971, y el 2100 a la parada inyectada.
   - No son **causa**: tras ellos no hay cascada.
   - [I] La pasada `nodrc_1`, con 7 cortes y fotogramas de 25–67 ms en 1968–1998, no se repitió en 5 pasadas sin DRC. Es compatible con una perturbación externa del banco que provocó a la vez las paradas y los cortes.
4. **VSync (FIFO) no aporta en el banco [V].**
   - Más fotogramas tarde, +1 ms de latencia mediana, *acquire* de 1,6–9,2 s.
   - [H] En pantallas de 120 Hz o con VRR (Ally X) puede comportarse distinto. Va en el kit.
5. **Sin deriva [V].**
   - La deriva medida es el tiempo perdido por fotogramas tarde, más nada.
   - No hay recuperación de tiempo perdido, ni ráfagas, ni esperas redundantes del pacer.
   - La única espera estructural es «un fotograma en vuelo», cuyo coste es 0,03 ms por fotograma en `base`.
6. **Frecuencia del monitor [I].**
   - El pacer libera a 60,000 Hz y el monitor del banco figura como 59 Hz (59,94).
   - Con mailbox, IronGS marca 0–1 presentaciones no mostradas por pasada en `base` (esperadas unas 2,4 si el panel fuera de 59,94 Hz).
   - No se puede decidir sin marcas de *vblank*. En la Ally X, un panel de 120 Hz con presentaciones en fases variables puede dar trepidación (*judder*) aunque haya 60 fps [H]. El kit registra la frecuencia del panel.

## 3. Correlación de cada caída con su causa

**Clasificación** de cada fotograma tarde de la pelea en `base`, por la columna que lo explica:
- «emu»: trabajo del hilo de emulación por encima de 16,67 ms;
- «GS»: espera al hilo GS por encima de 1 ms;
- «dump»: el volcado de diagnóstico.

| config (pasadas) | tarde | emu | GS | dump / otro |
|---|---:|---:|---:|---:|
| `base` (6) | 20 | 13 | 5 | 2 |
| `rc1` (3) | 40 | 39 | 1 | 0 |
| `vsync` (3) | 25 | 18 | 7 | 0 |
| `noaud` (6) | 182 | 154 | 26 | 2 |
| `nodrc` (3) | 44 | 39 | 3 | 2 |

- **[V] El trabajo depende del contenido.**
  - La correlación del trabajo de emulación (sin espera al GS) fotograma a fotograma entre pasadas es 0,83 (RC2 frente a RC2) y 0,72 (RC2 frente a RC1).
  - La mediana por fotograma en 18 pasadas con audio y mailbox da, en pelea: media 13,85 ms, P95 15,05, P99 15,72, máximo 16,15 ms.
  - Los 12 fotogramas más pesados son todos de 1967–1984 (inicio del combate).
- **[V] En el banco, las caídas restantes son ruido del sistema, no contenido.**
  - Los fotogramas tarde de `base` no caen en los fotogramas pesados (0 de 20 en 6 pasadas).
  - Son sueltos o en rachas cortas, en posiciones distintas en cada pasada; por ejemplo, 6 seguidos en 2181–2186 en `rc1_2`.
- **Proyección a la Ally X [H].** Con trabajo de emulación +2–3 ms (Turbo con batería, F7):
  - la racha 1967–1984 y buena parte del P95 superan el presupuesto;
  - con cargador, el margen es de 0–1 ms (trabajo P99 17,9 ms en Turbo en F7.7B; 15,96 ms a 17 W con F7.9).

## 4. B — Auditoría del EE

Perfil de muestreo del hilo de emulación en pelea (con pacer y audio; sin pacer coincide en proporciones):

| área | % de las muestras | ms/fotograma (aprox., banco) |
|---|---:|---:|
| VU1 AOT (`t4vu1`) | 34,7 | 6,9 (medido por subsistema) |
| código EE traducido (`ps2game`) | 26,4 | ≈4,4 |
| — dentro: macros VU0 (`maddbc`, `macro_flags`, `mulabc`, `sub`/`addbc`/`mulbc`, `maddabc`) | ≈14–15 | ≈2,3 |
| espera del pacer (`ntdll`: sueño y espera activa) | 15,7 | 2,6 |
| VIF (`vif` + `vu::interpret` desde VIF) | 5,7 + 1,3 | ≈1,1 |
| `vu_micro` (despacho, XGKICK) | 3,5 | 0,6 |
| SPU2 (tick) | 3,5 | 0,54 |
| `gif` + `queue` (publicación al hilo GS) | 3,0 | 0,5 |
| DMAC, CPU IOP, kernel, memoria | ≈2,5 | 0,4 |
| `fprintf` (CSV de diagnóstico, solo en medida) | 1,3 | 0,2 |

**Funciones con más coste acumulado** (fuera de la VU1):
- `ps2::vu::maddbc`: 6,4–7,1 %;
- `ps2::vu::macro_flags`: 3,4 % (cálculo de banderas MAC y STATUS);
- `gen::unit_002A`: 2,5 %;
- `ps2::vif::…unpack`: 3,3–4,2 %;
- tick del SPU2: 3,2 %;
- `gen::unit_0003`: 1,4 %;
- `mulabc`: 1,1–1,4 %.

**Más llamadas** [I]:
- No hay contador de llamadas del EE.
- El muestreador da tiempo, no llamadas, y el código traducido se ve por unidad de traducción, no por función del juego.
- Contar llamadas exige instrumentar el generador y recompilar el juego. Requiere autorización.

**Picos** [V]: la racha de 1967–1984 es carga de contenido, el mismo patrón en todas las pasadas. El resto del P99 en el banco es ruido externo (§3).

**Bucles de espera** [V]:
- En el EE no aparecen esperas activas del juego en el perfil: E1, avance rápido de los temporizadores (0013), sigue activo.
- La única espera activa del proceso es la del pacer (≈1 %).

**Accesos a memoria, fallos de caché y localidad** [I]:
- Sin contadores de hardware en esta fase (sin PMU ni ETW).
- No hay datos para afirmar nada.

**Coste del código generado**: el EE traducido puro pesa ≈2 ms por fotograma. El grueso del coste «EE» es la emulación de las macros VU0 en el propio código del EE.

**Candidatos a HLE conservador**, no implementados:

| candidato | potencial (banco) | riesgo de equivalencia |
|---|---|---|
| rutinas vectoriales VU0 en modo macro (cadenas `maddbc`/`mulabc`: matriz × vector) | 1–2 ms por fotograma | alto: flotante del PS2 no IEEE (redondeo, saturación) y banderas; exige exactitud bit a bit (TwoProduct/Fast2Sum de Tekken Tag) |
| bucles de copia o relleno del juego | [I] sin identificar sin `-gline-tables-only` | bajo, si son exactos |
| descompresión ADPCM y mezcla del SPU2 vectorizadas | ≤0,3 ms | medio: orden del redondeo |
| caminos rápidos del *unpack* de VIF para los formatos frecuentes (no es HLE: especialización nativa exacta) | 0,3–0,6 ms | bajo |

## 5. C — VU0, VU1, IronGS y esperas

**VU1**, perfil sin pacer, `PS2_VU_PROFILE`, partida completa:
- 4 entradas suman el 91 % del tiempo:
  - `14A8`: 39 %, 1,53 M llamadas, 1,24 µs por llamada;
  - `32A0`: 21 %, 3,15 µs;
  - `2C68`: 16 %, 21,3 µs;
  - `18C0`: 15 %, 6,5 µs.
- El XGKICK (GIF y GS) es el 6,3 % de la VU1.
- En pelea: unas 4094 llamadas AOT por fotograma y 6,9 ms de VU1 (banco). En la Ally, 7,4–7,8 ms (F7).
- [H] `14A8` está dominado por el coste fijo de entrar y salir de cada llamada: con 1,24 µs, el prólogo y el epílogo pesan. La asignación de registros y la reducción de ese coste fijo son la línea VU1 de F7.

**VU0**:
- Los microprogramas VU0 no aparecen (`vu0_micro_ms` = 0).
- Su coste está en las macros (§4).

**Hilo de emulación, trabajo frente a espera** (banco, `base`, pelea):
- trabajo efectivo de 14,0 ms;
- espera al GS de 0,03 ms;
- espera del pacer de 2,6 ms (2,4 de sueño y 0,17 de espera activa).

**Hilo GS, trabajo frente a espera** (banco, `base`, pelea):
- IronGS: 9,44 ms por fotograma;
- inactivo esperando trabajo (`gs_idle`): 6,8 ms;
- GPU ocupada: 5,05 ms.

**Esperas del hilo GS en 40,6 s** (pasadas `base`):

| espera | total | por fotograma |
|---|---:|---:|
| valla | ≈9 ms | ≈0 |
| *acquire* | 0,02–0,32 s | 0,01–0,13 ms |
| *submit* | ≈0,11 s | 0,05 ms |
| *queue present* | ≈0,21 s | 0,09 ms |

**Lo que sí pesa dentro de IronGS** (muestreo):
- `Gpu::Reduce → wait_all_drained`: 5,5 % del hilo, ≈0,9 ms por fotograma. Es una sincronización CPU↔GPU para una lectura de vuelta.
- `full_barrier`: 1,6 %.
- Frontal CPU: `core2` 6,6 %, `clut::DecodeHalfwords` 4,5 %, `LocalMemory::writeRect` 3,6 %, `ShouldDraw`/`Kick` 4,6 %.

**Saturación de colas** [V]: ninguna. El anillo de 32 MiB nunca bloqueó y la cola de audio queda por debajo de 100 ms (0 descartes).

**Ally X Turbo con batería** (F7, físico):
- el hilo GS está ocupado 16,0–16,25 ms de 16,67, con IronGS a 15,6 ms y 1,9 ms de espera de presentación;
- el reloj de CPU baja un 11 % al presentar;
- allí el hilo GS es la segunda restricción, al nivel del de emulación.

Separación de ocupación y trabajo: en todas las tablas, «trabajo» excluye las esperas medidas (pacer, retraso del GS y esperas de IronGS por tipo). El hilo GS en el banco está ocupado el 59 % del fotograma, no el 100 %.

## 6. D — Impacto del audio corregido (RC1 frente a RC2, mismas condiciones, alternadas)

| métrica (pelea, media de 3 o 6 pasadas) | RC1 (diagnóstico) | RC2 |
|---|---:|---:|
| SPU2, ms por fotograma | 0,53 | 0,54 |
| SPU2, peor fotograma | 1,12 (0,83–1,53) | 0,85 (0,72–1,01) |
| IOP (con SPU2) | 0,73 | 0,74 |
| trabajo de emulación | 14,20 | 14,04 |
| fotogramas tarde | 13,3 | 3,3 |

- **[V]** Recuperar golpes, voces y efectos no añade coste medible: +0,01 ms medio, dentro del ruido, y sin picos del SPU2 en pelea.
- La diferencia de fotogramas tarde es ruido del banco: las causas son «emu» repartidas, no SPU2.
- No hay ningún motivo de rendimiento para volver al comportamiento de la RC1.

## 7. Ally X: lo que se sabe y lo que falta

- **Sabido [V]** (F7, motor F7.9, de rendimiento equivalente a la RC2 en el banco: 70,3 frente a 70,5–70,7 fps sin límite):

  | Ally X | fps | trabajo de emulación | hilo GS |
  |---|---:|---|---|
  | Turbo, cargador | 59,75 | P99 17,95 ms | |
  | Turbo, batería | 57,0 | medio 17,0, P99 20,8 ms | 16 ms ocupado |
  | 17 W, cargador | 59,87 | P99 15,96 ms | |

- **Falta:**
  - datos de la RC2 en la Ally, con audio como se juega;
  - las variantes sin DRC, con FIFO y sin audio;
  - frecuencia del panel;
  - un perfil de la Ally.
- **Kit preparado:** `build/kit_pulso.zip`, 7 317 200 bytes, sha256 `1a0e0412…8b6da`; motor RC2 `b38fdf93…`; privado, contiene código traducido del juego.
  - Modo nuevo `medir.cmd … -Pulso`, con orden rotado por ronda:
    - `480p_juego`, como sale;
    - `480p_mudo`;
    - `480p_sindrc`;
    - `480p_vsync`;
    - `480p_max`, capacidad;
    - al final, `480p_perfil`, con los muestreadores desde el fotograma 1900.
  - Probado en el banco: 6 pasadas cortas, cada interruptor verificado en `native_stats` y `stderr`. Las salidas de la prueba se borraron.
  - Instrucciones en `LEEME.txt` (sección F9.1). Por ejemplo:
    ```
    medir.cmd -Iso "D:\juegos\Tekken 4.iso" -Label turbo_ac -Rondas 3 -Pulso
    ```
    Y otra campaña con `-Label turbo_bat`. Unos 5 minutos por ronda.
  - `tools/kit_report.py` lee las pasadas nuevas.
  - Los muestreos se decodifican en el laboratorio con `build/runtime/t4native.map` (el mapa de la RC2).

## 8. Hechos, hipótesis e inconclusos

**Demostrado [V]**
- El audio no bloquea ni marca el ritmo.
- Sin audio, la presentación empeora (asociación en 5 de 9 pasadas frente a 0 de 18).
- El DRC evita los cortes, y un corte no causa caídas.
- La RC2 no cuesta más SPU2 que la RC1.
- No hay deriva del reloj distinta del tiempo perdido; el pacer no hace esperas redundantes.
- La VSync FIFO no mejora en el banco.
- Las caídas son sobre todo trabajo del hilo de emulación por encima del presupuesto (65–98 % según la configuración), más esperas al hilo GS.
- El trabajo lo fija el contenido (correlación 0,83), con pico en 1967–1984 (15,5–16,2 ms en el banco).
- La VU1 son 6,9 ms (35 %), y 4 entradas suman el 91 %.
- Las macros VU0 son ≈15 % del hilo.
- IronGS pierde ≈0,9 ms por fotograma en `Reduce`/`wait_all_drained`.
- La espera activa del pacer es ≈0,17 ms por fotograma.

**Hipótesis [H]**
- En la Ally X Turbo, las «caídas pequeñas» se concentran al inicio de cada asalto (racha 1967–1984) y en el P95–P99 del contenido.
- Con batería, el hilo GS satura además.
- Posible trepidación por fase de presentación en un panel de 120 Hz.
- Bloqueo del driver en *acquire* cuando no hay audio.
- Coste fijo por llamada en la entrada `14A8`.
- Ahorro de energía de una espera del pacer con un solo temporizador.

**Inconcluso [I]**
- Fallos de caché y localidad, y número de llamadas del EE: sin herramientas en esta fase.
- Potencia de CPU en el banco: no hay sensor. El contador PDH da 3001 MHz × 99,9 % constante, sin desglose por núcleo.
- Potencia de GPU: 20–25 W en todas las configuraciones, sin diferencia fuera del ruido.
- La pasada `nodrc_1`.
- La frecuencia real del panel del banco.

## 9. Oportunidades priorizadas (ninguna implementada; todas requieren autorización)

| # | propuesta | rendimiento | latencia | consumo | riesgo | dificultad | reutilizable |
|---|---|---|---|---|---|---|---|
| P1 | **VU1 en hilo propio** con el modo del runtime (`start_vu_thread`/`run_vu_thread`), que el host oficial del runtime usa por defecto y `t4native` no. Requiere la cola SPSC con espera acotada (FIX2 de Tekken Tag) | muy alto: hasta −6,9 ms del hilo crítico en el banco y −7,8 ms en la Ally; da margen para 60 estables | neutro o mejor | mejor: menos reloj necesario | medio: hay que certificar la exactitud (ciclos del EE, *locks* E4) con el observador de IronGS; F3/F4 nunca lo probaron | baja–media: el código existe | sí, en todo juego sobre el runtime |
| P2 | Banderas de las macros VU0 solo cuando se leen («reescritura exacta de banderas *sticky*», ya validada en otro proyecto) | medio: 0,5–1 ms | — | algo | bajo–medio | media | sí |
| P3 | VU1 AOT: menos coste fijo por llamada y asignación de registros en `14A8`/`32A0` | medio: 1–2 ms | — | algo | medio | alta | sí |
| P4 | Pacer: un solo temporizador de alta resolución hasta la hora menos unos 0,3 ms y espera activa corta, en lugar de sueños de 1 ms en serie | nulo en fps | jitter igual o menor | [H] menos despertares, mejor con batería | bajo | baja | sí |
| P5 | IronGS: evitar la sincronización de `Reduce` (`wait_all_drained`) o hacerla asíncrona | medio en la Ally con batería: hilo GS −0,9 ms | mejor | algo | medio | media (exige autorizar cambios en IronGS) | sí |
| P6 | Política del pacer con la pantalla: alineación de fase con el *vblank* (línea «Sincronía») y recuperación acotada de menos de 1 fotograma sin ráfagas por encima de la media | no da fps | menos trepidación [H] | — | medio: no debe alterar la velocidad media del juego | media | sí |
| P7 | Mantener audio y DRC activos (ya es así); no ofrecer «sin audio» como modo de rendimiento | — | — | — | nulo | nula | — |
| P8 | Medir con `kit_pulso` en la Ally X (Turbo con cargador y con batería) para confirmar las hipótesis de §8 | — | — | — | nulo | nula | — |

**Orden recomendado**
1. P8: medir, sin tocar nada.
2. Diagnóstico aislado de P1: ejecutable en una carpeta de compilación aparte (`build/f91_vu`), con el interruptor de diagnóstico `T4_VU_THREAD`, equivalencia por *locks* y A/B alternado.
3. P4 y P2, de bajo riesgo.
4. P3 y P5.

**Nota sobre P1**
- Se preparó el interruptor `T4_VU_THREAD`, apagado por defecto, en `native/host_sdl3.cpp`.
- La compilación incremental sobre `build/runtime` quedó bloqueada por la protección del entorno, porque sobrescribiría el ejecutable idéntico a la RC2.
- El cambio se revirtió y `host_sdl3.cpp` está como en `d798824`. Para medirlo hace falta autorizar una carpeta de compilación aparte.

## 10. Cambios, artefactos y limpieza

**Cambios en el repositorio, sin confirmar (`git status`)**
- `kits/ally/medir.ps1`: modo `-Pulso`, opcional; sin él, el kit se comporta igual que antes.
- `kits/ally/LEEME.txt`: sección F9.1.
- `tools/make_ally_kit.py`: opción `--name`; por defecto, `kit_ally` como antes.
- `tools/kit_report.py`: nombres de las pasadas nuevas.

**Artefactos de medida conservados (12 MB)**
- `build/diag/f91_*`: `frametimes.csv`, `native_stats.json`, `perf.json` y `summary.json` de cada pasada.
- `build/f91/`:
  - `aggregate.json` y `summary_*.json`;
  - telemetría GPU/CPU (`*_tel.json`, `*_cpu.csv`);
  - muestreos `samp_paced*.txt` y `samp_max*.txt`;
  - `vuprof.out`.
- `logs/perf_baseline-*`, `logs/run_diag-*`, `logs/make_ally_kit-*`.

**Kit**
- `build/kit_pulso/` y `build/kit_pulso.zip`.
- Kit anterior `build/kit_ally.zip` sin tocar (`b94a447d…`).

**Borrado (temporales propios, por ruta explícita)**
- el motor RC1 extraído en `build/f91/rc1/`;
- la copia del mapa;
- la caché del ELF y los resultados de la prueba del kit.

**Sin tocar**
- RC2: paquete, zip y `build/runtime/t4native.exe` `b38fdf93…`.
- RC1 zip, ISO, Tekken Tag, IronRender e IronGS.
