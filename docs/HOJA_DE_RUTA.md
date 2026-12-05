# Hoja de ruta — Tekken 4 Native Recomp

Cada fase necesita autorización explícita del usuario antes de empezar. Las estimaciones de almacenamiento son presupuestos y se revisan antes de ejecutar.

| Fase | Objetivo | Entregables | Criterio de salida | Almacenamiento estimado |
|---|---|---|---|---|
| **F0** ✅ | Investigación, auditoría y planificación | `docs/*`, `reports/INFORME_OPERACION_PUNO_DE_ACERO_F0.md` | Informe entregado | < 1 MB |
| **F1** ✅ | Certificación de los cimientos (licencias, arquitectura IronGS, procedimiento PAL, recuperación) | `reports/INFORME_OPERACION_PUNO_DE_ACERO_F1.md`; `DECISIONES_TECNICAS.md` §1–§6 | GO CONDICIONADO a D-F1-1 a D-F1-4 | < 1 MB |
| F2 | Fundación del código | Repositorio GitHub privado; `deps.lock.json` y `toolchain.lock.json`; pin de ps2-web-recomp; fork IronGS desde L2 con diff contra L1, atribución, **auditoría automática de procedencia** (puerta), cabeceras Khronos, cargador dinámico y perfil GT4 aislado; `tools/verify_iso`, `tools/fetch_deps`, `tools/selftest`; **primera prueba de recuperación** | Puerta de procedencia superada; reconstrucción desde cero con éxito; compilan IronGS (solo fixtures) y el recompilador | ≈1,5 GB (deps 0,6, IronGS 0,05, base 0,2, builds 0,6) |
| F2b | Análisis PAL sin ejecutar el juego | Descubrimiento de funciones del ELF, enumeración de los overlays DVP, cobertura del kernel HLE frente a los ≈145 syscalls, investigación del índice de DATA.BIN | Informe con la cobertura estática | < 0,3 GB |
| F2c | Primer arranque | EE recompilado + kernel HLE + IOP + CDVD sobre el runtime base (sin GS o con GS nulo); trazas de arranque | Llega al bucle principal y procesa vblank de forma determinista, con hash por fotograma estable | ≈1–2 GB (código generado + build) |
| F3 | IronGS mínimo | Fork de CoreGS fijado y separado de GT4; Vulkan con cargador dinámico; histograma de funciones GS de T4; captura GIF y oráculo `cpuref` | Logos y menú visibles a 1×; oráculo GS sin discrepancias en fixtures | ≈1 GB |
| F4 | VU0/VU1 AOT completos | Enumeración de microcódigo, AOT al 100 %, kernels exactos portables (escalar, SSE4.1, AVX2, NEON) | 0 discrepancias por carril; combate visible | ≈0,5 GB |
| F5 | Sonido y vídeo | SPU2, controlador de sonido real, IPU para los vídeos, pacer y temporización | Combate con audio sin cortes; vídeo de introducción | — |
| F6 | Jugabilidad | Pad (SDL3), tarjeta de memoria, Tekken Force, todos los modos | Partida completa del Arcade por el usuario | — |
| F7 | Rendimiento y escalado | Presupuestos por hilo, escala entera, escalador de salida, opciones de calidad | Objetivos de §6.10 en el PC y la Steam Deck | — |
| F8 | Linux y Steam Deck | Compilación nativa en Linux y paquete para Deck | Mismo hash de fotogramas que en Windows en los escenarios exactos | — |
| F9 | Android ARM64 (estudio y port) | Perfil Vulkan (D-P6), NEON, entrada táctil o mando | Por definir | — |

Reglas permanentes:
- Campañas cortas, de 30 min como máximo.
- Sin campañas masivas por inercia.
- Estados en el almacén compartido.
- Limpiar los temporales propios.
- Actualizar `RELEVO.md` tras cada avance.
