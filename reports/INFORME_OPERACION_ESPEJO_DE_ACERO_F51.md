# Operación Puño de Acero F5.1 — Operación Espejo de Acero

Fecha: 2026-12-05. Autor: Claude (Opus 5.5), para Isaaki87. Estado: **CERRADA — GO** (las dos anomalías corregidas y certificadas; F6 y F7 no iniciadas).

Marcas: **[V]** verificado con una ejecución o medición en esta fase; **[D]** deducido del código; **[P]** pendiente.

## 1. Resumen

| Anomalía | Causa raíz | Corrección (IronGS `b096d2e`) | Resultado |
|---|---|---|---|
| (a) Ejecuciones idénticas difieren en el suelo | Escritura tras lectura (WAR) dentro de una pasada de render: un objetivo muestreado como textura se reescribe sin barrera. El interlock de fragmentos no ordena las lecturas de textura. | **IN-541:** barrera de fragmento antes de un lote que escribe una imagen muestreada desde la última barrera. | 3/3 ejecuciones idénticas bit a bit en imagen y memoria GS completa, 2 400 fotogramas [V] |
| (b) Franja negra inferior en el fotograma 1600 | Las coordenadas XY de ventana de los vértices se guardaban en 16 bits con signo. Un vértice en x = 2 360 px (XYOFFSET = 1 728 px) se envolvía a −1 736 px y el triángulo deformado escribía una Z falsa abajo. | **IN-542:** sesgo por lote cuando las coordenadas no caben en int16. Los lotes que caben no cambian. | Franja desaparecida; Z correcta; filas 401–447 iguales al GS por software [V] |

- La simulación es idéntica en todas las ejecuciones. Las 4 referencias de software dan MATCH [V].
- **Determinismo [V], por hash SHA-256 exacto de cada fotograma y de los 4 MiB de memoria GS** (no por estadísticas 4×4):
  - PAL50 sin ventana ×3;
  - ventana FIFO ×2 y Mailbox ×2;
  - PAL60 ×2 y 480p ×2.
- **Coste:** dentro del ruido de medida. Combate 17,04 fps, GS 9,27–9,30 ms/fotograma con la corrección, frente a 16,82 fps y 9,19 ms sin la barrera.
- **IronGS:** CTest 210/210 (208 + 2 pruebas de regresión nuevas).

## 2. Fase A — Localización

**Instrumentación nueva en `t4native` (diagnóstico, apagada por defecto):**
- `T4_HASHES=fichero`, `T4_HASH_RANGE=a-b`: SHA-256 exacto de la imagen de scanout de cada fotograma.
- `T4_HASH_VRAM=1`: añade el SHA-256 de los 4 MiB de memoria GS, tras reducir todos los objetivos.
- `T4_RAW_FRAMES=a,b,c`: volcados crudos. Solo en `build/`, borrados al cierre, nunca versionados.
- `tools/hash_diverge.py`: primer fotograma divergente y rangos.

**Medidas antes de la corrección [V]:**
- **Tres ejecuciones sin ventana, fotogramas 1–2 400:**
  - 1–1 732 idénticos;
  - **primera divergencia en el 1 733** (inicio del combate);
  - 361 de 2 400 fotogramas divergentes.
- **Capa:** la divergencia ya está en la **memoria GS** (objetivos reducidos). Por tanto es del **renderizado**, no del scanout ni de la presentación.
- **Forma:** manchas de 8–64 px y magnitud 8–24 alrededor de los pies de los personajes y luego del suelo; la típica es una sombra.
- **Contadores de IronGS:** iguales entre ejecuciones, salvo `uber_batches`/`batches` (±1, compilación asíncrona).

## 3. Fase B — Investigación

### 3.1 Hipótesis descartadas (anomalía a) [V]

Cada interruptor se probó con 2 ejecuciones y los fotogramas 1 700–1 800 o más:

| Hipótesis / interruptor | Resultado |
|---|---|
| Especialización asíncrona de pipelines (`COREGS_CORE2_SPECIALIZE=sync` / `off`) | Sigue divergente |
| `COREGS_CORE2_EARLY_OUT=0` | Sigue divergente |
| `COREGS_CORE2_EARLY_Z=0` | Sigue divergente |
| `COREGS_CORE2_LAZY_BARRIERS=0` | Sigue divergente |
| `COREGS_CORE2_GROUP_DISJOINT=0` | Sigue divergente |
| Profundidad ficticia en vez de frame-as-depth (diagnóstico) | Sigue divergente |
| Lotes de líneas o puntos sin interlock | No existen en esta ruta |
| Barrera solo entre las mismas imágenes, o tras el lote alias | Sigue divergente |
| **`COREGS_HW_INTERLOCK=0`** | **0 divergentes** |
| **Barrera global antes de cada lote** (solo diagnóstico) | **0 divergentes** |
| **Barrera antes de lotes mezclados sin profundidad** | **0 divergentes** |

### 3.2 Causa de (a) [V]

- La traza de fotograma (`COREGS_CORE2_FRAME_TRACE_AT`) señaló los lotes peligrosos.
- **Secuencia por personaje en el mapa de sombras 15200 (256×512):**
  1. borrar 15200;
  2. dibujar la silueta en 15200;
  3. proyectarla sobre el fotograma 0, muestreando 15200 como `textureFromTarget`.
- **El fallo:** el borrado del personaje siguiente reescribe 15200 en la misma pasada. Los fragmentos que aún muestrean la proyección anterior pueden leer texeles ya reescritos.
- **Por qué el interlock no basta:** `pixel_interlock_ordered` ordena los accesos a las imágenes de almacenamiento del mismo píxel. La lectura de textura toca otros píxeles y queda fuera.
- **Lo que IronGS ya cubría:**
  - lectura tras escritura (barrera antes de `textureFromTarget`);
  - WAR entre pasadas (`flush_draws` con `pendingReads`).
- **Lo que faltaba:** WAR dentro de la pasada.
- **Capas de validación:** no viables. No hay Vulkan SDK ni capas instaladas, y no se descargó nada. La causa quedó probada por bisección y por el interruptor A/B.

### 3.3 Causa de (b) [V]

- **Síntoma:** en los fotogramas 1 550–1 600 (cámara previa al combate) las filas ≈401–447 salen negras con x < ≈165 y x > ≈490. El GS por software dibuja el suelo ahí. En el 1 610 ya no aparece.
- **La Z** del buffer Z16S (4480) tiene una Z alta falsa (≈0x9AC) en esas filas:
  - aparece en el 1 548 en las filas 446–447 y crece hacia arriba cada fotograma;
  - el juego no borra la Z ahí (su sprite de borrado usa AFAIL FB_ONLY);
  - el suelo (GEQUAL) falla, de ahí el negro.
- **El lote que escribe esa Z,** encontrado con la sonda de dibujo (`COREGS_CORE2_PROBE_DRAWS`/`_RECT`):
  - vblank 1 547, dibujo 99 136 de la traza;
  - abanico (`prim 0x5d`) de 3 primitivas, textura 9728.
- **Sus vértices** (12.4 de ventana): (16965, 7147), (**37760**, 36224), (−27521, 36224), (−27521, 14185), (−27239, 14106).
  - 37 760 = x 2 360 px, fuera de int16.
  - `ToGpuVertex` (`uint16(x4 & 0xFFFF)`) y la extensión de signo de `hw_vertex.vert` lo convertían en −1 736 px.
- **Comprobación geométrica:** (0, 447) no está dentro de ningún triángulo real. El GS por software escribe allí la Z del suelo (0x305), que es lo correcto.
- **Por qué es legítimo:** la ventana del GS cubre [−XYOFFSET, 4096 − XYOFFSET) px, así que un juego puede recortar al borde de ese espacio.

## 4. Fase C — Correcciones (IronGS `b096d2e`)

Genéricas, sin excepciones para Tekken 4. Arquitectura Vulkan intacta, sin cambios de shader (SPIR-V idéntico) y C++ portable (Linux/ARM64 sin código específico).

### IN-541 — WAR de objetivos muestreados (`src/core2/core2_gpu.cpp`)
- Cada `DeferredDraw` guarda:
  - `sampledSerial`: la imagen objetivo que muestrea;
  - `depthWriteSerial`: la profundidad que escribe.
- `record_draw` mantiene `sampledSinceBarrier`, las imágenes muestreadas desde la última barrera:
  - si un lote escribe una de ellas (frame o profundidad), primero pone `fragment_barrier()`;
  - en lotes por adjuntos de color (ROP), en su lugar abre una pasada nueva;
  - el conjunto se vacía en cada barrera y en cada pasada nueva.
- **No es una barrera global:** solo actúa cuando hay WAR real. En la ruta de combate son 544 barreras en 2 400 fotogramas, sobre 2 017 de fragmento en total.
- Interruptor A/B: `COREGS_CORE2_SAMPLED_WAR=0`. Contador: `sampled_war_barriers`.

### IN-542 — Rango completo de XY de vértice (`src/writeback/hw_gs_writeback.cpp`, `core2_gpu.cpp`, `core2_renderer.cpp`, `hw_gs_writeback_gpu.cpp`)
- `Translate` calcula el mínimo y el máximo de X/Y del lote (el mínimo se amplía en 1 px por el ajuste de puntos).
- **Si todo cabe en int16:** sesgo 0. La codificación no cambia, así que el resto de lotes quedan bit a bit iguales.
- **Si no cabe:** sesgo = mín + 32768. Es exacto siempre que el lote abarque ≤ 65 535 unidades, lo que se cumple con un XYOFFSET constante.
- **Cómo se deshace el sesgo:**
  - el shader resta las palabras de empuje XYOFFSET (antes 0, ahora −sesgo), en core 2 y en el núcleo writeback;
  - los lectores en CPU (relleno constante, profundidad de sprites, formas disjuntas) suman el sesgo.
- Contadores `vertex_biased` / `vertex_overflow`. En la ruta PAL50: 906 lotes con sesgo y 0 desbordes.

### Pruebas de regresión nuevas (`src/writeback/tests/hw_writeback_tests.cpp`, CTest `wb_`)

**`hw_core2_sampled_war`:**
- Fixture: 6 rondas por fotograma de borrar un objetivo T de 64×64, dibujar triángulos mezclados y mezclar T en la pantalla con un sprite texturizado.
- Con el interruptor activo exige:
  - 5 barreras por fotograma;
  - imágenes y memoria GS idénticas en 3 ejecuciones.
- Con el interruptor a 0 exige 0 barreras.
- Las palabras distintas de la referencia CPU (175) solo se informan. Son iguales en todas las ejecuciones, con y sin el interruptor, y quitando la mezcla bajan a 32: son empates de borde del rasterizador y redondeo de mezcla del fixture, no la carrera.

**`hw_core2_vertex_range`:**
- Fixture: XYOFFSET de 1 728 px y triángulos planos con Z hasta x = 2 360 px y −1 700 px.
- Exige memoria GS igual a la referencia CPU a 1×, 1 lote con sesgo y 0 desbordes.
- **Prueba negativa:** con el sesgo desactivado temporalmente, 4 372 palabras distintas; con la corrección, 0.

## 5. Fase D — Certificación

### 5.1 Determinismo (hash exacto SHA-256 de imagen y de la memoria GS completa por fotograma) [V]

| Ruta | Ejecuciones | Fotogramas | Imagen divergentes | Memoria GS divergentes |
|---|---|---|---|---|
| PAL50 Arcade Kazuya, sin ventana | 3 | 1–2 400 | 0 | 0 |
| PAL50, ventana **FIFO** | 2 | 1–2 400 | 0 | 0 |
| PAL50, ventana **Mailbox** | 2 | 1–2 400 | 0 (entre las 4 con ventana) | 0 (también igual a sin ventana) |
| PAL60 (`mode_pal60.txt`) | 2 | 1–2 400 | 0 | 0 |
| Progresivo 480p (`mode_480p.txt`) | 2 | 1–2 400 | 0 | 0 |
| Antes: sin corrección (A/B `SAMPLED_WAR=0`) | 2 | 1 700–2 400 | 273 / 701 | — |
| Antes: IronGS `5aac648` | 3 | 1–2 400 | 361 / 2 400 | divergente |

- **Imagen con ventana frente a sin ventana:** en ventana el scanout se presenta escalado a 1 280×960 (IN-432), y sin ventana sale a 640×480. Por eso la imagen se compara dentro de cada grupo; la memoria GS es idéntica en los dos.
- **Contadores de las rutas PAL60 y 480p:**
  - PAL60: 421 barreras WAR y 1 245 lotes con sesgo;
  - 480p: 433 barreras WAR y 1 114 lotes con sesgo;
  - 0 desbordes en las dos.

### 5.2 Franja del fotograma 1600 [V]
- **Filas 401–447 del fotograma 0** (memoria GS reducida), comparadas con el volcado del GS por software del mismo fotograma:
  - 4 píxeles casi negros (el software tiene 24);
  - antes: dos zonas negras, x < ≈165 y x > ≈490.
- **Z16S, filas 440–447, fotograma 1550:** 0 palabras con la Z falsa 0x9AC; los valores más bajos de la fila 447 empiezan en 0x31D, del orden de la Z del suelo (0x305 en el software).

### 5.3 Referencias [V]

| Referencia | Resultado |
|---|---|
| Software `diag`, `combat`, `combat_paul`, `practice` | **MATCH** (4/4) |
| Vulkan `diag` | MATCH, diferencia máxima 0 |
| Vulkan `practice` | MATCH, diferencia máxima 4 |
| Vulkan `combat` (antigua) | Fuera solo en el fotograma 1600 (75) |
| Vulkan `combat_paul` (antigua) | Fuera solo en los fotogramas 1600 (28) y 2400 (27) |
| Simulación con IronGS (las 4) | MATCH |

**Justificación de las dos referencias renovadas** (tolerancia sin cambiar: 12). Comparación de la cuadrícula 4×4 con el GS por software en los mismos fotogramas:

| Ruta / fotograma | Nueva − antigua | Nueva − software | Antigua − software |
|---|---|---|---|
| combat 800 | 0 | 1 | 1 |
| combat 1600 | 75 | **3** | 75 |
| combat 2400 | 0 | 4 | 4 |
| combat_paul 800 | 0 | 1 | 1 |
| combat_paul 1600 | 28 | **4** | 29 |
| combat_paul 2400 | 27 | **3** | 28 |

- Las referencias antiguas habían capturado la franja. La de Paul también la tenía en el 2400.
- Las nuevas se reescribieron con `--write-vk-lock` y se comprobaron con una ejecución independiente: **diferencia máxima 0** (antes la réplica daba 0–1).
- El cambio afecta solo a celdas inferiores.
- `combat_full` (11 500 fotogramas) no se repitió: la campaña pasaría de 30 minutos [P].

### 5.4 Pruebas de IronGS [V]
- **CTest 210/210** (208 anteriores + `wb_hw_core2_sampled_war` + `wb_hw_core2_vertex_range`), en 199 s.
- **CI de GitHub Actions del commit `b096d2e`** (Windows y Linux): no verificable desde aquí. No hay `gh`, el navegador no tiene sesión y el token de Git no se usa fuera de Git [P].

### 5.5 Rendimiento antes y después [V]

Ryzen 7 5700X3D, RTX 4080 SUPER, `perf_baseline.py --window`, ruta Arcade PAL50, 2 400 fotogramas, simulación MATCH:

| Ejecución | Combate fps | P50 ms | P99 ms | GS CPU ms/fot. | Menús fps | GPU media |
|---|---|---|---|---|---|---|
| F5 (IronGS `5aac648`, informe F5) | 16,5 | 58,72 | 93,52 | 9,42 | 138,4 | 37 % |
| F5.1, sin barrera (`SAMPLED_WAR=0`) | 16,82 | 58,77 | 81,66 | 9,19 | 119,8 | 27,7 % |
| F5.1, corrección (1) | 17,04 | 58,49 | 74,19 | 9,27 | 119,5 | 24,0 % |
| F5.1, corrección (2) | 17,04 | 58,53 | 72,72 | 9,30 | 118,3 | 25,3 % |

- **Coste de IN-541 en combate:** +0,08–0,11 ms de CPU del GS por fotograma, dentro del ruido. Los fps no bajan.
- **Coste de IN-542:** un recorrido mín/máx por lote, no medible.
- **Menús más lentos que en F5 (≈119 frente a 138 fps):** pasa igual con la barrera apagada, así que es el estado de la máquina hoy y no las correcciones.
- **Tiempo de GPU por fotograma:** sigue sin separarse (contadores de GPU a 0, pendiente de F5). Solo hay utilización global.

### 5.6 Anomalías nuevas
- **Ninguna detectada [V]:**
  - simulación idéntica;
  - 0 fallos;
  - 0 desbordes de rango;
  - 0 fallos de pipeline;
  - cuadrículas a ≤ 4/255 del software en los fotogramas comparados.
- **Diferencia residual con el GS por software** (combate 1600/2400: 2 300–3 600 píxeles > 32/255, cuadrícula ≤ 4):
  - es la diferencia de renderizador que ya existía (bordes, filtrado, sombras), no una variación entre ejecuciones;
  - el mandato no permite tomar el software como correcto automáticamente, así que no se considera fallo.

## 6. Commits y publicación [V]
- **IronGS:** `b096d2e`, «core2: order writes after texture reads of a target (IN-541); keep full-range vertex XY (IN-542)», sobre `5aac648`. Publicado en `https://github.com/Isaaki87/IronGS` (`main`, comprobado con `git ls-remote`).
- **Tekken4NativeRecomp:**
  - `fe0c99a`: submódulo → `b096d2e`; diagnósticos de `t4native`; `tools/hash_diverge.py`; referencias Vulkan `combat` y `combat_paul`;
  - un commit posterior de documentación con este informe.
  - Los dos están publicados en `main`.

## 7. Recuperación desde GitHub
`tools/recovery_test.py`, OK en 13 min (2026-12-05 23:55 → 2026-12-06 00:08), log `logs/recovery_test-20261205-235542.log` (local) [V]:
- Clon limpio con submódulos desde GitHub: HEAD `fe0c99a` e IronGS `b096d2e`, los dos los esperados.
- IronGS compilado en el clon: **CTest 210/210**. SPIR-V del clon idéntico al de este checkout (38 módulos, `a45610fa…`).
- Traducción regenerada dos veces: árbol `2d115344…`, IDÉNTICO.
- Referencias de software `diag`, `combat`, `combat_paul`, `practice`: MATCH.
- Referencias Vulkan `diag` (diferencia 0) y `combat` renovada (diferencia 0): MATCH.
- 0 rutas al checkout original en ficheros versionados. Clon: 404 MB, borrado al terminar.

## 8. Almacenamiento
- **Pico de temporales de la fase:**
  - `build/f51`: 170 MB (hashes, volcados crudos y estadísticas);
  - `build/diag/f51_*`: 18 MB.
  - Muy por debajo de 15 GB.
- **Borrado al cierre:**
  - `build/f51`;
  - `build/diag/f51_*` (incluidas las copias de fotogramas de las comparaciones);
  - todo el scratchpad de la sesión: capturas de fases anteriores, scripts y el parche de diagnóstico `f51_diag.diff`. El parche no se publicó y su contenido queda descrito en el §3.
- **Total del proyecto tras la limpieza:** 4 997 206 523 B. Incluye la compilación de pruebas de IronGS en `build/irongs`.
- **Sin publicar:** ninguna imagen, volcado, estado ni dato protegido del juego.

## 9. Problemas pendientes
1. **Prueba física del usuario** (ventana, teclado, mando): sigue siendo la condición de F5 para F6 [P].
2. **CI de GitHub Actions del commit `b096d2e`** de IronGS (Windows y Linux): revisarlo en la web [P].
3. **Referencia Vulkan `combat_full`:** no se repitió (campaña de más de 30 min). Puede salirse en los fotogramas con la franja; si pasa, se renueva como `combat`/`combat_paul`, con la misma justificación [P].
4. **Contadores de GPU** de `render_counters()` a 0 (heredado de F5) [P].
5. **Diferencias de borde y de mezcla frente a la referencia CPU** en el fixture nuevo de WAR. Son anteriores a esta fase, deterministas y no afectan al juego; quedan documentadas en la prueba [V].
6. **Capas de validación de Vulkan:** no instaladas [P, opcional].

## 10. Veredicto

**GO.** Las dos anomalías tienen causa probada y están corregidas en IronGS de forma genérica, con pruebas de regresión:
- el combate es repetible bit a bit en imagen y memoria GS (PAL50, PAL60, 480p, con y sin ventana, FIFO y Mailbox);
- la franja del 1600 desapareció;
- las referencias de software siguen en MATCH;
- el rendimiento no cambia.

F6 y F7 no se han iniciado. VU0, VU1, EE, SPU2, el pacer, IronRender, WebGPU y el escalado no se han tocado.
