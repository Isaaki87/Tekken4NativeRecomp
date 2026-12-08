# Informe — Operación «Tridente de Acero» (F9.2)

**Fecha:** 2026-12-08. **Autor:** Claude 1. **Rama:** `f92-tridente` (sin fusionar; `main` sigue en la RC2).

## 1. Veredicto

**GO de laboratorio, CONDICIONADO a la validación física.** La RC2 no cambia.

- VU1 en su propio hilo (`T4_VU_THREAD=1`, **desactivado por defecto**) mantiene la equivalencia exacta:
  - 7 referencias IronGS MATCH;
  - ciclos EE idénticos;
  - audio idéntico bit a bit;
  - estados cruzados idénticos;
  - estrés de temporización MATCH;
  - los controles negativos se detectan.
- **Ruta crítica del hilo de emulación** (combate 1900–2400, 480p a 60 Hz, 8C/16T):
  - trabajo medio: **13,89 → 6,88 ms** (−50 %);
  - P99: 16,36 → 10,81 ms;
  - fotogramas por encima de 16,67 ms: 13 → 5, sobre 3 pasadas alternadas.
  - Reproducible: las 3 pasadas dan 6,85–6,93 ms frente a 13,88–13,90 ms.
- Objetivos del mandato: «~14 ms → 10–12 ms; ambicioso ~8 ms». **Se supera el ambicioso en el hilo EE.**
  - La nueva ruta crítica es el **hilo GS**: ≈9,2–9,6 ms de CPU por fotograma en el banco.
  - En la Ally X con batería, el hilo GS ya daba 14,48 ms (datos del usuario). Allí la mejora queda limitada por GS y **no está demostrada hasta la prueba física**.
- Sin regresiones con 4 o más núcleos físicos:
  - audio: 0 subdesbordamientos;
  - latencia media: 3,07 → 3,05 ms;
  - ritmo y retrasos del pacer: iguales o mejores;
  - CPU del proceso: +6 % (0,63 → 0,67 núcleos), por el hilo nuevo.
- **Con 2 núcleos físicos (2C/4T, 2C/2T): NO-GO.**
  - La latencia se triplica: 3,1 → 9,4 ms y 4,1 → 10,4 ms.
  - Sin límite, 2C/4T baja de 69,1 a 65,8 fps.
  - Si se integra, el modo debe exigir al menos 4 núcleos físicos.
- **Siguiente paso:** `kit_tridente.zip` en la ROG Ally X, solo Turbo con batería. Sin integración ni publicación hasta ver esos resultados.

## 2. Restricciones del mandato

| Restricción | Cumplimiento |
|---|---|
| Sin `recovery_test` ni recuperaciones desde GitHub | Ninguna ejecutada. |
| RC2 byte a byte | `build/runtime/t4native.exe` = `b38fdf93…` y ZIP RC2 = `9d7c23d0…`, verificados al final. `main` sin cambios (`d798824`). |
| Compilar solo en `build/f92_tridente` | Motor experimental en `build/f92_tridente/bin/`. `build/runtime` no se tocó. |
| No tocar Tekken Tag, IronRender ni IronGS | FIX2 de Tekken Tag consultado **solo en lectura**. IronGS sin cambios. |
| Sin HLE, 50 Hz progresivos, panorámico ni escalado | No implementados. |
| Simulación, ciclos y velocidad del juego intactos | Ciclos EE idénticos en todas las ejecuciones (§5). VU1 no cobra ciclos EE. |
| No publicar | Nada publicado ni subido. Repositorios privados. |
| Campañas de 17 W y 13 W canceladas | No se piden; el kit solo pide Turbo con batería. |

## 3. Fase A — cierre de «Pulso de Acero» (datos físicos de la RC2)

**Fuente.** Los ZIP nuevos del 8 de diciembre están en la Ally X y en ChatGPT, no en este equipo:
- `results_turbo_bat.zip`: 1 685 638 B, SHA-256 `804892d2…60ed5c`;
- `results_turbo_ac(2).zip`: 1 614 944 B, SHA-256 `d8c71016…507060`.

Las cifras son la **extracción verificada del usuario**, no las he recalculado. **No se han usado** las campañas F7.7B/F7.9 del 6 de diciembre.

**Integridad e identidad:**
- 115 archivos y 16 ejecuciones por ZIP, todas con salida 0;
- motor `b38fdf93…` (RC2);
- Radeon, 1920×1080 a 60 Hz, pantalla completa, Turbo;
- VU1 compilado ≈2,817 M llamadas, 0 interpretadas; 0 fallos IronGS.

**Combate 1900–2400:**

| Métrica | Batería | Cargador |
|---|---|---|
| FPS (480p_juego) | 58,72 | 59,98 |
| Capacidad sin límite (480p_max) | 62,09 | 71,29 |
| `work_ms` > 16,67 | 466/1503 (31 %) | 6/1503 (0,4 %) |
| `frame_ms` P95 / P99 | 18,47 / 19,67 | 17,03 / 17,21 |
| `work_ms` medio | 16,06 | 14,08 |
| VU1 (ms/fotograma) | 7,63 | 7,12 |
| Hilo GS (ms/fotograma) | **14,48** | 9,52 |
| Espera GS / GPU | 2,07 / 6,89 | 0,44 / 6,14 |
| Frecuencia efectiva | 2666 MHz (73,9 %) | 3301 MHz (99,1 %) |
| Cortes de audio (`juego`) | 0 | 0 |

**Conclusiones de Fase A:**
1. Con batería, el procesador baja a ≈2,67 GHz y todo el trabajo de CPU sube. El presupuesto de 16,67 ms se rompe en el 31 % de los fotogramas del combate; con cargador, en el 0,4 %.
2. Los fotogramas 1967–1984 son un pico de contenido: 36/54 fuera de presupuesto con batería. Pero **430 de los 466** desbordes con batería caen fuera de esa ventana: el problema es el margen general, no un solo pico.
3. Coste en batería:
   - EE más VU1, en el hilo de emulación: ≈16 ms;
   - VU1 solo: 7,6 ms;
   - hilo GS: 14,5 ms;
   - esperas: 2,1 ms.
   Separar VU1 del hilo EE es la palanca mayor. **El hilo GS queda casi en el límite: será la nueva ruta crítica en batería.**
4. Sin el control de ritmo del audio (`sindrc`) hay 22 cortes con batería: confirma F9.1 (audio y DRC se quedan como están).
5. La atribución de `Gpu::Reduce` sigue pendiente: hay que simbolizar las direcciones del perfil de la Ally con el mapa de la RC2. No bloquea F9.2.

## 4. Fase B — VU1 en su propio hilo

### 4.1 Auditoría (`start_vu_thread` / `run_vu_thread` de ps2-web-recomp)

El runtime ya tiene un modo «hilo VU»:
- el EE publica en un anillo los datos VIF1 (`kVif1`) y las escrituras de registro (`kVif1Write`);
- en el EE, VIF1 se ejecuta «en sombra» (`vif::shadow`): MSCAL no ejecuta y UNPACK no escribe;
- el hilo VU ejecuta VIF1, VU1 y XGKICK, y reenvía el resto al anillo del hilo GS **en el mismo orden**. PATH2/PATH3 (`kGif`) también pasan por él, así que el orden VIF/VU1/XGKICK/GIF/GS se conserva por construcción.

El anfitrión de origen lo activa por defecto. `t4native` no lo había usado nunca.

**Hallazgos:**

| # | Hallazgo | Efecto | Resolución |
|---|---|---|---|
| H1 | **Despertar perdido en Windows** (defecto previo, afecta también al anillo GS de la RC2): `Ring::post` despierta con `notify(posted_)`, pero en Windows el consumidor duerme en `wake_cv_`. Solo despertaba al agotar la espera (GS 4 ms, VU 50 ms). | El hilo VU era inutilizable en Windows. | Parche 0016, «anillo pronto» (`make_prompt`): notifica la variable de condición con el mutex tomado, con giro acotado previo (20 µs, `_mm_pause`). Solo en el anillo VU; el anillo GS queda igual salvo con `T4_GS_WAKE=1` (diagnóstico). |
| H2 | Riesgo FIX2 (Tekken Tag): con el anillo lleno, el productor tomaba la instantánea antes de registrarse y el consumidor consumía la marca con `exchange`. | Posible despertar perdido con el anillo lleno. | Instantánea después de registrarse; el consumidor solo lee la marca. 0 esperas por anillo lleno medidas. |
| H3 | Lecturas y escrituras directas del EE a la memoria de VU1 no sincronizaban. | Posible lectura de VU1 a medio ejecutar. | `vu1_access` en `read_slow`/`write_slow`/`slow_ld128`/`slow_st128`: espera al hilo VU (barrera). Ocurre **2048 veces, todas en el arranque**, con el anillo vacío. |
| H4 | Los paquetes PATH1 (XGKICK) no se escaneaban en el EE buscando SIGNAL/FINISH/LABEL/BITBLTBUF/TRXDIR (A+D 0x50–0x62). | Riesgo de equivalencia. | Contador `path1_signal_hits`: **0 en todas las rutas y modos**. Tekken 4 no los usa por PATH1. |
| H5 | `g_vu_side` (VIF1 del lado VU): la auditoría inicial decía que no se guardaba en estados. **Corregido: sí se guarda** (tercera unidad de `vif::state`). Un estado guardado sin hilo VU lo lleva a cero; uno guardado con hilo VU lo lleva igual a la sombra del EE. | Cargar un estado «sin hilo» con el hilo activo dejaba STCYCL y demás a cero. Funcionaba por suerte: el juego los reprograma. | Al cargar, `g_vu_side` = `g_units[1]` completo, comandos sin terminar incluidos (`seed_vu_side`). También al arrancar el hilo. |
| H6 | `run_vu_thread` no tenía salida (hilo desacoplado para siempre). | Cierre sucio. | `stop_vu_thread()`: barrera, marca, `wake()`. El anfitrión une el hilo antes de parar el hilo GS. |
| H7 | VU1 no cobra ciclos EE. | Sin efecto en la equivalencia de ciclos. | — |
| H8 | Los temporizadores de subsistemas son atómicos. | Las medidas entre hilos son seguras. | — |

**¿Hace falta una cola SPSC de espera acotada?** Sí, y es el propio anillo SPSC del runtime corregido (H1+H2). No hizo falta una estructura nueva.

### 4.2 Implementación

**Parche `patches/ps2-web-recomp/0016-vu-thread-prompt-ring-and-vu1-sync.patch`**, 18 056 B, SHA-256 `ff0f26b0706e1e1182adf0b04fb63b9886b91df223f373181dd72795d930bce3`. Fijado en `deps.lock.json` **solo en la rama**.

Toca:
- `queue.cpp/.hpp`: anillo pronto (H1, H2), con estadísticas de envíos, profundidad máxima, giros, sueños y esperas por anillo lleno;
- `system.cpp/.hpp`: barrera medida (`vu_syncs`, `sync_ms`), `stop_vu_thread`, `prompt_render_ring` y `vu_thread_stats`;
- `memory.cpp`: H3;
- `gif.cpp`: H4;
- `vif.cpp/.hpp`: H5.

Diagnósticos (desactivados salvo que se pidan):
- `PS2_VU_SPIN_US`: giro, por defecto 20;
- `PS2_VU_NEG_DROP=n`: control negativo, descarta el paquete VIF1 n en el lado VU;
- `PS2_VU_JITTER_US`: estrés, pausas aleatorias en el hilo VU;
- `PS2_VU_NO_MEM_FLUSH`: control de H3.

**Es inerte si el anfitrión no arranca el hilo VU:**
- el anillo VU no se crea;
- los contadores no se tocan;
- H3 solo actúa con el anillo VU activo;
- la carga de estado copia una unidad que nadie usa.

**Anfitrión (`native/host_sdl3.cpp`):**
- `T4_VU_THREAD=1` (por defecto 0; exige el hilo GS):
  - arranca el hilo VU después del GS;
  - lo coloca en su propio núcleo físico con `T4_GS_SPREAD`;
  - en la salida: barrera, parada y unión antes de parar GS.
- `T4_GS_WAKE=1`: diagnóstico del anillo GS.
- Estadísticas JSON: `path1_signal_hits`, más los campos del anillo VU y GS si el modo está activo.
- CSV por fotograma: `vu_idle_ms` y `vu_sync_ms` al final, solo con el hilo VU.
- `T4_AUDIO_HASH=1`: FNV-1a de las muestras de audio del juego, sin dispositivo (diagnóstico de equivalencia).

**Kit:**
- `medir.ps1 -Tridente`;
- `make_ally_kit.py --engine`;
- rutas nuevas en `kit_report.py`;
- sección nueva en `LEEME.txt`.

**Motor experimental:** `build/f92_tridente/bin/t4native.exe`, 19 651 584 B, SHA-256 `0fafa0ddc8678f90f8c09c479fdeb7348d0d79f8c61e313fb982998096457255`.

## 5. Fase C — equivalencia

**Método:** todas con el motor final y `run_diag --gs irongs --expect-vk games/tekken4/vulkan/<ref> --expect-sim games/tekken4/<ref>`. Eso compara fotogramas, ciclos EE, fallos y fallos de traducción exactos, y miniaturas 4×4 dentro del límite 12.

| Prueba | Resultado |
|---|---|
| 7 referencias (`diag`, `mode_480p`, `mode_pal60`, `combat`, `combat_paul`, `practice`, `combat_full` de 11 500 fotogramas), hilo VU apagado y encendido | **14/14 MATCH**, diferencia 0, ciclos EE idénticos (p. ej. `combat_full` 67 829 810 777 en ambos). |
| Variantes del hilo VU en las 7: sin colocación en núcleos (`T4_GS_SPREAD=0`) y sin giro (`PS2_VU_SPIN_US=0`), antes de la corrección H5 | 14/14 MATCH, diferencia 0. |
| 30 ejecuciones de rendimiento (§6) con `--expect-sim`, todas las afinidades, con y sin pacer | 30/30 MATCH, ciclos EE idénticos dentro de cada configuración. |
| Audio del juego (`T4_AUDIO_HASH`), `combat` y `mode_480p`, apagado/encendido/sin colocación, con repetición | Hash idéntico: `891b20e4ebf1f9f8` (2 301 220 muestras) y `ef5c3dea0ece6f61` (1 943 140). |
| Estados: guardar en el 1200 con hilo apagado y encendido; cargar cada uno con hilo apagado y encendido (4 combinaciones) | Ciclos idénticos (14 155 789 909), miniaturas y SHA de fotogramas idénticos, 0 fallos. |
| Diferencia binaria entre estados apagado y encendido | Solo `g_vu_side` (H5). El resto es ruido que también aparece entre dos guardados apagado/apagado. |
| **Estrés:** pausas aleatorias en el hilo VU de hasta 200 µs y 2 ms (`combat`, `mode_480p`) | **4/4 MATCH**, diferencia 0, ciclos idénticos. El resultado no depende de la temporización del hilo. |
| **Controles negativos:** descartar el paquete VIF1 n.º 1 000 o n.º 300 000 en el lado VU | **4/4 detectados:** diferencia 117–231 (límite 12) en 13–19 de 24 fotogramas; dos además con MISMATCH de simulación (`faults`). |
| Control de H3 (`PS2_VU_NO_MEM_FLUSH`) | **No discrimina:** MATCH. Los 2 048 accesos son del arranque, con el anillo vacío. Se documenta como no informativo; los controles de descarte sí lo son. |

**Determinismo:**
- ciclos EE y audio idénticos entre repeticiones y modos;
- el estrés de temporización no cambia nada;
- con el hilo VU, la simulación del EE no depende de él: con el descarte 300 000, la simulación da MATCH y solo cambia la imagen.

## 6. Rendimiento A/B (banco)

**Banco:** Ryzen 7 5700X3D (8C/16T, 3,0 GHz) y RTX 4080 SUPER; ventana, 60 Hz, audio y DRC activos.

**Método:**
- `perf_baseline --route 480p --paced --window` con el motor F9.2, hilo VU apagado o encendido;
- orden A/B alternado por ronda;
- la afinidad se hereda de `SetProcessAffinityMask`;
- se registran por núcleo `% Processor Utility`, frecuencia y rendimiento;
- ventana del combate: 1900–2400.

**Banco ≠ Ally X:** aquí la CPU va siempre a 3,0 GHz.

| Configuración | n | FPS | trabajo medio | P95 | P99 | P99,9 | >16,67 | >20 | >33,3 | latencia media | CPU (núcleos) |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 8C/16T apagado | 3 | 59,97 | 13,89 | 15,33 | 16,36 | 18,87 | 13 | 0 | 0 | 3,07 | 0,63 |
| **8C/16T encendido** | 3 | **60,00** | **6,88** | **7,80** | **10,81** | 17,10 | **5** | 0 | 0 | 3,05 | 0,67 |
| 4C/8T apagado | 2 | 59,95 | 14,00 | 15,62 | 16,65 | 19,47 | 11 | 1 | 0 | 3,04 | 0,63 |
| **4C/8T encendido** | 2 | 59,96 | **7,21** | 8,82 | 14,60 | 22,18 | **3** | 1 | 0 | 3,15 | 0,67 |
| 4C/4T apagado | 2 | 59,95 | 13,94 | 15,46 | 17,12 | 19,47 | 14 | 1 | 0 | 3,12 | 0,63 |
| **4C/4T encendido** | 2 | 59,99 | **7,01** | 8,01 | 11,96 | 18,35 | **3** | 0 | 0 | 3,40 | 0,65 |
| 2C/4T apagado | 2 | 59,54 | 14,56 | 17,48 | 20,21 | 22,40 | 88 | 13 | 0 | 3,11 | 0,64 |
| 2C/4T encendido | 2 | 59,44 | 10,34 | 17,55 | 20,15 | 27,52 | 81 | 13 | 0 | **9,39** | 0,69 |
| 2C/2T apagado | 2 | 59,20 | 14,47 | 17,72 | 20,80 | 26,68 | 83 | 20 | 0 | 4,14 | 0,64 |
| 2C/2T encendido | 2 | 59,00 | 10,98 | 17,83 | 22,40 | 29,08 | **127** | 23 | 0 | **10,43** | 0,68 |

Tiempos en ms (`work_ms`, combate). Recuentos sumados entre pasadas.

- Cortes de audio: **0 en las 30 ejecuciones**.
- Pacer (`pace_frames_late`, por pasada): 8C/16T 12/11/10 → 16/8/6; 4C/4T 21/6 → 8/9; 2C/2T 26/83 → 117/41.
- P99 de latencia: 8C/16T 11,2 → 10,2 ms; 2C/4T 11,9 → 20,1 ms.
- Fotogramas presentados por encima de 17,67/20/33,3 ms: 8C/16T 6/0/0 → 1/0/0; 2C/2T 64/22/0 → 77/24/0.

**Capacidad sin límite** (diagnóstico, no es objetivo: «no buscamos superar los 60»):

| Configuración | apagado | encendido |
|---|---|---|
| 8C/16T | 73,45 fps | **105,96 fps (+44 %)** |
| 2C/4T | 69,11 fps | **65,77 fps (−5 %)**; desbordes 82 → 318 |
| `combat_full` sin cabeza (11 500 fotogramas) | 116,5 s | 80,7 s (−31 %) |

**Uso por núcleo** (media de la ejecución, 8C/16T acompasado):
- dos núcleos lógicos de núcleos físicos distintos (0 y 2) a ≈38 %: el EE y el GS;
- con el hilo VU aparece un tercero (4) que sube de 12 a 17 %;
- con 2C/4T y 2C/2T, los tres hilos comparten dos núcleos: el GS se alarga de 10,2 a 13,5 ms y la cola se llena (lag GS 0,01 → 2,9 ms).

**Las pruebas de afinidad no equivalen a certificar procesadores antiguos.** Simulan menos núcleos a 3,0 GHz con la caché L3 grande del 5700X3D.

## 7. Solapamiento real y coste de sincronización

El mandato advertía: «No asumir que los 6,9 ms de VU1 pueden eliminarse íntegramente de la ruta crítica.» Medido:

- **Hilo EE:** sale de él el 100 % de VU1. Trabajo 13,89 → 6,88 ms, Δ = 7,01 ms, frente a VU1 = 6,89 ms en modo apagado. Ese Δ incluye además UNPACK y el tratamiento de XGKICK.
- **Coste de sincronización:**
  - barreras durante el juego: 0;
  - en toda la ejecución, 2 049 barreras en 0,9–1,5 ms, todas en el arranque, más la de salida;
  - `vu_sync_ms` por fotograma en combate: 0,000.
- **Hilo VU:**
  - ocupado ≈8,7 ms por fotograma (inactivo ≈7,97 ms de 16,67);
  - VU1 medido en el hilo: 7,1–7,3 ms (sube ≈0,2–0,3 ms frente al hilo EE: caché y traspaso).
- **Anillo VU (2 400 fotogramas):**
  - 5,34 M envíos (≈2 226 por fotograma);
  - el giro de 20 µs resuelve el 97 % de las esperas (177 063 aciertos frente a 5 499 sueños);
  - profundidad máxima 2,8 MB de 32 MiB acompasado (5,7 MB sin límite);
  - **0 esperas por anillo lleno**.
- **La ruta crítica pasa a ser el máximo de tres hilos:** EE ≈6,9, VU ≈8,7 y GS ≈9,6 ms ocupados en el banco. El fotograma lo limita ahora el hilo GS. Con batería en la Ally, ese hilo daba 14,5 ms: la mejora esperable allí es la diferencia entre ≈16,1 ms (EE+VU1) y ≈14,5 ms (GS), no 7 ms. **Por eso el GO es condicionado.**

## 8. Riesgos

1. **Hilo GS como nuevo cuello en batería.** Puede que la Ally X siga con desbordes si el GS pasa de 16,67 ms en los picos. La prueba física lo dirá; la línea siguiente sería la sincronía de IronGS (§10).
2. **Pocos núcleos:** empeora con 2 núcleos físicos (§6). La integración necesita la regla «≥4 núcleos físicos», si no el modo queda apagado.
3. **CPU:** +6 % de núcleos y más hilos despiertos. En batería puede subir el consumo; la prueba física mide la batería.
4. **Ámbito de la equivalencia:** las rutas de referencia de Tekken 4. PATH1 sin señales (H4) y accesos directos a VU1 solo en el arranque (H3) están medidos en estas rutas, no demostrados para todo el juego. Los contadores quedan en las estadísticas del kit para vigilarlo.
5. **Estados:** la diferencia binaria de `g_vu_side` es esperada (H5). El parche 0016 no añade campos al formato, así que un estado de F9.2 debería cargar en la RC2, que ignora esa unidad sin hilo VU. **No probado con el ejecutable de la RC2.**
6. **Checkout de `deps/`:** ahora es pin + 0001–0016. Para compilar `main` (RC2) hay que dejarlo en pin + 0001–0015, porque `fetch_deps` rechaza otra serie.

## 9. Validación física — `kit_tridente.zip`

- Archivo: `build/kit_tridente.zip`, 7 323 417 B, SHA-256 `b0983f64b3dc635582f155709bdb0e1b7462d6fec07f26609355dbd79dd08227`.
- Contenido: motor experimental `0fafa0dd…` y scripts. Sin datos del disco (el ELF se lee del ISO del usuario y se comprueba su hash). **Privado:** el ejecutable lleva el código traducido.
- `medir.cmd -Iso "<ISO>" -Label tridente_bat -Rondas 3 -Tridente`. Por ronda, con el orden alternado:
  - `480p_juego` (como la RC2) frente a `480p_juego_vu` (hilo VU);
  - `480p_max` frente a `480p_max_vu` (capacidad).
- Se registran tiempos, contadores, telemetría y batería en `results_tridente_bat.zip`. Lectura: `python tools/kit_report.py results_tridente_bat.zip`.
- **Prueba local en el banco:** 4/4 sim MATCH; trabajo 13,98 → 6,84 ms; capacidad 73,4 → 113,8 fps; 0 cortes. Resultados borrados del kit; el resumen está en `build/f92_tridente/kit_prueba_lab.{txt,json}`.
- **Primera prueba: Turbo con BATERÍA.** No 17 W ni 13 W.

**Criterio para pasar a integración** (propuesto):
- en `480p_juego_vu` con batería, desbordes de `work_ms` y fotogramas tardíos claramente por debajo de `480p_juego`;
- 0 cortes de audio y latencia sin empeorar;
- todo MATCH.

## 10. Próximas líneas (solo preparadas, sin implementar)

| Línea | Estado y punto de partida |
|---|---|
| Banderas de las macros VU0 | VU0 ≈15 % (F9.1). Calcular banderas MAC/estado solo cuando haya consumidor, como F7 hizo en VU1. Necesita un recuento de consumidores por programa. |
| Técnicas tipo microVU | Ideas públicas, como la caché de bloques por estado de banderas y la elisión de banderas por análisis de vida. **Sin código de PCSX2 (GPL):** solo diseño propio en sala limpia. |
| Coste por llamada de `14A8`/`32A0` | Los dos programas VU1 más llamados. Medir el prólogo y epílogo por llamada (contexto, `stmxcsr`) y la fusión con el XGKICK siguiente. |
| Sincronías de IronGS | **Prioridad nueva:** el hilo GS es la ruta crítica tras F9.2. `Gpu::Reduce` ≈0,9 ms de espera (F9.1). Falta simbolizar el perfil de la Ally con el mapa de la RC2. |
| HLE conservadora del EE | Solo funciones puras (memcpy/memset del juego) con equivalencia de ciclos demostrable. Requiere autorización. |
| Pacer de bajo consumo | Con el EE a ≈7 ms, el hilo de emulación duerme ≈9,7 ms por fotograma. Estudiar un margen de espera adaptativo y la combinación con el giro del anillo (20 µs) para reducir despertares en batería. |

## 11. Reproducción

```
# compilar (solo en el directorio experimental, en la rama f92-tridente)
python tools/build_runtime.py --build-dir build/f92_tridente/bin --target t4native
# referencia con el hilo VU
T4_DIAG_ENGINE=build/f92_tridente/bin/t4native.exe T4_VU_THREAD=1 python tools/run_diag.py --iso "$ISO" --label x --gs irongs \
  --script games/tekken4/inputs/arcade_kazuya_stage1.txt --frames 2400 --frame-every 100 \
  --expect-vk games/tekken4/vulkan/combat.lock.json --expect-sim games/tekken4/combat.lock.json
# kit
python tools/make_ally_kit.py --name kit_tridente --engine build/f92_tridente/bin/t4native.exe
```

**Datos conservados:**
- `build/f92_tridente/perf/aggregate.json` y `perf/runs/*`: frametimes, estadísticas y `perf.json` de las 30 ejecuciones;
- `perf/*_cpu.csv` (contadores por núcleo);
- `equiv_*.json` (todas las pruebas de equivalencia);
- `kit_prueba_lab.*`, `build.log`, `build5.log`;
- `patch/a/` (base pin + 0001–0015 para regenerar 0016).

Temporales borrados: `build/diag/f92_*` (286 MB, estados de 41 MB incluidos). Proyecto: 5,0 GB.
