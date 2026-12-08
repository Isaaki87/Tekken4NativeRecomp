# Informe — Operación «Compás de Acero» (F9.3)

**Fecha:** 2026-12-08. **Autor:** Claude 1. **Rama:** `f93-compas`, desde `f92-tridente` (`73db512`). Sin fusionar: `main` sigue en la RC2.

## 1. Veredicto

**GO de laboratorio, CONDICIONADO a la prueba física, solo con ≥4 núcleos físicos.**

**Compás** es Tridente más cuatro cambios, cada uno medido por separado (§6):

| Cambio | Variable | Qué hace |
|---|---|---|
| E1c | `T4_GS_WAKE=2` | Despierta el hilo GS al instante en los eventos de fotograma, no en los datos GIF. |
| E3 | `T4_PACER=hr` | Una sola espera de alta resolución del pacer. |
| E7 | `T4_POLL_LATE=1` | Lee el mando justo antes de liberar cada fotograma. |
| E9 | `T4_VU_WAKE=1` | Avisa al hilo VU en cada envío, sin despertares perdidos. |

Todo está **desactivado por defecto**. Sin variables, el motor F9.3 se comporta como F9.2.

**Hallazgo principal: un defecto de F9.2 (Tridente), no de potencia.** El anillo VU pierde 1–3 despertares por cada 2 400 fotogramas. Cada uno es una parada de 35–50 ms: el hilo VU duerme hasta su espera de 50 ms con trabajo pendiente (§4.5).
- Aparece en el 78 % de las sesiones de Tridente: 14 de 18.
- Nunca aparece en secuencial.
- Casi siempre cae fuera de la ventana de combate medida, por eso F9.2 no lo vio.
- Explica fotogramas de 40–83 ms en sesiones completas de Tridente. Es una causa probable de parte de los fotogramas tardíos físicos [H, falta confirmarlo en la Ally].
- **E9 lo elimina: 0 despertares perdidos en las 18 sesiones con E9.**

**Banco, 16 hilos (4 rondas alternadas; secuencial de la certificación, 3 rondas).** P99.9, fotogramas >20 ms y tardíos se miden en el combate (1900–2400); la última fila mide la sesión completa.

| Métrica | Secuencial | Tridente | Compás final |
|---|---|---|---|
| Latencia interna de presentación (media / P99) | 3,13 / 12,30 ms | 3,15 / 11,08 ms | **0,65 / 7,20 ms** |
| Latencia mando → presentación (media / P99) | 22,39 / 31,61 ms | 29,25 / 37,61 ms | **17,32 / 24,85 ms** |
| P99.9 de fotograma | 20,58 ms | 18,88 ms | **18,00 ms** |
| Fotogramas >20 ms | 1 | 2 | **1** |
| Fotogramas tardíos del pacer (media por sesión) | 11 | 15 | **10** |
| Cambios de contexto por segundo | 1 924 | 1 928 | **1 565** |
| **Sesión completa:** fotogramas >33 ms / máximo / despertares VU perdidos | 0 / 25,4 ms / — | **7 / 82,7 ms / 3** | **0 / 24,2 ms / 0** |

- La latencia de presentación baja −79 % frente a Tridente.
- La latencia de mando baja −11,9 ms frente a Tridente y −5,1 ms frente a secuencial.
- Los cambios de contexto bajan −19 % frente a Tridente.
- **4C/4T, Compás final:** 0 fotogramas >17,7 ms en el combate, P99.9 16,99 ms, sesión completa sin fotogramas >33 ms y máximo 21,6 ms (§6.4).

**Equivalencia exacta:**
- 7/7 referencias IronGS MATCH (diferencia 0) en secuencial, Tridente, Compás sin E9 y Compás final;
- ciclos EE idénticos;
- hashes de audio idénticos a F9.2;
- 0 cortes de audio en las 62 sesiones de rendimiento;
- los controles negativos se detectan (2/2 con el Compás final).

**Coste:** el Compás final usa ≈1,0 ms de CPU por fotograma más que Tridente entre los tres hilos (25,4 frente a 24,4 ms; +4 %).
- Hilo GS: +0,9 ms (despertares más cortos y frecuentes).
- Hilo de emulación: +0,04 ms (E9 avisa ≈2 200 veces por fotograma).
- Hilo VU: +0,06 ms.
- Giro del pacer: ≈0,28 ms por fotograma.
- A cambio, −19 % de cambios de contexto.

**No es un ahorro de energía demostrado.** Son menos despertares, menos espera en la ruta crítica y algo más de CPU. Solo la Ally dirá el balance en batería (§9).

**Con 2 núcleos físicos, NO-GO:** el modo secuencial sigue siendo el más estable (§6.3, §6.4).

**IronGS no se ha modificado.** Los dos defectos de despertar están en la cola de mensajes del runtime (`queue.cpp`), con un parche nuevo (0017) que solo actúa con variables de entorno. La causa raíz del protocolo de bandera sigue abierta [H] (§4.4, §4.5).

La RC2 y los binarios de Tridente están intactos. No se ha publicado nada.

## 2. Restricciones del mandato

| Restricción | Cumplimiento |
|---|---|
| Sin HLE; sin tocar la lógica del juego ni la velocidad de simulación | Cumplido. Los ciclos EE y las imágenes son idénticos en todas las referencias. |
| Sin optimizar EE, VU0 ni microprogramas VU1 | Cumplido. Solo anfitrión (`host_sdl3.cpp`, `cpu_place.*`) y la cola de anillos del runtime. |
| IronGS sin modificar | Cumplido. El anillo de mensajes es del runtime `ps2-web-recomp`, no de IronGS. |
| Tekken Tag e IronRender | No modificados. Tekken Tag solo se consultó como referencia (lección de Sincronía de Hierro). |
| Sin 50 Hz, panorámico ni escalado | No tocado. |
| RC2 y binarios de Tridente | Intactos. `build/f92_tridente/bin/t4native.exe` = `0fafa0dd…` y `build/kit_tridente.zip` = `b0983f64…`. |
| Sin `recovery_test` ni recuperaciones desde GitHub | Cumplido. |
| Sin publicar; proyecto <15 GB | Cumplido. 5,4 GB (§10). |
| Límite estricto de 60 FPS | Cumplido. No se midió ni optimizó modo sin límite. Ningún fotograma <15,67 ms en las 30 sesiones (columna `early` = 0). |
| Datos físicos del usuario | Tomados tal como se reportaron. **NO recalculados:** los ZIP originales del 8 de diciembre están en la Ally / ChatGPT, no aquí. |

## 3. Datos físicos de partida (del usuario, no recalculados)

| Perfil (Ally X) | Secuencial | Tridente | Tridente sin límite |
|---|---|---|---|
| Turbo | 59,12 | 59,72 | 98,93 |
| Silencioso 13 W | 53,05 | 57,00 | 72,37 |
| Rendimiento 17 W | 58,51 | 59,86 | 97,39 |

- A 17 W los ventiladores no se oyen y la temperatura es de 40 °C.
- Tridente aumenta la latencia interna de presentación y las esperas del GS.

**Pregunta del mandato:** por qué, con capacidad de 72–99 fps, el juego acompasado no sostiene 60.

## 4. Fase A — auditoría

### 4.1 Cadena de un fotograma

- **Secuencial:** el EE ejecuta el VU1 en línea.
- **Tridente:**
  - el EE publica los paquetes VIF1 en el anillo VU;
  - el hilo VU1 los ejecuta y publica en el anillo de render;
  - el hilo GS (IronGS) los dibuja y presenta.
- **`on_vblank` del anfitrión**, una vez por VBlank del juego, antes de la VBlank del GS:
  1. lee eventos y mando (`poll_events`);
  2. espera la presentación del fotograma anterior (`wait_vblanks`; un fotograma en vuelo);
  3. el pacer duerme hasta la hora prevista (margen de 0,5 ms);
  4. libera el fotograma siguiente.

### 4.2 Hallazgos

| # | Hallazgo | Evidencia | Efecto |
|---|---|---|---|
| A1 | **El hilo GS solo despierta por tiempo agotado.** En Windows, `Ring::post` publicaba el contador atómico pero nunca notificaba `wake_cv_`, ni con `make_prompt`. El hilo GS dormía con `wait_render_work(4)` y despertaba a los 4 ms. | Patch 0017, estadísticas: edad media del primer mensaje pendiente al despertar 2,7–2,8 ms; 610–760 despertares por sesión con edad >4 ms; 2,7 despertares GS por fotograma, todos por tiempo agotado. | En la ruta crítica. El EE espera la presentación anterior (`wait_vblanks`), y esa presentación espera a que el GS despierte. Se pierden 0–4 ms (media ≈2,8) **en cada fotograma**. Explica la latencia de presentación de ≈3 ms y la mayor parte de la cola de P99. |
| A2 | **`SDL_DelayPrecise` duerme en rebanadas de 1 ms y luego gira.** | Código de SDL3: `SDL_SYS_DelayNS(1 ms)` en bucle y giro final. | Unos 10 despertares por fotograma del hilo de emulación, que con Tridente duerme ≈9,5 ms. Cada despertar es un cambio de contexto y una salida de estado de reposo. |
| A3 | **Anillo VU:** giro de 20 µs y espera de 50 ms. | 2,35 sueños por fotograma; 72–87 retornos por giro por fotograma. | Ya es inmediato (se notifica). Variar el giro empeora (§6.1, E2). |
| A4 | **Latencia de mando con un fotograma de más.** El mando se leía al principio de `on_vblank`, antes de la espera del pacer. El fotograma liberado después se presenta en la VBlank siguiente. | Latencia mando → presentación: secuencial 22,4 ms, Tridente 29,4 ms. | En Tridente la lectura queda ≈9,5 ms antes de liberar el fotograma. |
| A5 | **Modo de presentación.** Vulkan Mailbox; adquirir, enviar y presentar ≈0,1–0,2 ms por fotograma (kit). | Lección de Tekken Tag (Sincronía de Hierro): FIFO/FifoRelaxed causó bloqueos y cortes de audio. | **No se cambia el modo de presentación.** |
| A6 | **Frecuencia en el banco:** 3,0 GHz constantes en todas las sesiones (PDH). | — | Aquí no hay escalado de frecuencia. El efecto de los estados de reposo en la Ally queda como hipótesis (§4.6). |

### 4.3 Por qué hay tanta diferencia entre sin límite y acompasado

**Sin límite**, los anillos nunca se vacían:
- el hilo GS no duerme y el pacer no espera;
- los defectos A1 y A2 no aparecen;
- se mide caudal: unos 7 ms de EE y 8,4 ms de GS por fotograma en el banco.

**Acompasado**, cada fotograma tiene una cadena en serie:
1. el EE espera la presentación anterior;
2. esa presentación espera a que despierte el GS (A1: 0–4 ms, media ≈2,8 ms);
3. el pacer duerme en rebanadas (A2).

Con presupuesto holgado (Turbo), la cadena cabe. Con 13 W, el trabajo ronda 14 ms (72 fps sin límite = 13,8 ms de media) y los ≈3 ms de espera del GS ya no caben, así que hay fotogramas tardíos.

**No es falta de potencia: es latencia de planificación sumada al trabajo.** Esto se ve también en el banco:
- con 2 núcleos físicos sale la misma cola (§6.3);
- con despertar inmediato desaparece la espera del GS: edad 2,8 → 0,02 ms.

**Correlación frente a causalidad:**
- La causalidad de A1 está demostrada por intervención. Con despertar inmediato (E1), la latencia de presentación baja de 2,9 a 0,5 ms con el mismo trabajo, el mismo EE y el mismo GS.
- Por la misma vía, un tiempo agotado de 50 ms con un despertar defectuoso (§4.4) produce fotogramas de 45 ms.

### 4.4 Defecto de despertar perdido [H] — documentado, sin causa raíz

Con `T4_GS_WAKE=1` y el tiempo agotado subido a 50 ms (`wto50`), aparecen fotogramas de 42–45 ms. La causa: se pierden 15–26 despertares del anillo de render por cada 2 400 fotogramas, con el protocolo de bandera `consumer_waiting_` (exchange + notify bajo mutex).

La notificación incondicional (`PS2_RING_FORCE_NOTIFY=1`, diagnóstico) los elimina:

| | Sin notificación incondicional | Con ella |
|---|---|---|
| Edad máxima | 52 ms | 0,26 ms |
| Fotogramas malos | 15 | 0 |

- El protocolo parece correcto en papel. La causa raíz no se ha encontrado; se registra como [H] en D-F9-3.
- **Mitigación en Compás:** `T4_GS_WAKE=2` notifica **siempre**, sin depender de la bandera, en los mensajes de evento (máscara: todos los tipos salvo `kGif`, `kWrap` y `kPath3Idle`).
- Los datos GIF se acumulan hasta el siguiente evento, el giro de 20 µs o el tiempo agotado de 4 ms, que se mantiene como red de seguridad.
- No está en IronGS: está en la cola de mensajes del runtime (`runtime/src/gs/queue.cpp`).

### 4.5 El mismo despertar perdido en el anillo VU (defecto previo de F9.2) [V]

**Cómo apareció:**
- En la primera prueba local del kit, el Compás de entonces (sin E9) tuvo fotogramas de 37–62 ms.
- En esos fotogramas: `vu_idle_ms` ≈ 50 ms, el EE a ≈2 ms de CPU, el GS ocioso y `lag_ms` de 35–43 ms.
- Los tres hilos esperaban; la VBlank del fotograma estaba en el anillo VU y el hilo VU dormía hasta su espera de 50 ms.

**Confirmación con las estadísticas del parche 0017:**
- edad máxima del trabajo pendiente en el anillo VU: 50,6–52,0 ms en la mayoría de sesiones de Tridente y de Compás sin E9;
- con notificación incondicional: 0,3 ms.
- No depende de Compás:
  - el motor F9.2 original (`tri92`) lo tiene en 2 de 2 sesiones;
  - Tridente del motor F9.3, en 14 de 18.

**Por qué no se vio en F9.2:** las métricas se tomaban en la ventana de combate, y estas paradas caen casi siempre fuera.

| Configuración (sesiones) | Despertares VU perdidos (sesión completa) | Sesiones afectadas |
|---|---|---|
| Tridente F9.2 original `tri92` (2) | 2 | 2 |
| Tridente motor F9.3, 16t (12) | 15 | 9 |
| Tridente, 4C/4T (2) | 1 | 1 |
| Tridente, 2C/4T + 2C/2T (4) | 6 | 4 |
| Compás sin E9, 16t (10) | 11 | 7 |
| Compás sin E9, 4C/4T (4) | 13 | 3 |
| Compás sin E9, 2C/4T + 2C/2T (4) | 125 | 4 |
| **Tridente + E9 (`triV`), 16t y 2C (8)** | **0** | 0 |
| **Compás final (E9), 16t, 4C/4T y 2C (10)** | **0** | 0 |

- **Criterio:** fotograma con el hilo VU en espera >45 ms, el EE esperando la presentación (`lag_ms` >20) y el GS ocioso (>20 ms).
- Un fotograma de 88 ms de `triV` en 2C/4T tenía el GS bloqueado fuera de su espera (`gs_idle` 0, durante una carga): no es un despertar perdido y queda excluido.

- **Corrección E9:** `Ring::notify_always` (parche 0017) y `T4_VU_WAKE=1`. Cada envío al anillo VU notifica la variable de condición, sin mirar la bandera.
  - Coste medido en la ruta del EE: +0,04 ms por fotograma, dentro del ruido.
  - Además elimina la mayor parte de la degradación de Compás sin E9 con 2 núcleos.
- La causa raíz es la misma [H] que en §4.4.
  - En los dos anillos, el protocolo de bandera (`consumer_waiting_` exchange y notificación bajo mutex) pierde despertares en Windows.
  - Con notificación incondicional no se pierden.
  - Revisado línea a línea: la ordenación en x86 y el predicado bajo el mutex parecen correctos. No se ha encontrado la carrera.
  - Queda abierto: reproducirlo en una prueba aislada del anillo, con estrés de contención.

### 4.6 Hipótesis para la Ally (no medibles en el banco)

- **[H] Estados de reposo y frecuencia.** Los despertares A1 y A2 (≈13 por fotograma entre GS y pacer) impiden que los núcleos se queden en reposo profundo, o los sacan de él con retraso de salida. A 13 W, eso suma latencia de reactivación a cada fotograma.
- Compás reduce los despertares, pero añade ≈0,28 ms de giro por fotograma (pacer `hr`). El balance en batería solo lo da la prueba física.

## 5. Implementación (rama `f93-compas`)

### 5.1 Parche 0017 del runtime: estadísticas y máscara de despertar del anillo

- Archivo: `patches/ps2-web-recomp/0017-ring-wake-statistics.patch`, 10 074 B, SHA-256 `73b94673694ca420a6a28e68f7e251d1df7bb9cb14f3fe34da33406297ac7327`. Registrado en `deps.lock.json`.
- `Ring::track_wakes` y `Ring::wake_stats`: esperas, sueños con y sin trabajo, retornos por giro, y edad del primer mensaje pendiente (media, máximo, >1/2/4 ms). Solo con `T4_RING_STATS=1`.
- `Ring::wake_mask` y `ps2::render_ring_wake_on_events()`: notificación incondicional por tipo de mensaje (§4.4).
- `Ring::notify_always` y `ps2::vu_ring_notify_always()`: cada envío al anillo VU notifica (E9, §4.5).
- `PS2_RING_FORCE_NOTIFY`: solo diagnóstico.
- Sin variables, el comportamiento es idéntico al de 0016.

### 5.2 Anfitrión (`native/host_sdl3.cpp`, `native/cpu_place.*`)

**Selección de modo:**

| Variable | Valores | Defecto |
|---|---|---|
| `T4_PACER` | `sdl` (`SDL_DelayPrecise`), `hr`, `sleep` | `sdl` |
| `T4_POLL_LATE=1` | Lee el mando después de la espera del pacer, justo antes de liberar el fotograma. | apagado |
| `T4_GS_WAKE` | `1`: todos los mensajes; `2`: solo eventos | apagado |
| `T4_GS_TIMEOUT_MS` | 1–100 | 4 |
| `T4_GS_SPIN_US` | 0–1000 | 20 |
| `T4_RING_STATS=1` | Estadísticas de anillo | apagado |
| `T4_VU_WAKE=1` | Cada envío al anillo VU avisa al hilo VU (E9) | apagado |

- **`T4_PACER=hr`:** un solo `SDL_DelayNS` (temporizador de alta resolución) hasta la hora menos un margen adaptativo, y luego giro con `pause`.
  - El margen sigue el mayor exceso reciente más 50 µs, con decaimiento de 0,98, entre 50 µs y 1,5 ms.
  - Valores medidos: exceso máximo 0,9–1,25 ms, margen final 0,42–0,55 ms, giro 0,28 ms por fotograma.
- **`T4_PACER=sleep`:** el sueño de alta resolución sin giro.

**Medición:**
- CPU real por hilo (emulación, GS, VU) con `QueryThreadCycleTime` convertido a ms con el TSC calibrado contra QPC.
- Columnas nuevas en `frametimes.csv`: `emu_cpu_ms`, `gs_cpu_ms`, `vu_cpu_ms`, `input_latency_ms`.
- Totales en `native_stats.json`: `pacer_*`, `ring_gs_*`, `ring_vu_*`, `cpu_*_ms_total`, `input_latency_ms_p50/p99`.

**Corrección de medida:** la latencia mando → presentación se emparejaba con la lectura de un fotograma de más (`poll_hist`). Los valores de las campañas 1–2 (§6.1–6.2) salen exactamente un periodo (16,67 ms) cortos. Las comparaciones entre configuraciones dentro de esas campañas siguen siendo válidas. La certificación (§6.3) usa la medida corregida.

## 6. Fase B — experimentos aislados y Fase C — certificación

**Banco:** Ryzen 7 5700X3D (8C/16T, 3,0 GHz), RTX 4080 SUPER, Windows 11.

**Método:**
- `perf_baseline --route 480p --window --paced`: el juego tal como se juega, 60 Hz, audio y DRC activos.
- Ventana de combate: fotogramas 1900–2400.
- Orden de configuraciones rotado por ronda.
- Afinidad de proceso heredada: 16t `0xFFFF`, 4C/4T `0x55`, 2C/4T `0x0F`, 2C/2T `0x05`.
- Telemetría PDH: cambios de contexto de todos los hilos del proceso (mediana por muestra) y frecuencia.
- Script: `perf.py`; agregados en `build/f93_compas/perf/aggregate_{indiv,combo,cert}.json`.

**Leyenda de columnas:**
- `lat`: latencia interna de presentación (liberación → presentado).
- `ilat`: latencia mando → presentación.
- `CPU/f`: suma de CPU de los tres hilos por fotograma.
- `ctx/s`: cambios de contexto por segundo.
- `GS desp./f`: despertares del hilo GS por fotograma.

### 6.1 Campaña 1 — cada cambio por separado (16t, 2 rondas)

`ilat` sin corregir: un periodo corto.

| Config | Cambio sobre Tridente | fps | P99.9 | >17,7 | >33 | tardíos | lat (media/P99) | ilat | CPU GS/f | ctx/s | Veredicto |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `seq` | (secuencial) | 59,91 | 20,32 | 10 | 0 | 18 | 3,11 / 11,14 | 5,80 | 8,48 | 1 676 | referencia |
| `tri` | — | 60,00 | 17,61 | 1 | 0 | 10 | 2,93 / 9,91 | 12,53 | 8,40 | 1 808 | referencia |
| `tri92` | motor F9.2 | 59,98 | 17,99 | 3 | 0 | 10 | 2,95 / 11,37 | — | — | 1 888 | control: = `tri` ✔ |
| `wake` (E1) | GS despierto en todo mensaje, giro 20 µs | 60,00 | 17,11 | 0 | 0 | 4 | **0,50 / 5,12** | 10,07 | **10,61 (+26 %)** | 1 995 | mejora latencia, cuesta CPU GS |
| `wake0` (E1b) | ídem sin giro | 60,00 | 16,74 | 0 | 0 | 4 | 0,51 / 6,43 | 9,97 | 10,43 | 2 005 | 224 despertares GS/f: **descartado** |
| `vuspin0` (E2) | anillo VU sin giro | 59,66 | **38,26** | 7 | **2** | 14 | 3,05 / 16,00 | 12,70 | 8,45 | 1 900 | **NO-GO** (37 sueños VU/f) |
| `vuspin100` (E2) | giro VU 100 µs | 59,97 | 21,07 | 1 | 0 | 8 | 3,03 / 13,32 | 12,63 | 8,48 | 1 722 | sin ganancia: descartado |
| `hr` (E3) | pacer de una espera | 60,00 | 17,33 | 0 | 0 | 12 | 3,02 / 11,55 | 12,71 | 8,36 | **1 456 (−19 %)** | GO parcial: menos despertares |
| `sleep` (E3b) | sueño sin giro | 59,98 | 17,27 | 0 | 0 | 11 | 3,21 / 12,32 | 12,83 | 8,48 | 1 505 | más fluctuación (exceso del sueño hasta 1,4 ms) |
| `late` (E7) | mando tras la espera | 60,00 | 17,19 | 0 | 0 | 9 | 2,97 / 9,99 | **2,97** | 8,42 | 1 885 | GO: −9,6 ms de latencia de mando |
| `seqwake` | E1 en secuencial | 59,80 | 21,00 | 21 | 0 | 27 | 0,85 / 13,27 | 3,15 | 11,32 | 1 741 | **NO-GO**: peor estabilidad |
| `wto50` (E4) | E1 sin giro + espera GS 50 ms | **57,23** | **47,21** | 29 | **29** | 24 | 2,37 / 45,28 | 12,71 | 10,23 | 2 095 | **NO-GO**: descubre §4.4 |

### 6.2 Campaña 2 — combinaciones (16t, 3 rondas; diagnóstico `wto50f` 1 ronda)

`ilat` sin corregir: un periodo corto. En la versión con mando tardío, `ilat` = `lat`.

| Config | fps | P99.9 | >17,7 | tardíos | lat (media/P99) | ilat | CPU GS/f | ctx/s | Nota |
|---|---|---|---|---|---|---|---|---|---|
| `seq` | 59,93 | 20,23 | 10 | 12 | 3,12 / 11,34 | 5,64 | 8,43 | 1 999 | |
| `tri` | 59,99 | 18,16 | 1 | 6 | 3,14 / 12,08 | 12,83 | 8,51 | 2 104 | |
| `wake` (E1) | 60,00 | 17,21 | 0 | 7 | 0,89 / 9,38 | 10,47 | 10,30 | 2 191 | |
| `wakeev` (E1c: solo eventos) | 60,00 | 17,26 | 0 | 4 | **0,55 / 8,02** | 10,17 | **8,87** | 2 135 | misma latencia que E1, coste GS 1/5 |
| **`compas`** (E1c+E3+E7) | 60,00 | **17,02** | 0 | **3** | 0,82 / 8,21 | 0,82 | 8,91 | **1 864** | candidato |
| `compasW` (E1+E3+E7) | 60,00 | 16,95 | 0 | 5 | 0,66 / 7,45 | 0,66 | 10,57 | 1 820 | +1,7 ms CPU GS: descartado |
| `compasS` (E1c+sleep+E7) | 60,00 | 17,20 | 0 | 4 | 0,56 / 9,35 | 0,56 | 9,02 | 1 741 | ver §6.3 |
| `wto50` | 58,07 | 47,30 | 11 | 22 | 2,05 / 44,23 | — | 10,21 | 2 023 | 10 fotogramas >33 ms |
| `wto50f` (+ notificación incondicional) | 60,00 | 17,09 | 0 | 4 | 0,51 / 7,92 | — | 10,50 | 1 903 | 0 fotogramas >33: **demuestra §4.4** |

### 6.3 Campaña 3 (certificación) — motor sin E9, medida corregida

16t: 3 rondas (6–8). 4C/4T, 2C/4T y 2C/2T: 2 rondas (6–7). Orden rotado.

| Núcleos | Config | fps | P99 | P99.9 | >17,7 / >20 / >33 | tardíos | lat media / P99 | ilat media / P99 | CPU emu+GS+VU por fotograma | GS desp./f | edad GS media | ctx/s | audio |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 16t | seq | 59,93 | 17,39 | 20,58 | 11 / 1 / 0 | 11 | 3,13 / 12,30 | 22,39 / 31,61 | 13,75+8,40+0 = 22,15 | 2,69 | 2,81 ms | 1 924 | 0 cortes |
| 16t | tri | 59,98 | 16,94 | 20,14 | 1 / 1 / 0 | 9 | 3,09 / 11,11 | 29,35 / 37,86 | 7,27+8,42+8,36 = 24,05 | 2,74 | 2,72 ms | 2 091 | 0 |
| 16t | **compas** | **60,00** | **16,79** | **17,25** | **1 / 0 / 0** | **7** | **0,88 / 8,25** | **17,55 / 25,36** | 7,17+8,87+8,38 = 24,42 | 3,22 | **0,02 ms** | **1 784** | 0 |
| 16t | compasS | 59,91 | 17,16 | 26,87 | 1 / 1 / **1** | 8 | 0,74 / 9,47 | 17,43 / 26,14 | 6,90+8,92+8,36 = 24,18 | 3,29 | 0,02 ms | 1 661 | 0 |
| 4C/4T | seq | 59,97 | 17,13 | 19,31 | 4 / 0 / 0 | 7 | 2,95 / 12,58 | 22,27 / 30,86 | 13,76+8,57 = 22,33 | 2,71 | 2,83 ms | 1 982 | 0 |
| 4C/4T | tri | 60,00 | 17,01 | 17,50 | 1 / 0 / 0 | 8 | 3,01 / 11,01 | 29,21 / 37,10 | 7,28+8,58+8,33 = 24,19 | 2,73 | 2,65 ms | 2 025 | 0 |
| 4C/4T | **compas** | **60,00** | **16,84** | **17,45** | **0 / 0 / 0** | **5** | **0,83 / 10,03** | **17,50 / 26,91** | 7,23+8,96+8,40 = 24,59 | 3,22 | 0,02 ms | **1 695** | 0 |
| 2C/4T | seq | **59,20** | 21,72 | **24,34** | 74 / 25 / **0** | 64 | 3,26 / 13,72 | 22,20 / 31,90 | 14,35+8,90 = 23,25 | 2,67 | 2,90 ms | 1 890 | 0 |
| 2C/4T | tri | 58,07 | 26,54 | 53,48 | 124 / 39 / 2 | 112 | 11,93 / 26,52 | 38,65 / 62,24 | 24,10 | 2,38 | 3,07 ms | 1 891 | 0 |
| 2C/4T | compas | 57,41 | 26,07 | 53,95 | 170 / 75 / 5 | 152 | 10,84 / 25,72 | 28,26 / 53,87 | 25,28 | 2,95 | 0,80 ms | 2 153 | 0 |
| 2C/2T | seq | **58,17** | 23,46 | **31,70** | 140 / 65 / **0** | 100 | 5,49 / 20,86 | 25,05 / 43,84 | 22,99 | 2,54 | 3,08 ms | 1 871 | 0 |
| 2C/2T | tri | 56,29 | 29,52 | 67,94 | 215 / 98 / 9 | 160 | 13,38 / 29,51 | 40,93 / 69,52 | 24,61 | 2,30 | 3,07 ms | 2 020 | 0 |
| 2C/2T | compas | 57,33 | 37,39 | 54,22 | 139 / 50 / 10 | 161 | 10,52 / 36,15 | 27,96 / 61,67 | 24,18 | 3,08 | 0,69 ms | 2 176 | 0 |

**Lectura:**

1. **16t y 4C/4T: Compás mejora todas las métricas de estabilidad y latencia frente a Tridente y a secuencial**, sin fotogramas >20 ms.
   - El único >17,7 ms en 16t mide 18,0 ms (sesión 8).
   - La latencia mando → presentación de Compás (17,5 ms ≈ un periodo más ≈0,9 ms) es la mínima posible con un fotograma en vuelo.
   - Tridente la había empeorado en +7 ms respecto a secuencial (A4).
2. **`compasS` (sin giro) se descarta:**
   - una sesión con un fotograma de 46 ms;
   - el sueño de alta resolución se pasa hasta 1,4 ms y, sin margen, el fotograma llega tarde.
3. **2 núcleos físicos: NO-GO para Tridente y para Compás.**
   - El modo secuencial es el mejor: 0 fotogramas >33 ms.
   - Con 2 núcleos, despertar antes el GS le hace competir con el EE y el VU por el mismo núcleo: más fotogramas >17,7 ms en 2C/4T (170 frente a 124).
   - Se mantiene el modo secuencial para ese hardware, como pedía el mandato.
4. **Simulación:** ciclos EE idénticos (11 955 776 316) en las 30 sesiones; 0 cortes de audio en todas, también con 2 núcleos.
5. **CPU:** Compás gasta +0,37 ms por fotograma frente a Tridente, en el hilo GS (más despertares cortos: 3,2 frente a 2,7 por fotograma).
   - En contrapartida, −15 % de cambios de contexto del proceso y −2,2 ms de espera en la ruta crítica.
   - Tridente ya costaba +1,9 ms por fotograma frente a secuencial (sincronización entre hilos).
   - **No se demuestra ahorro energético en el banco.** El mandato pide «reducir despertares, esperas y consumo»: lo primero sí, lo último pendiente de la Ally.

### 6.4 Campaña 4 — despertar VU (E9), motor final

16t: 4 rondas (10–13). 4C/4T, 2C/4T y 2C/2T: 2 rondas. Orden rotado. Combate 1900–2400, más una tabla de sesión completa (fotograma ≥10).

| Núcleos | Config | fps | P99 | P99.9 | >17,7 / >20 / >33 | tardíos | lat media / P99 | ilat media / P99 | CPU emu+GS+VU por fotograma | ctx/s | audio |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 16t | tri | 59,98 | 16,88 | 18,88 | 3 / 2 / 0 | 15 | 3,15 / 11,08 | 29,25 / 37,61 | 7,38+8,50+8,49 = 24,37 | 1 928 | 0 |
| 16t | triV (E9) | 59,98 | 16,83 | 18,32 | 6 / 1 / 0 | 13 | 3,10 / 12,15 | 29,18 / 39,02 | 7,42+8,43+8,40 = 24,25 | 1 814 | 0 |
| 16t | compas (sin E9) | 59,85 | 18,24 | 26,36 | 8 / 7 / **1** | 12 | 0,71 / 10,26 | 17,42 / 27,30 | 7,27+9,22+8,51 = 25,00 | 1 450 | 0 |
| 16t | **compasV (final)** | **59,99** | **16,77** | **18,00** | 2 / 1 / **0** | **10** | **0,65 / 7,20** | **17,32 / 24,85** | 7,42+9,39+8,55 = 25,36 | 1 565 | 0 |
| 4C/4T | compas (sin E9) | 60,00 | 16,84 | 17,21 | 0 / 0 / 0 | 10 | 0,99 / 7,47 | 17,65 / 24,14 | 24,75 | 1 736 | 0 |
| 4C/4T | **compasV (final)** | **60,00** | 16,85 | **16,99** | **0 / 0 / 0** | **6** | **0,69** / 9,51 | **17,36** / 26,18 | 25,04 | 1 621 | 0 |
| 2C/4T | seq | 57,44 | 26,52 | 33,74 | 163 / 91 / 2 | 130 | 4,55 / 23,98 | 24,03 / 49,77 | 23,98 | 1 616 | 0 |
| 2C/4T | triV | 57,81 | 24,39 | 31,61 | 161 / 59 / 1 | 136 | 12,39 / 24,30 | 38,96 / 58,43 | 25,41 | 2 010 | 0 |
| 2C/4T | compasV | 58,54 | 23,33 | 30,94 | 116 / 46 / 1 | 100 | 9,98 / 23,31 | 27,06 / 45,04 | 25,45 | 2 511 | 0 |
| 2C/2T | seq | **58,98** | 23,02 | **28,49** | 78 / 35 / **0** | 62 | 4,47 / 21,60 | 23,74 / 41,81 | 22,52 | 1 935 | 0 |
| 2C/2T | triV | 57,60 | 25,82 | 30,65 | 191 / 61 / 0 | 157 | 13,36 / 25,81 | 40,33 / 58,25 | 24,18 | 2 116 | 0 |
| 2C/2T | compasV | 57,39 | 26,64 | 40,01 | 177 / 71 / 7 | 156 | 11,91 / 25,93 | 29,34 / 53,00 | 24,89 | 2 538 | 0 |

**Sesión completa** (fotograma ≥10: arranque, menús, carga y combate). Fotogramas >17,7 ms incluyen las cargas, que son normales en todos los modos.

| Config | Sesiones | >33 ms | P99.9 medio | máximo | despertares VU perdidos |
|---|---|---|---|---|---|
| seq 16t (certificación) | 3 | 0 | 20,11 | 25,36 | — |
| tri 16t | 4 | 7 | 25,33 | 82,66 | 3 |
| triV 16t | 4 | 1 | 20,41 | 48,49 | 0 |
| compas 16t | 4 | 8 | 29,06 | 75,10 | 6 |
| **compasV 16t** | 4 | **0** | **20,68** | **24,20** | **0** |
| compas 4C/4T | 2 | 9 | 37,54 | 52,33 | 10 |
| **compasV 4C/4T** | 2 | **0** | **20,21** | **21,63** | **0** |
| seq 2C/4T | 2 | 3 | 30,13 | 42,48 | — |
| compasV 2C/4T | 2 | 1 | 26,00 | 36,40 | 0 |
| seq 2C/2T | 2 | 0 | 26,99 | 31,26 | — |
| compasV 2C/2T | 2 | 8 | 36,30 | 41,33 | 0 |

**Lectura:**

1. **E9 es necesario.**
   - Sin E9, Tridente y Compás tienen paradas de 40–83 ms por sesión.
   - Con E9, 0 paradas en 16t y 4C/4T, y la sesión completa queda al nivel de secuencial: P99.9 ≈20 ms y máximo ≈24 ms.
2. **E9 solo (`triV`) no basta.** Quita las paradas largas, pero mantiene la latencia y los tardíos de Tridente: sin E1c el GS sigue despertando a los 4 ms.
3. **2 núcleos físicos:** el ruido entre campañas es grande (secuencial 2C/4T: 0 fotogramas >33 en la certificación, 2 aquí).
   - En 2C/2T, secuencial es claramente mejor.
   - En 2C/4T, Compás final empata o mejora ligeramente.
   - **Se mantiene secuencial por debajo de 4 núcleos físicos.** Es la opción conservadora que pide el mandato.

### 6.5 Equivalencia (Fase C)

**Método:** `run_diag --gs irongs --expect-vk games/tekken4/vulkan/<ref> --expect-sim games/tekken4/<ref>`. Compara fotogramas, ciclos EE, fallos y miniaturas 4×4 (límite 12). Script `equiv.py`; resultados en `build/f93_compas/equiv_*.json`.

| Prueba | Resultado |
|---|---|
| 7 referencias (`combat`, `combat_full`, `combat_paul`, `diag`, `mode_480p`, `mode_pal60`, `practice`) × {secuencial, Tridente, Compás} | **21/21 MATCH**, diferencia 0, 0 fotogramas fuera; ciclos EE idénticos por referencia (p. ej. `combat_full` 67 829 810 777). |
| Audio del juego (`T4_AUDIO_HASH`), `combat` y `mode_480p` × {secuencial, Tridente, Compás, Compás repetido} | **Hash idéntico** y igual a F9.2: `891b20e4ebf1f9f8` (2 301 220 muestras) y `ef5c3dea0ece6f61` (1 943 140). |
| Control negativo con Compás: descartar el paquete VIF1 n.º 1 000 en el lado VU (`PS2_VU_NEG_DROP=1000`) | **Detectado:** MISMATCH de simulación (`faults`) y diferencia 178 en 19 de 24 fotogramas. |
| Control de H3 con Compás (`PS2_VU_NO_MEM_FLUSH`) | MATCH. **No informativo**, como en F9.2 (los 2 048 accesos son del arranque). |
| Campañas de rendimiento (§6.3) | Ciclos EE idénticos en las 30 sesiones; 0 cortes de audio. |
| **Compás final** (con `T4_VU_WAKE=1`, motor final) × 7 referencias; secuencial × 7 con el motor final | **14/14 MATCH**, diferencia 0, ciclos EE idénticos. |
| Audio, Compás final, `combat` y `mode_480p`, dos veces cada uno | Hash idéntico: `891b20e4ebf1f9f8` y `ef5c3dea0ece6f61`. |
| Controles negativos con el Compás final: descartar el paquete VIF1 n.º 1 000 o n.º 300 000 | **2/2 detectados:** diferencia 178 (MISMATCH `faults`) y 231, en 19 y 13 de 24 fotogramas. |
| Campaña 4 (§6.4) | Ciclos EE idénticos en las 32 sesiones; 0 cortes de audio. |

## 7. Hipótesis descartadas

| Hipótesis | Resultado |
|---|---|
| «Falta potencia de CPU» | No en el banco. El trabajo es ≈7 ms con presupuesto de 16,67; la latencia de presentación venía de esperas (A1), no de trabajo. |
| Despertar el GS en cada mensaje (E1 / `compasW`) | Misma latencia que solo eventos, pero +1,7–2,2 ms de CPU GS por fotograma. Descartado por eficiencia. |
| Despertar sin giro (`wake0`) | 224 despertares GS por fotograma. Descartado. |
| Subir la espera del GS a 50 ms para despertar menos (`wto50`) | Fotogramas de 45 ms por despertar perdido (§4.4). NO-GO. |
| Quitar el giro del anillo VU (`vuspin0`) o subirlo a 100 µs | Peor (fotogramas >33 ms) o sin ganancia. Se queda en 20 µs. |
| Despertar inmediato en secuencial (`seqwake`) | Más fotogramas tardíos: el GS compite con el EE. NO-GO. |
| Solo E9 sobre Tridente (`triV`) | Quita las paradas largas, pero no la latencia ni los tardíos (§6.4). Insuficiente sin E1c. |
| Pacer de solo sueño (`sleep` / `compasS`) | Exceso del sueño hasta 1,4 ms; fotograma de 46 ms. Descartado; se queda el giro corto adaptativo. |
| Cambiar el modo de presentación (FIFO) | No probado a propósito: la lección de Tekken Tag (cortes de audio) lo desaconseja; Mailbox se mantiene. |

## 8. Riesgos

1. **Defecto [H] de despertar perdido (§4.4, §4.5):** Compás lo esquiva en los dos anillos (GS: notificación incondicional en eventos y espera de 4 ms como red; VU: notificación en cada envío), pero no tiene causa raíz. No subir `T4_GS_TIMEOUT_MS` mientras siga abierto. **Tridente sin E9 (el kit F9.2) tiene el defecto:** sus resultados físicos pueden incluir esas paradas.
2. **Pocos núcleos:** con 2 núcleos físicos, Compás y Tridente empeoran (§6.3). La integración necesita la regla «≥4 núcleos físicos»; si no, secuencial.
3. **Consumo:** +0,37 ms de CPU GS y ≈0,28 ms de giro del pacer por fotograma, frente a −15 % de cambios de contexto. El balance energético en batería es desconocido hasta la prueba física.
4. **Contención con otras cargas.** El primer kit (Compás sin E9) tuvo paradas de 37–62 ms, que llevaron a §4.5. Con E9 desaparecen en el banco libre (§9). Con 2 núcleos físicos, Compás sigue sufriendo con la contención: secuencial por debajo de 4 núcleos.
5. **Checkout de `deps/`:** ahora es pin + 0001–0017. Para compilar `f92-tridente` hay que dejarlo en 0001–0016, y para `main` (RC2) en 0001–0015, porque `fetch_deps` rechaza otra serie.
6. **Ámbito de la equivalencia:** las rutas de referencia de Tekken 4.

## 9. Validación física — `kit_compas.zip`

- Archivo: `build/kit_compas.zip`, 7 329 566 B, SHA-256 `6a0c15f57ac1a4d336c32a42ce8076582b6a3c36c5ea3ad7cf7c543a9e4e1b27`.
- Motor: `t4native.exe` `1da6ad5d66a8bd58003e05c63c0bdbc2bd56bae6fb55123a1cd57fc8b5ad8538`. **Privado:** lleva el código traducido. Sin datos del disco (el ELF se lee del ISO del usuario).
- `medir.cmd -Iso "<ISO>" -Label compas_17w_bat -Rondas 3 -Compas`, y después `compas_13w_bat`. Ambas con batería. Cada ronda ejecuta, con el orden rotado:
  - `480p_juego` (secuencial, como la RC2);
  - `480p_juego_vu` (Tridente);
  - `480p_juego_compas` (Compás final: `T4_VU_THREAD=1 T4_GS_WAKE=2 T4_PACER=hr T4_POLL_LATE=1 T4_VU_WAKE=1`).
- Sin sesiones de capacidad: se mide el juego a 60 Hz.
- Registros automáticos: tiempos, estadísticas, telemetría (CPU, frecuencia, batería) en `results_<etiqueta>.zip`. Lectura: `python tools/kit_report.py results_<etiqueta>.zip`. Nueva ruta `480p_juego_compas`.

**Prueba local en el banco** (kit final, `-Rondas 3 -Ventana -Compas`, banco libre): **9/9 sim MATCH**, 0 cortes de audio. Resumen en `build/f93_compas/kit_prueba_lab.txt`; resultados borrados.

| Sesión (3 rondas) | fps del combate | P99.9 del combate (peor) | latencia de presentación | mando → presentación | despertares VU perdidos (sesión completa) |
|---|---|---|---|---|---|
| `480p_juego` (secuencial) | 59,71–59,98 | 28,89 ms | 2,75–2,87 ms | 22,1–22,2 ms | — |
| `480p_juego_vu` (Tridente) | 60,00 | 17,38 ms | 2,78–2,84 ms | 29,1–29,3 ms | **1** (fotograma de 40,7 ms) |
| `480p_juego_compas` (Compás final) | 59,96–60,00 | 22,96 ms (1 fotograma) | **0,38–0,63 ms** | **17,0–17,3 ms** | **0** |

- El primer kit, con el Compás sin E9, tuvo paradas de 37–62 ms (§4.5). Se sustituyó.
- **Primera prueba física: Rendimiento 17 W con BATERÍA**, después Silencioso 13 W. Las dos con `-Compas`.

**Criterio para pasar a integración** (propuesto):
- en la Ally con batería a 17 W, `480p_juego_compas` con fotogramas >16,67+1 ms y tardíos claramente por debajo de `480p_juego_vu` y `480p_juego`;
- 0 cortes de audio;
- todo MATCH;
- potencia de batería igual o menor que Tridente.

**Siguiente operación** según el resultado físico (decisión del usuario):
- 60 estables y silenciosos a 17 W → **OPERACIÓN ACERO PANORÁMICO**;
- si a 13 W siguen las limitaciones → **OPERACIÓN ACERO 50**.

## 10. Hashes y disco

| Elemento | Tamaño | SHA-256 |
|---|---|---|
| `build/f93_compas/bin/t4native.exe` (final) | 19 670 528 B | `1da6ad5d66a8bd58003e05c63c0bdbc2bd56bae6fb55123a1cd57fc8b5ad8538` |
| `build/kit_compas.zip` (final) | 7 329 566 B | `6a0c15f57ac1a4d336c32a42ce8076582b6a3c36c5ea3ad7cf7c543a9e4e1b27` |
| `patches/ps2-web-recomp/0017-ring-wake-statistics.patch` (final) | 10 074 B | `73b94673694ca420a6a28e68f7e251d1df7bb9cb14f3fe34da33406297ac7327` |
| Motor anterior sin E9 (campañas 1–3, sustituido) | — | `e8ce8a9bf74ab3c7dd9bcdb9ad9e00c7a674dde27faedd3b5c929404460a8da6` |
| F9.2 (sin cambios) `build/f92_tridente/bin/t4native.exe` | — | `0fafa0ddc8678f90f8c09c479fdeb7348d0d79f8c61e313fb982998096457255` |

**Disco:**

| Ubicación | Tamaño | Contenido |
|---|---|---|
| Proyecto completo | 5,4 GB | Límite 15 GB |
| `build/f93_compas/` | 182 MB | ver desglose |
| └ `bin/` | 120 MB | Motor y objetos de compilación |
| └ `perf/` | 62 MB | 110 sesiones archivadas (`runs/`: frametimes, estadísticas), CSV de telemetría y agregados `aggregate_{indiv,combo,cert,vuwake}.json` |
| └ `patch/a`, `scripts/` | <1 MB | Base del parche y scripts de campaña |
| `build/kit_compas.zip` | 7,0 MB | Kit privado |

**Temporales borrados** (solo los propios, rutas explícitas bajo `build/`):
- `build/diag/f93_*` (110 sesiones de rendimiento, ya archivadas, y las 51 de equivalencia; los resultados quedan en `build/f93_compas/equiv_*.json`);
- `build/kit_compas_prueba/`;
- `build/f93_compas/patch/lf`;
- registros de compilación.
- `build/f92_tridente/` y `build/kit_tridente.zip` no se han tocado.

## 11. Reproducción

```
# rama f93-compas; compilar solo en el directorio experimental
python tools/build_runtime.py --build-dir build/f93_compas/bin --target t4native
# Compás en el juego, acompasado (banco)
T4_DIAG_ENGINE=build/f93_compas/bin/t4native.exe T4_AUDIO=1 T4_AUDIO_DRC=1 T4_RING_STATS=1 \
  T4_VU_THREAD=1 T4_GS_WAKE=2 T4_PACER=hr T4_POLL_LATE=1 T4_VU_WAKE=1 \
  python tools/perf_baseline.py --iso "$ISO" --route 480p --label x --window --paced
# referencia
T4_DIAG_ENGINE=build/f93_compas/bin/t4native.exe T4_VU_THREAD=1 T4_GS_WAKE=2 T4_PACER=hr T4_POLL_LATE=1 T4_VU_WAKE=1 \
  python tools/run_diag.py --iso "$ISO" --label x --gs irongs \
  --script games/tekken4/inputs/arcade_kazuya_stage1.txt --frames 2400 --frame-every 100 \
  --expect-vk games/tekken4/vulkan/combat.lock.json --expect-sim games/tekken4/combat.lock.json
# kit
python tools/make_ally_kit.py --name kit_compas --engine build/f93_compas/bin/t4native.exe
```

Los scripts de campaña (`perf.py`, `analyze.py`, `equiv.py`) se conservan en `build/f93_compas/scripts/`.
