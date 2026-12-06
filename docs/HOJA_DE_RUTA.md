# Hoja de ruta — Tekken 4 Native Recomp

Cada fase necesita autorización explícita del usuario antes de empezar. Las estimaciones de almacenamiento son presupuestos y se revisan antes de ejecutar.

| Fase | Objetivo | Entregables | Criterio de salida | Almacenamiento estimado |
|---|---|---|---|---|
| **F0** ✅ | Investigación, auditoría y planificación | `docs/*`, `reports/INFORME_OPERACION_PUNO_DE_ACERO_F0.md` | Informe entregado | < 1 MB |
| **F1** ✅ | Certificación de los cimientos (licencias, arquitectura IronGS, procedimiento PAL, recuperación) | `reports/INFORME_OPERACION_PUNO_DE_ACERO_F1.md`; `DECISIONES_TECNICAS.md` §1–§6 | GO CONDICIONADO a D-F1-1 a D-F1-4 | < 1 MB |
| **F2** ✅ | Fundación del código | Repositorios privados en GitHub (principal + submódulo IronGS); `deps.lock.json`, `toolchain.lock.json`; auditoría de procedencia (`audit/f2/`); IronGS portable; `tools/` con logs; traducción determinista; `reports/INFORME_OPERACION_PUNO_DE_ACERO_F2.md` | Cerrada: publicada y recuperada desde GitHub (`recovery_test.py` OK, 208/208) → GO para F3 | Real: +204 MB (deps 134, builds 41, generado 21) |
| F2b | Análisis PAL sin ejecutar el juego | Descubrimiento de funciones del ELF, enumeración de los overlays DVP, cobertura del kernel HLE frente a los ≈145 syscalls, investigación del índice de DATA.BIN | Informe con la cobertura estática | < 0,3 GB |
| F2c | Primer arranque | EE recompilado + kernel HLE + IOP + CDVD sobre el runtime base (sin GS o con GS nulo); trazas de arranque | Llega al bucle principal y procesa vblank de forma determinista, con hash por fotograma estable | ≈1–2 GB (código generado + build) |
| **F3** ✅ | Activación del runtime nativo | `build_runtime.py`, `run_diag.py`, `vu_overlays.py`, `diag.lock.json`; CI de IronGS con LLVM 23.1.4 fijado; `reports/INFORME_OPERACION_PUNO_DE_ACERO_F3.md` | Cerrada: criterios 1–7, CI de IronGS en verde (Windows y Linux) y recuperación desde GitHub MATCH → GO definitivo para F4 (no iniciada) | Real: +61 MB |
| **F4** ✅ | Primer combate nativo (mandato 2026-12-05): modos de vídeo, combate completo, determinismo frente al intérprete, auditoría VU y de subsistemas, diseño IronGS+SDL3 | `run_diag.py` con entrada, estados y clases de fallo; parches 0001 (ch9 TTE) y 0002 (IPU IDEC) fijados; 5 referencias (`diag`, `combat`, `combat_paul`, `practice`, `combat_full`); `recovery_test.py` con combate; `reports/INFORME_OPERACION_PUNO_DE_ACERO_F4.md` | Cerrada: combate completo y vuelta al menú desde el arranque, MATCH en réplicas e intérpretes, recuperación desde GitHub OK → GO para F5 (F5 no iniciada) | Real: +87 MB (dos estados de trabajo y logs); pico ≈5,5 GB |
| F4b (plan F1, movido a F7) | VU0/VU1 AOT completos (prioridad: VU1 `14A8` y `32A0`, 81,5 % de las llamadas) | Enumeración de microcódigo, AOT al 100 %, kernels exactos portables (escalar, SSE4.1, AVX2, NEON) | 0 discrepancias por carril; combate visible | ≈0,5 GB |
| **F5** ✅ | Integración de IronGS Vulkan (mandato 2026-12-05): interfaz GS, adaptador, SDL3, modos de vídeo, audio (auditoría), rendimiento base, regresiones, recuperación | Parche 0003 (observador GS); `native/` (`t4native`, SDL3 fijado); 5 referencias Vulkan; `compare_frames.py`, `perf_baseline.py`; `reports/INFORME_OPERACION_PUNO_DE_ACERO_F5.md` | Cerrada: simulación IronGS idéntica en las 5 referencias, partida completa hasta Mode Select, 3 modos, recuperación OK → GO CONDICIONADO para F6 (prueba física del usuario) | Real: +149 MB (SDL3 67, build unificado); pico ≈5,8 GB |
| **F5.1** ✅ | «Espejo de Acero»: anomalías de IronGS (no repetibilidad del suelo, franja del 1600) | IronGS `b096d2e` (IN-541, IN-542) + 2 pruebas; diagnósticos de hash exacto; `reports/INFORME_OPERACION_ESPEJO_DE_ACERO_F51.md` | Cerrada: 0/2 400 divergentes por SHA-256 en PAL50/PAL60/480p, con y sin ventana; franja corregida; 210/210 → GO | Real: pico de temporales 188 MB, borrados |
| **F6** ✅ | «Sincronía de Acero» (mandato 2026-12-06): capa audiovisual fiable y configurable | Prueba física registrada; progresivo por defecto desde el selector del juego; parches 0004 (SPU2: reverberación, MMIX) y 0005 (tiempos por subsistema); ritmo sin ráfagas; `t4native.ini`; IronGS `f3c0d5a` (IN-543); referencias `mode_480p`/`mode_pal60`; `vulkan/combat_full` renovada; `reports/INFORME_OPERACION_SINCRONIA_DE_ACERO_F6.md` | Cerrada: 3 modos certificados con hashes exactos, audio sin cortes a tiempo real, 211/211, recuperación OK → GO para F7 (no iniciada) | Real: +2,8 MB; pico de temporales ≈110 MB, borrados |
| F6b (pendiente, sin mandato) | Resto de jugabilidad del plan original | J2/VS, tarjeta de memoria, Tekken Force, todos los modos; interpolación gaussiana del SPU2; audio activado por defecto tras F7 | Partida completa del Arcade por el usuario | — |
| F7 | Rendimiento y escalado | Presupuestos por hilo, escala entera, escalador de salida, opciones de calidad | Objetivos de §6.10 en el PC y la Steam Deck | — |
| F8 | Linux y Steam Deck | Compilación nativa en Linux y paquete para Deck | Mismo hash de fotogramas que en Windows en los escenarios exactos | — |
| F9 | Android ARM64 (estudio y port) | Perfil Vulkan (D-P6), NEON, entrada táctil o mando | Por definir | — |

Reglas permanentes:
- Campañas cortas, de 30 min como máximo.
- Sin campañas masivas por inercia.
- Estados en el almacén compartido.
- Limpiar los temporales propios.
- Actualizar `RELEVO.md` tras cada avance.
