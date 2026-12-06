# Informe F7.7B: optimización dirigida por las mediciones físicas de la ROG Ally X

Operación Vértigo de Acero. Fecha: 2026-12-06. Base certificada: D-F7-15 (commit `538ef1f`). Decisión técnica: D-F7-16.

## 1. Resumen

- **La mayor parte del margen perdido en la pelea de 480p se va en el hilo de emulación**, no en la presentación:
  - Ally «Turbo»: 15,7 ms de trabajo por fotograma;
  - Ally «17 W»: 16,0 ms;
  - Ally «13 W»: 19,0 ms;
  - banco (Ryzen 7 5700X3D a 3,0 GHz medidos): ≈15,4 ms.
  - El presupuesto es 16,7 ms. Casi la mitad es la VU1 (7,4 a 8,3 ms).
  - Esto se mide por fotograma con las columnas nuevas. La espera del hilo de emulación al hilo GS es ≈0 ms en la pelea.
- **El ≈60 fps sin limitador de la Ally es un límite de la presentación, no de la máquina.**
  - Con Immediate y 2 imágenes bajo el compositor de Windows (la superficie de AMD no ofrece Mailbox), el hilo GS espera 10–11,5 ms por fotograma para presentar.
  - Durante esa espera, el hilo de emulación espera ≈8,8 ms al hilo GS.
  - La GPU solo está ocupada ≈3,6 ms por fotograma.
  - El kit nuevo mide la capacidad real sin presentación (`480p_max`).
- **Las 3 divergencias de simulación de los ZIP las causó el mando conectado**, no el código. Corregido en las medidas (`T4_INPUT=0`). En el banco, 19 de 19 ejecuciones con ventana y 5 de 5 del kit dan MATCH.
- **No se integra ninguna optimización como predeterminada**: ninguna demostró beneficio en el banco.
  - Se añaden el diagnóstico de esperas (IronGS IN-544, host, kit) y un A/B físico del hilo de presentación (`COREGS_HW_PRESENT_THREAD=1`, desactivado por defecto).
  - Decidirlo exige la Ally.
- **No hay certificación física.** Los objetivos (60 estables en Turbo con margen, 60 estables a 17 W, eficiencia a 13 W) siguen pendientes de la medición del usuario con el kit F7.7B, enchufada.

## 2. Resultados originales de la Ally X

ZIP del usuario: `results_turbo30.zip`, `results_manual17.zip` y `results_manual13.zip`, en `Tekken 4 [NTSC-PAL] [Es,Fr,De,En,It]` (rutas literales).

Analizados con `tools/kit_report.py`.

- **Equipo:** AMD Ryzen Z1 Extreme 8C/16T, Radeon integrada (controlador 32.0.31007.6002), 15,7 GB, Windows 11 26300, pantalla 1920×1080 a 60 Hz.
- **Los tres perfiles se ejecutaron con batería** (93 %, 88 % y 86 %).

| etiqueta del usuario | hora | esquema de energía medido | batería |
|---|---|---|---|
| turbo30 | 19:24 | Turbo | sí, 93 % |
| manual13 | 19:40 | Silent | sí, 88 % |
| manual17 | 19:44 | Performance | sí, 86 % |

**La etiqueta no prueba el TDP efectivo.** Con batería, el modo Turbo de Armoury Crate no da 30 W, y los esquemas medidos no coinciden con las etiquetas manuales. El kit F7.7 no registraba frecuencias ni potencia; el kit F7.7B sí, cuando Windows las ofrece.

Pelea, fotogramas 1900–2400 en 480p y 1700–2400 en PAL50 (los mismos fotogramas del guest en todas las ejecuciones):

| perfil | ruta | simulación | fps | fotograma P50/P95/P99/P99.9/peor (ms) | trabajo P50/P99/peor (ms) | intervalos tardíos | subdesb. audio |
|---|---|---|---:|---|---|---:|---:|
| turbo30 | 480p_libre | MISMATCH* | 59,88 | 16,66/17,72/19,74/24,73/24,73 | 16,66/19,74/24,73 | 31 | 0 |
| turbo30 | 480p_ritmo | MATCH | 59,75 | 16,67/17,18/17,95/21,37/21,37 | 15,75/17,95/21,36 | 11 | 0 |
| turbo30 | pal50_ritmo | MISMATCH* | 50,00 | 20,0/20,0/20,04/20,2/20,55 | 13,81/16,55/18,08 | 0 | 0 |
| manual17 | 480p_libre | MATCH | 58,95 | 16,68/19,02/23,5/34,65/34,65 | 16,68/23,5/34,65 | 57 | 0 |
| manual17 | 480p_ritmo | MATCH | 58,90 | 16,67/18,97/22,25/27,76/27,76 | 15,55/22,25/27,76 | 52 | 0 |
| manual17 | pal50_ritmo | MISMATCH* | 49,99 | 20,0/20,28/20,5/20,88/20,98 | 15,57/18,25/19,16 | 0 | 0 |
| manual13 | 480p_libre | MATCH | 53,25 | 18,22/22,72/28,5/47,62/47,62 | 18,22/28,5/47,61 | 294 | 0 |
| manual13 | 480p_ritmo | MATCH | 51,75 | 18,93/22,9/27,3/43,51/43,51 | 18,93/27,3/43,51 | 359 | 0 |
| manual13 | pal50_ritmo | MATCH | 48,65 | 20,0/20,38/22,42/37,44/339,83 | 15,44/22,38/339,82 | 18 | 0 |

\* Divergencia por entrada en vivo, explicada en la sección 3.1. Ninguna ejecución divergente se usa para comparar rendimiento.

**Reparto por hilo** (480p_ritmo, pelea, ms por fotograma). Los hilos trabajan a la vez, así que estos números no se suman:

| perfil | trabajo del hilo de emulación | del que VU1 | hilo GS (traducción GIF + presentación) | espera de presentación del hilo GS (toda la ejecución) |
|---|---:|---:|---:|---:|
| turbo30 | 15,73 | 7,37 | 14,63 | 3,65 |
| manual17 | 15,97 | 7,54 | 15,08 | 5,32 |
| manual13 | 19,04 | 8,25 | 15,85 | 3,79 |
| banco (F7.7B, 480p_ritmo) | 15,0–15,9 | 6,95–7,14 | 9,0–11,7 | 0,2–1,6 |

## 3. Causas demostradas

### 3.1 Divergencias de simulación: entrada en vivo después del guion
- El host lee el mando real después de la última pulsación del guion (`last_scripted`: fotograma 1480 en 480p y 1280 en PAL50).
- Los registros de la Ally muestran «XInput Controller #1» con la entrada activa.
- Los recuentos de VU1 por fotograma coinciden con la referencia hasta los fotogramas 2078–2254, todos posteriores al guion. Después divergen.
- **Corrección:**
  - `T4_INPUT=0` por defecto en `tools/run_diag.py` (`setdefault`, se puede pedir `T4_INPUT=1`) y en el kit.
  - Banco: 19 de 19 ejecuciones con ventana dan 2400 fotogramas y 11 955 772 068 ciclos EE.
  - Kit en el banco: 5 de 5 MATCH.

### 3.2 480p sin limitador ≈ 60 fps en la Ally: la presentación
- La Ally no tiene Mailbox en esa superficie («present mode mailbox is not available on this surface: using immediate»). IronGS usa entonces 2 imágenes.
- Con el compositor de Windows a 60 Hz:
  - el hilo GS espera en la presentación 11,6 / 10,1 / 9,7 ms por fotograma (turbo / 17 / 13);
  - el hilo de emulación espera al hilo GS 8,8 / 8,2 / 8,0 ms por fotograma;
  - la GPU está ocupada 3,4–3,8 ms por fotograma.
- Las 2400 presentaciones se muestran todas: la espera es del compositor, no hay pérdidas.
- Por eso 480p_libre (59,9 fps) no mide la capacidad de la Ally en Turbo. El kit F7.7B añade `480p_max`, sin ventana ni presentación.

### 3.3 Dónde espera el hilo GS (banco, NVIDIA)
Desglose nuevo (IronGS IN-544), pelea 480p con pacer:
- Ventana: 1514 de 1790 ms de espera fueron en `vkAcquireNextImageKHR` con timeout 0. Pantalla completa: 2515 de 2780 ms. Llamadas de hasta 14,8 ms.
- **El controlador de NVIDIA bloquea dentro de la adquisición aunque se le pida no esperar.** Eso contradice la premisa de la ruta de cola propia de IronGS (IN-516: «nada aquí espera a la pantalla»).
- El total por ejecución es bimodal (0,4–3,9 s), según la fase entre el reloj del guest (60,00 Hz) y el refresco (59,94 Hz).
- Esa espera **no** pasa al hilo de emulación en la pelea: `lag_ms` ≈0,0–0,2 ms por fotograma. La espera de los menús (≈4,7 ms por fotograma) cabe en el periodo y no produce fotogramas tardíos.

### 3.4 La pelea depende del hilo de emulación
- Los fotogramas tardíos de la pelea en el banco son picos del trabajo de emulación: ≈20,5 ms de media en los tardíos, con espera al hilo GS de 0,3 ms.
- Ally a «13 W»: el trabajo P50 de 18,9 ms ya supera el presupuesto. El hilo GS (≈15,9 ms) también está al límite.
- Para 60 estables a 13 W hay que bajar ≈3 ms el hilo de emulación y ≈1–2 ms el hilo GS, sin aproximaciones.
- Contadores medidos: VU1 7,4–8,3 ms, IOP 0,8–0,9 ms, SPU2 0,5–0,6 ms. La VU0 no aparece en la pelea.

### 3.5 Diferencias entre la GPU dedicada NVIDIA y la integrada AMD con memoria compartida
- Las dos usan la ruta de cola propia: 16 colas en NVIDIA y 8 en AMD (familia gráfica 0).
- NVIDIA: Mailbox, 3 imágenes; espera sobre todo en la adquisición.
- AMD: Immediate, 2 imágenes; 0 presentaciones perdidas y una espera mucho mayor (3,7–5,3 ms por fotograma con pacer).
- El kit F7.7B registra el desglose por llamada en la Ally para saber si allí la espera está en la adquisición o en las barreras.
- GPU ocupada: 3,4–3,8 ms en la Ally (480p sin limitador) frente a 2,0–2,9 ms en el banco (480p con pacer). La memoria compartida (`GPU Adapter Memory\Shared Usage`) se registra ahora en la telemetría.

## 4. Hipótesis descartadas

| hipótesis | prueba | resultado |
|---|---|---|
| Más imágenes en la cadena de intercambio (Immediate con 3) | banco, 480p con pacer, 3 rondas alternas Mailbox / Immediate 2 / Immediate 3 | 57,2 / 56,7 / 59,0 fps de media; la dispersión entre rondas (53,5–59,7) es tan grande como la diferencia. Sin beneficio demostrable |
| Pantalla completa sin bordes | banco, 2 rondas alternas | 57,1 / 58,8 frente a 58,4 / 59,8 en ventana. Sin mejora |
| El controlador gira en la adquisición y roba CPU al hilo de emulación | CPU del proceso frente a espera de presentación en 19 ejecuciones | 0,73–0,84 núcleos sin correlación (win_2: 0,76 con 683 ms de espera; win_1: 0,73 con 2914 ms) |
| Contrapresión de la cola GS | `time_emulation_waited_ms_total` | 0 en todas las ejecuciones |
| Hilo de presentación como predeterminado (`COREGS_HW_PRESENT_THREAD=1`) | banco, 3 rondas alternas | la espera del hilo GS baja de 0,27–2,87 a 0,02 ms por fotograma, pero la pelea no mejora: 56,8 / 58,3 / 59,1 frente a 59,9 / 58,8 / 59,1 fps. Rechazado como predeterminado; se queda como A/B físico |
| El banco arranca la CPU por encima de la base | telemetría PDH | 3001 MHz × ≈100 % de rendimiento, plan Equilibrado con estado máximo 100 %. Es una observación sobre el banco, no una causa; el banco no es más rápido que la Ally en Turbo |

## 5. Modificaciones

Ninguna toca la simulación, el reloj maestro, el límite de 60 fps, el DRC de audio, el búfer de audio, la calidad gráfica ni IronRender. No se usa WebGPU ni frameskip.

1. **IronGS (IN-544, repositorio `Isaaki87/IronGS`):**
   - La espera del hilo GS en la presentación (`gs_present_wait_us`) se desglosa en `gs_fence_wait_us`, `gs_acquire_wait_us`, `gs_submit_us` y `gs_queue_present_us` (`coregs::Stats`). Las 18 llamadas que esperan están clasificadas. La suma es exacta: 7281,74 frente a 7281,75 ms en el kit.
   - `COREGS_HW_PRESENT_THREAD=1` (A/B, desactivado): la ruta de cola propia entrega la imagen al hilo de presentación de TASK-174 (sin espaciado). Una adquisición que bloquea retiene ese hilo, no el hilo GS. Si la pantalla va por detrás, la presentación no se muestra y se cuenta (como en la ruta actual). La simulación y la imagen compuesta no cambian.
   - CTest: 211 de 211.
2. **Host (`native/host_sdl3.cpp`, `native/irongs_observer.*`):**
   - Columnas por fotograma en `frametimes.csv`: `lag_ms` (espera del hilo de emulación al hilo GS), `gs_wait_ms` (esperas de presentación del hilo GS) y `gpu_ms` (GPU ocupada).
   - En `native_stats`: el desglose, `irongs_present_thread` y `irongs_presenter_display_wait_ms_total`.
3. **Herramientas:**
   - `run_diag.py`: `T4_INPUT=0` por defecto.
   - `perf_baseline.py --fullscreen`.
   - `kit_report.py`: solo la pelea, P99.9 y peor fotograma, las esperas de cada hilo sin sumar, la telemetría, las rondas y `--json`.
4. **Kit F7.7B (`kits/ally`, `tools/make_ally_kit.py` → `build/kit_ally.zip`, privado):**
   - Pasadas: `480p_max` (sin ventana ni presentación), `480p_libre`, `480p_ritmo`, `480p_hilo` (A/B) y `pal50_ritmo`.
   - Pantalla completa por defecto (`-Ventana` para ventana). `-Rondas N` alterna las pasadas.
   - `T4_INPUT=0`.
   - Telemetría con `kits/ally/telemetria.cs`:
     - contadores PDH con nombres ingleses, válidos en cualquier idioma de Windows;
     - ≈14 ms de CPU por muestra, 1 por segundo;
     - reloj efectivo, uso de CPU y del proceso, 3D de la GPU, memoria dedicada y compartida;
     - temperatura y potencia solo si Windows las expone;
     - descarga de batería (`root/wmi BatteryStatus`): potencia del equipo entero, con batería.
   - `system.json` separa la etiqueta (escrita por el usuario) de lo medido.
   - ZIP automático.

## 6. Comparaciones

- **Ally:** las de la sección 2. Turbo cumple 60 con pacer (59,75 fps, P99 17,95 ms) pero sin margen: el trabajo P99 es 17,95 ms. 17 W y 13 W no cumplen.
- **Banco, A/B de modos de presentación**, 3 rondas alternas, 480p con pacer y ventana, pelea:

| configuración | fps por ronda | P99 (ms) | espera de presentación (ms totales) |
|---|---|---|---|
| Mailbox, 3 imágenes (predeterminado) | 58,22 / 56,99 / 56,41 | 25,2 / 26,0 / 25,7 | 3015 / 588 / 3458 |
| Immediate, 2 imágenes | 58,33 / 53,54 / 58,16 | 24,8 / 27,2 / 25,1 | 3683 / 377 / 3804 |
| Immediate, 3 imágenes | 59,73 / 58,53 / 58,87 | 18,2 / 24,2 / 24,7 | 1478 / 3291 / 3877 |

- **Banco, A/B del hilo de presentación**, 3 rondas alternas:

| configuración | fps por ronda | P99 (ms) | espera del hilo GS en la pelea (ms/fotograma) | no mostradas |
|---|---|---|---|---|
| cola propia (predeterminado) | 59,87 / 58,81 / 59,07 | 17,5 / 22,1 / 24,9 | 0,49 / 0,27 / 2,87 | 1 / 13 / 4 |
| hilo de presentación | 56,83 / 58,25 / 59,10 | 24,4 / 23,8 / 23,4 | 0,02 / 0,02 / 0,02 | 10 / 9 / 2 |

## 7. Certificaciones

Banco: Ryzen 7 5700X3D, RTX 4080 SUPER, pantalla 3840×2160 a 59 Hz. `PS2_VU_CHECK=1`, `T4_VU1_AOT=1`, IronGS `c7f7e58`.

| referencia Vulkan | simulación | rejilla de color (mayor diferencia / límite) | llamadas VU1 comprobadas | divergencias |
|---|---|---|---:|---:|
| diag | MATCH | 0 / 12 | 1 | 0 |
| mode_480p | MATCH | 0 / 12 | 2 406 751 | 0 |
| mode_pal60 | MATCH | 0 / 12 | 2 415 405 | 0 |
| combat | MATCH | 0 / 12 | 2 189 794 | 0 |
| combat_paul | MATCH | 0 / 12 | 1 889 426 | 0 |
| practice | MATCH | 4 / 12 | 1 091 868 | 0 |
| combat_full | MATCH | 0 / 12 | 24 633 699 | 0 |

- **Total:** 34 626 944 llamadas VU1, 0 divergencias. No se elevó ninguna tolerancia.
- **Referencias por software:** no se repiten, porque el cambio no toca la simulación ni el GS por software. La equivalencia de simulación y de ciclos del guest se confirma en las 7 referencias Vulkan y en las 19 ejecuciones con ventana.
- **CTest de IronGS:** 211/211.
- **Kit F7.7B de extremo a extremo en el banco**, en pantalla completa:
  - 5 de 5 pasadas MATCH;
  - 0 subdesbordamientos de audio (DRC, relación media 0,998);
  - PAL50 a 50,0 fps, 0 intervalos tardíos;
  - telemetría presente (potencia y temperatura no existen en el banco y constan como tales);
  - ZIP de 412 KB.
  - Esos tiempos se tomaron con la certificación en paralelo, así que no sirven para comparar rendimiento.
- **Control negativo del desglose:** con el hilo de presentación activo, la espera del hilo GS en la adquisición es 0 (la hace el otro hilo) y la del hilo de presentación es distinta de 0. Sin él ocurre lo contrario.
- **Audio:** no hay cambios en el DRC ni en el búfer. 0 subdesbordamientos en todas las ejecuciones con audio del banco y de la Ally.
- **PAL50 y PAL60** como referencias internas: MATCH (`combat`, `combat_full`, `mode_pal60`).

## 8. Commits

- IronGS `c7f7e58` (`Isaaki87/IronGS`, `main`): «hw: split the GS thread's presentation wait by call; present thread A/B (IN-544)».
- Tekken4NativeRecomp `127318f` (`main`): «F7.7B: Ally X measurements analysed, wait diagnostics, kit with telemetry and present-thread A/B (D-F7-16)», con el submódulo `irongs` en `c7f7e58`.
- Kit generado desde esos commits: `build/kit_ally.zip` (7 269 101 bytes). `t4native.exe` sha256 `606e69ae3516e3893575952eb7c68fcdc31e49b221d6d36e14ab00c58edad286`.
- Sin ISO, ELF, código traducido ni datos protegidos en ningún commit. `build/kit_ally.zip` no se versiona.

## 9. Pruebas físicas pendientes (usuario)

Kit: `build/kit_ally.zip` (privado). En la Ally X, **enchufada**, sin mando conectado (o sin tocarlo), con el resto de programas cerrados:

```
medir.cmd -Iso "D:\juegos\Tekken 4.iso" -Label turbo -Rondas 3
medir.cmd -Iso "D:\juegos\Tekken 4.iso" -Label w17 -Rondas 3
medir.cmd -Iso "D:\juegos\Tekken 4.iso" -Label w13 -Rondas 3
```

Unos 12–13 minutos por perfil. Opcional: una ronda con batería (`-Label turbo_bateria`) y una en ventana (`-Ventana`).

Qué se decidirá con esos datos:
1. **Capacidad real** sin presentación (`480p_max`) por perfil. Se sabrá si a 13 W el hilo de emulación por sí solo llega a 60.
2. **`480p_hilo` frente a `480p_ritmo`** (3 rondas alternas por perfil): activar el hilo de presentación por defecto solo si mejora P99 y fps en la Ally sin empeorar en el banco.
3. **Desglose de la espera en la Ally** (barrera, adquisición, envío o presentación) y reloj efectivo, temperatura y potencia medidos.
4. Siguiente optimización según el cuello medido, sin cambiar la simulación ni la calidad:
   - si manda el hilo de emulación: VU1, con las escrituras de `r.vf` y los flags perezosos de las macros VU0;
   - si manda el hilo GS: la traducción GIF de IronGS (≈9–12 ms por fotograma en la pelea).

Hasta entonces no se declara certificación física. La Ally X sigue sin certificar en 13 y 17 W.
