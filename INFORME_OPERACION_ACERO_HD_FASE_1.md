# Operación ACERO HD: fase 1, migración a IronGS 0.2.0

- **Fecha:** 2026-12-12.
- **Alcance:** migrar Tekken 4 Native Recomp de IronGS 0.1.0 (`3cd71b5`) a 0.2.0 (`4d8f68a8c85178499cd1c766a70abaf154797314`), con certificación diferencial a resolución nativa e inventario de capacidades HD, sin implementarlas.
- **Fin de la fase 1.** No se ha iniciado la fase 2.

## 0. Veredicto: **GO**

| Criterio | Resultado |
|---|---|
| Fidelidad a x1 | **Idéntica bit a bit.** 7/7 referencias: 172/172 imágenes con SHA-256 igual entre 0.1.0 y 0.2.0. Además, 50p, 16:9 y 50p+16:9: 188/188 imágenes iguales |
| Simulación | **Exacta.** Ciclos EE, fotogramas, 0 fallos y 0 fallos de traducción iguales en todas las ejecuciones; las 7 referencias Vulkan dan MATCH con 0.2.0 |
| Audio | 0 cortes en 8/8 sesiones acompasadas con audio y DRC |
| Rendimiento a x1 | **Neutro**, dentro del ruido entre rondas (§4) |
| DISPLAY_CONTAIN | **0 activaciones** en Tekken 4, con todas las imágenes presentadas en 8 sesiones en ventana más 7 rutas sin ventana |
| Barrera de presentación | **Verificada:** con la validación de sincronización de Vulkan, 0.1.0 da `SYNC-HAZARD-WRITE-AFTER-WRITE` (blit tras borrado) y 0.2.0 ninguno, sin errores nuevos |
| Cambios necesarios en Tekken 4 | **Ninguno en el código.** Solo el puntero del submódulo |
| Regresiones | **Ninguna detectada** |

## 1. Estado inicial y preservación

| Elemento | Valor |
|---|---|
| `main` local de Tekken 4 | `424ca42` (v0.1.1, sin push), intacto |
| Submódulo IronGS en `main` | `3cd71b5` (IronGS 0.1.0) |
| Motor certificado v0.1.0/v0.1.1 | `build/v010/bin/t4native.exe` `63ed0b61a4e6e52aa2ebbf12ff060dd694a0370563afc166b2ce53b2fc9a8bdb` (sin recompilar ni tocar) |
| Paquete público v0.1.1 | `f0797ee048617d6f257d194072874fb9ebdedee128bd3f567b8fd04c7a1c8dc7` (intacto) |
| ZIP de fuentes v0.1.1 | `c1dd0c5e7baf81847d161eea45cab56d8589f7a38ff31d836478140b4d931fec` (intacto) |
| `deps/` | `fetch_deps` OK (pin + parches 0001–0018 verificados) |

**Rama `acero-hd`**, creada desde `424ca42`. Solo cambia el puntero del submódulo `irongs` → `4d8f68a`, en un commit local sin push. `build/runtime` y `build/v010` no se han tocado.

**Vuelta a IronGS 0.1.0:** `git switch main` y `git -C irongs checkout 3cd71b5` (o `git submodule update`). El motor certificado sigue en `build/v010/bin` y no hay que recompilar nada para volver.

## 2. Integración

- **Motor 0.2.0:** `tools/build_runtime.py --build-dir build/acero_hd/bin --target t4native` → `build/acero_hd/bin/t4native.exe` `98ff350c4de0d4af33cccd6f21d405223f1a7a425de8f68d3775d8a0afcd8937`. Compilación en 3 min 17 s.
  - El script termina con «ps2run was not linked» solo porque se pidió únicamente `t4native`.
  - El mismo glslang 16.7.0, Vulkan-Headers y clang que el motor certificado.
- **Mismas fuentes que el motor certificado:** `git diff v010-privada 424ca42 -- native patches deps.lock.json games tools/build_runtime.py` está vacío. La única diferencia entre los dos motores es IronGS.
- **Incompatibilidades:** ninguna. La API pública `coregs` no cambió; no hizo falta tocar el anfitrión, los parches ni la simulación.
- **Tecnologías experimentales:** todas desactivadas (PAIR_MERGE, OVER_PERSIST y demás, por defecto). Las únicas novedades activas en 0.2.0 son las correcciones con valor por defecto activo:
  - DISPLAY_CONTAIN y la barrera actúan a cualquier escala;
  - la alineación de sprites, los recortes UV y PA2 solo a escala > 1.

## 3. Certificación diferencial (fidelidad, simulación, modos)

**Método:**
- `tools/run_diag.py --gs irongs` con el guion, los fotogramas y el muestreo de cada referencia de `games/tekken4/vulkan/`, una vez con cada motor (`T4_DIAG_ENGINE`).
- Se compara el SHA-256 **exacto** de cada imagen. IronGS es determinista en Tekken 4 desde F5.1, así que una sola diferencia aparecería.
- La simulación se compara con `--expect-vk`: ciclos EE exactos y rejilla de color.

| Referencia (modo de vídeo) | Fotogramas | Imágenes iguales | Ciclos EE iguales | `--expect-vk` 0.1.0 / 0.2.0 |
|---|---|---|---|---|
| diag (arranque, PAL50) | 600 | 6/6 | sí | MATCH / MATCH |
| combat (PAL50, Kazuya, escenario 1) | 2400 | 24/24 | sí | MATCH / MATCH |
| combat_paul (PAL50) | 2400 | 24/24 | sí | MATCH / MATCH |
| practice (PAL50) | 2400 | 24/24 | sí | MATCH / MATCH |
| mode_480p (**60 Hz** progresivo) | 2400 | 24/24 | sí | MATCH / MATCH |
| mode_pal60 (**60 Hz** PAL60) | 2400 | 24/24 | sí | MATCH / MATCH |
| combat_full (arcade completo hasta récords) | 11500 | 46/46 | sí | MATCH / MATCH |
| **Total x1, 4:3** | | **172/172** | | **7/7** |

Modos adicionales, con los mismos guiones:

| Modo | Rutas | Imágenes iguales 0.1.0 = 0.2.0 |
|---|---|---|
| **50 Hz progresivo** (50p: `T4_REFRESH=50` + captura progresiva, la que activa el anfitrión con `pal50p`) | combat, combat_full | 70/70 |
| **16:9** (`T4_ASPECT=16:9`) | combat, mode_480p | 48/48 |
| **50p + 16:9** | combat, combat_full | 70/70 |
| `T4_REFRESH=50` sin captura (sin efecto en el modo selector) | combat, mode_480p | 48/48 |

**Controles de que cada modo se aplicó:**
- En 16:9 cambian las imágenes del combate frente a 4:3 (10/24 en combat, 8/24 en 480p), y el anfitrión registra `aspect_wide=1` y 2 cambios de formato.
- La captura 50p cambia 24/24 imágenes frente a PAL50 por campos.
- El primer intento de 50p sin la captura no la activaba, porque `run_diag` fuerza el modo «selector». Se detectó y se repitió con la captura.

**Diferencias gráficas a x1: ninguna.** No hay ninguna que explicar.

### DISPLAY_CONTAIN

- Se contaron las activaciones de la ruta de contención (`COREGS_CORE2_DISPLAY_TRACE`, que imprime cada imagen resuelta por contención).
  - Sin ventana, solo se componen las imágenes muestreadas: 0 activaciones en arcade completo, arcade completo 50p, 480p, PAL60, práctica y Paul.
  - En ventana, con todas las imágenes presentadas: 0 activaciones en las 8 sesiones de rendimiento (PAL50 y 480p).
- **En Tekken 4 la búsqueda por base exacta siempre encuentra la fuente**, así que DISPLAY_CONTAIN no cambia nada. Coherente con las 172/172 imágenes iguales.

### Barrera de presentación (F1.13)

- Mismo arranque en ventana (600 fotogramas) con `VK_LAYER_KHRONOS_validation` del Vulkan SDK 1.4.363.1 instalado y `VALIDATE_SYNC=true`:
  - **0.1.0:** 10 `SYNC-HAZARD-WRITE-AFTER-WRITE`, todos «vkCmdBlitImage writes to VkImage … previously written by vkCmdClearColorImage». La capa deja de repetir el mensaje a las 10 veces.
  - **0.2.0:** 0 errores de sincronización.
- Los otros 4 mensajes son idénticos en ambos motores y anteriores a esta fase: una dependencia de subpase sin `BY_REGION`, dos llamadas de capacidades NV del cargador y objetos sin liberar al cerrar.
- La simulación coincide en ambas ejecuciones.

## 4. Rendimiento, audio, latencia y energía (x1)

**Método:**
- `tools/perf_baseline.py --window --paced`, con audio y DRC activos, temporización de GPU del anfitrión (activa por defecto) y potencia de la GPU con `nvidia-smi` cada 200 ms.
- Orden ABBA (0.1.0, 0.2.0, 0.2.0, 0.1.0) en las rutas PAL50 (combate: fotogramas 1700–2400) y 480p (combate: 1900–2400).
- Banco: 5700X3D, RTX 4080 SUPER, perfil por defecto de la v0.1.1. La simulación dio MATCH en las 8 sesiones.

| Métrica (combate, media de 2 rondas) | PAL50 0.1.0 | PAL50 0.2.0 | 480p 0.1.0 | 480p 0.2.0 |
|---|---|---|---|---|
| FPS | 49,91 | 49,99 | 60,00 | 60,00 |
| Frametime P99 (ms) | 20,12 | 20,24 | 16,75 | 16,76 |
| Trabajo P50 / P99 (ms) | 5,59 / 11,40 | 5,52 / 9,40 | 7,07 / 11,21 | 7,08 / 10,55 |
| CPU hilo GS (ms/fotograma) | 6,95 | 6,85 | 8,31 | 8,24 |
| CPU emulación (ms/fotograma) | 5,85 | 5,76 | 7,19 | 7,18 |
| GPU (ms/fotograma, media / P99) | 5,62 / 14,71 | 5,66 / 10,97 | 4,80 / 8,53 | 4,91 / 8,11 |
| Latencia de presentación P99 (ms) | 11,38 | 6,84 | 9,12 | 8,16 |
| Mando → imagen P50 (ms) | 20,32 | 20,32 | 16,98 | 16,98 |
| Intervalos tardíos en el combate | 2 | 1 | 0,5 | 0 |
| Cortes de audio | 0 | 0 | 0 | 0 |
| Núcleos de CPU del proceso | 0,578 | 0,583 | 0,679 | 0,657 |
| Potencia GPU media (W) | 26,0 | 24,8 | 26,8 | 26,9 |

**Lectura:**
- Todas las diferencias están dentro de la variación entre rondas del mismo motor. Por ejemplo, la GPU media de 0.1.0 va de 4,28 a 6,97 ms en PAL50.
- No hay tendencia de coste. La barrera es un único comando por presentación.

**Sesión completa:**
- 1 fotograma > 33 ms en 0.2.0 frente a 2 en 0.1.0, ambos aislados y ajenos a IronGS:
  - 0.2.0, fotograma 752 (vídeo de introducción): 32 ms del hilo de emulación, con GS 2,9 ms y GPU 0,1 ms.
  - 0.1.0, fotograma 2307: espera de GPU de 44,9 ms.
- Son las mismas paradas aisladas del anfitrión ya documentadas en F10/F11.
- En 480p, unos 150 intervalos tardíos fuera del combate en ambos motores, iguales.

**Energía:**
- Solo la potencia de la GPU (`nvidia-smi`): equivalente.
- La potencia del paquete de CPU no se puede medir en este banco, y la Ally X no se ha medido en esta fase.

**Primera ejecución de un exe nuevo:** compila la caché de *pipelines* (diag: 16,7 s la primera vez frente a 3,4 s después). No es una regresión: le pasaría a cualquier motor recién compilado.

## 5. Inventario de capacidades HD (sin implementar)

Comprobación de disponibilidad: rutas combat (PAL50) y mode_480p a x2 y x3, con 0.1.0 y 0.2.0.

| Tecnología | Disponible para Tekken 4 | Cómo se activa hoy | Evidencia |
|---|---|---|---|
| **AlignScaledSprites** | Sí, automática a escala > 1 | Activa por defecto; `COREGS_CORE2_SPRITE_ALIGN=0` la desactiva | 196 610 bordes alineados (combat) y 786 539 (480p) por sesión a x2/x3 |
| **Recorte UV por lote** | Sí, automático a escala > 1 | Activo; `COREGS_CORE2_SPRITE_UVCLAMP=0` | Incluido en el control de atribución (abajo) |
| **Recorte UV por sprite** | Sí, automático a escala > 1 | Activo; `COREGS_CORE2_SPRITE_UVCLAMP_SPRITE=0` | 65 251 lotes y 147 456 ejes recortados (combat); 67 630 y 163 840 (480p) |
| **Corrección PA2** | Sí (dentro del recorte por sprite) | Siempre, con el recorte por sprite | Sin contador propio; cubierta por el control de atribución |
| **Filtro Lanczos** | Sí, en IronGS | Solo `COREGS_CORE2_PRESENT_FILTER=lanczos` (variable de entorno). Sin opción en `t4native.ini` ni en el launcher | Solo afecta a la presentación en ventana: no aparece en las capturas; no evaluado |
| **Escalado interno x2 / x3** | Sí, funciona | Solo `T4_SCALE=n` o `COREGS_HW_SCALE` (entorno). Sin opción en `t4native.ini` ni en el launcher | x2 y x3: simulación MATCH en combat y 480p, 0 fallos |

**Atribución a x2:**
- 0.2.0 cambia casi todas las imágenes frente a 0.1.0 a x2 y x3 (combat 23/24, 480p 22/24 distintas). Es lo esperado: las correcciones HD actúan.
- Con los tres interruptores a `0`, 0.2.0 a x2 es **idéntico** a 0.1.0 a x2 (24/24 en combat y en 480p).
- Por tanto, **toda la diferencia a escala > 1 viene de esas tres funciones** (y de PA2 dentro de ellas).
- Su calidad visual en Tekken 4 (costuras, bordes, retratos VS) **no se ha evaluado**: es trabajo de la fase siguiente.

**Para usarlas desde el launcher:** hoy la escala y el filtro solo existen como variables de entorno. Exponerlos en `t4native.ini` o en el launcher sería trabajo de fase 2, y tocaría el launcher certificado, que esta fase prohíbe modificar.

## 6. Modificaciones realizadas

| Repositorio | Cambio | Estado |
|---|---|---|
| Tekken 4, rama `acero-hd` | Submódulo `irongs` `3cd71b5` → `4d8f68a`; este informe; entrada en `docs/RELEVO.md` | Commits locales, **sin push** |
| IronGS | Ninguno | — |
| Tekken 4 `main`, v0.1.1, paquetes, launcher, Releases | Ninguno | Intactos |
| Tekken Tag | Ninguno | Intacto |

**Archivos generados:**
- `build/acero_hd/` (125 MB): motor 0.2.0, que se conserva para la fase siguiente.
- `build/acero_hd.build.out`: log de compilación.
- Los directorios temporales `build/diag/acero_*` se borraron tras extraer las métricas.
- Las métricas en bruto quedan en la carpeta temporal de la sesión: `acero_refs.jsonl`, `acero_perf.jsonl` y `vval_*.txt`.

## 7. Limitaciones

- **Banco único:** 5700X3D + RTX 4080 SUPER, con fragment shader interlock. No probado en la Ally X (AMD) ni en una GTX 970. La barrera y DISPLAY_CONTAIN no dependen de la GPU, pero el rendimiento sí.
- **Energía:** solo GPU con `nvidia-smi`; la CPU no se mide aquí.
- **Cobertura de imagen sin ventana:** las capturas son 1 de cada 100 o 250 fotogramas. La cobertura completa de DISPLAY_CONTAIN viene de los recuentos en ventana, no de los SHA.
- **El 50p** se comprobó activando la captura igual que el anfitrión en `pal50p`, con el modo elegido por el guion. No se probó con `T4_VIDEO_MODE=pal50p`, porque `run_diag` lo fuerza a «selector».
- **Sesiones largas:** sin sesiones de ≥10 min (no se han hecho campañas adicionales). Las paradas aisladas del anfitrión, ya conocidas, siguen abiertas en ambos motores.
- **Sin validación física** del usuario.

## 8. Siguiente paso (no iniciado)

La fase 2 de ACERO HD, que necesita tu autorización, podría incluir:
- evaluar la calidad a x2 y x3 en Tekken 4 con las tres correcciones;
- decidir cómo exponer la escala y el filtro Lanczos (ini o launcher);
- medir el coste a escala > 1, también en la Ally X.

Integrar `acero-hd` en `main`, hacer push o publicar sigue necesitando tu autorización expresa.
