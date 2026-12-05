# INFORME — Operación Puño de Acero, F0

Proyecto: Tekken 4 Native Recomp · Fecha: 2026-12-05 · Autor: Claude (instancia F0)
Alcance: solo investigación, auditoría y planificación. No se ha programado, compilado, clonado ni extraído nada. Tekken Tag e IronRender no se han modificado.

Leyenda: **[V]** hecho comprobado · **[H]** hipótesis · **[P]** decisión pendiente del usuario.
El detalle completo está en `docs/ESTADO_PROYECTO.md`, `docs/DECISIONES_TECNICAS.md` y `docs/HOJA_DE_RUTA.md`.

## 1. Resumen ejecutivo

- **ISO identificada [V].** Tekken 4 **PAL Europa, SCES-50878**, `VER = 1.00`, `VMODE = PAL`.
  - SHA-256 `826121dcb5a85a8f085c267bcd385114e2d9c160b921291bce9d95a3376f3e6a` (4 476 272 640 B).
  - El ejecutable `SCES_508.78` no tiene símbolos e incluye 23 overlays de microcódigo VU enumerables estáticamente.
- **Ya existen dos proyectos públicos de Tekken 4 [V].** Ambos son GPL y usan PS2Recomp.
  - PAL: arranca, pero aún no muestra texturas y el sonido es mudo.
  - USA: «public beta» con netcode.
  - Hay que decidir cómo nos relacionamos con ellos. [P]
- **CoreGS 2.0 [V]:** licencia MIT, escrito en sala limpia, Vulkan 1.2, rasterizado por hardware. HEAD `b0008e8a…`. Es una base viable para IronGS si se resuelven tres problemas:
  - la parte específica de GT4,
  - las cabeceras Vulkan copiadas de PCSX2,
  - el enlace con `vulkan-1.lib` y la ventana Win32.
- **Recomendación.** Base de recompilación ps2-web-recomp (MIT), donde está todo el conocimiento de Tekken Tag, con IronGS como fork de CoreGS en Vulkan nativo.
  - **Regla:** ningún código GPL en el ejecutable del juego. Es la lección del bloqueo de publicación de Tekken Tag v0.2.0.

## 2. Hechos comprobados [V]

### 2.1 ISO

| Campo | Valor |
|---|---|
| Ruta | `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\Tekken 4 [NTSC-PAL] [Es,Fr,De,En,It]\Tekken 4.iso` |
| Tamaño | 4 476 272 640 B (2 185 680 sectores) |
| SHA-256 | `826121dcb5a85a8f085c267bcd385114e2d9c160b921291bce9d95a3376f3e6a` |
| SHA-1 / MD5 | `405e8bb5e5662e9ef683f1785851ea8f73b87e87` / `65df1ad58683aa5154966441a74fd8c2` |
| Volumen | `TEKKEN4`, NAMCO, creado el 2002-08-10 |
| SYSTEM.CNF | `BOOT2 = cdrom0:\SCES_508.78;1`, `VER = 1.00`, `VMODE = PAL` |
| Contenido | `SCES_508.78`, `SYSTEM.CNF`, `IRX/IOPRP243.IMG`, `TEKKEN/DATA.BIN` (2,69 GB), `TEKKEN/DATA2.BIN` (1,78 GB) |

### 2.2 Ejecutable principal `SCES_508.78`

- 1 966 528 B, SHA-256 `30caf994ee029144a95c7dfa96fd5527b2d7a447f7951e054f4eaae79158e5f4`, CRC estilo PCSX2 `F48F994A`.
- Entrada en `0x00180088`. `.text` mide 1,16 MiB, `.bss` ≈27 MiB y el espacio total ≈30 MB.
- `.mfifo` mide 0x80040 B en `0x00100000`, así que el juego usa MFIFO.
- No tiene `.symtab`.
- 23 overlays `.DVP` (17 672 B): un grupo de 18 (13 888 B), otro de 4 (3 344 B) y uno suelto (440 B).
- Bibliotecas SCE: libgraph 2347; libdma, libpkt, libipu y libscf 2400; libpad 2410; libmpeg y libcdvd 2420; libmc 2430.
- IOPRP243 (2001-12-05) reemplaza los módulos de ROM del IOP (CDVD, FILEIO, MODLOAD, THREADMAN, SIF…).

### 2.3 Herramientas de recompilación (HEAD a 2026-12-05)

| Proyecto | Commit | Licencia | Notas |
|---|---|---|---|
| snuri00/ps2-web-recomp | `d8a0a452274447b8e1da984bba1a82f7716e3e8f` (2026-11-12) | MIT | Base de Tekken Tag. EE→C++, VU1 AOT, IOP con interpretación de IRX, SPU2, IPU y GS compute en WebGPU. |
| ran-j/PS2Recomp | `ccc1655f4fe015b1615eb1a5d63e15acf6d69561` (2026-11-24) | GPL-3.0 | Experimental, flujo con Ghidra, GS por CPU. Base de casi todos los ports comunitarios. |
| moesuito/gt4-staticrecomp | `b0008e8a93b05ff0556cb3347204699c225d85bc` (2026-11-11) | MIT (la API de GitHub dice NOASSERTION) | Producto para un solo juego. Incluye CoreGS 2.0. |

### 2.4 CoreGS 2.0

- Está en `native/hw_gs/core2` y sus módulos hermanos, con la especificación en `docs/hw-renderer-spec/`.
- Licencia MIT; sala limpia según la decisión 0070.
- Técnica:
  - Vulkan 1.2 y shaders GLSL compilados a SPIR-V con glslang 16.2.0 fijado.
  - Rasterizado por hardware con un fragment shader uber y variantes preparadas.
  - Memoria GS con sombra en CPU y superficies en GPU con escritura de vuelta.
  - Escala entera de 1 a 12, FXAA e hilo de presentación.
- Dependencias: xxHash y stb_image. SDL3 solo para la entrada.
- Puntos débiles:
  - las cabeceras Vulkan vienen de un checkout de PCSX2,
  - enlaza con `vulkan-1.lib`,
  - la ventana es Win32,
  - tiene ajustes propios de GT4.

### 2.5 Tekken Tag (auditoría de solo lectura)

Conocimiento reutilizable, ya verificado en aquel proyecto (detalle en `DECISIONES_TECNICAS.md` §3):
- VU0 exacto con TwoProduct y Fast2Sum, sin MXCSR.
- Reescritura exacta de las flags sticky.
- Causa de los picos: la espera de la CV del hilo VU1 (corregido con FIX2).
- Los P99 los provoca el pacer, no el EE.
- Regla del alfa constante en el GS.
- Clasificación del feedback FX5, CLUT y `decode_multi`.
- Escalado entero con escalador de salida.
- Método de búsqueda para el widescreen.
- Tarjeta de memoria atómica.
- Método de medida: marcas de tiempo GPU pareadas y A/B intercalado.
- Bloqueo legal: código GPL dentro del ejecutable.

### 2.6 Proyectos públicos de Tekken 4

- `PS2recomp-swiss-team/tekken4-recomp`: GPL-3.0, PAL SCES-50878. Su README dice «v2.00»; nuestro disco dice `VER = 1.00`.
- `TheWishin/Tekken4Recomp`: USA SLUS-20328, beta con rollback.
- No se ha leído su código.

## 3. Hipótesis [H]

1. El grupo de overlays `55299` es microcódigo VU1 y el `55283` es microcódigo VU0. Puede haber más microcódigo subido como datos.
2. DATA.BIN y DATA2.BIN están comprimidos o cifrados y su índice está en el ELF; empiezan con bytes de alta entropía y sin cabecera visible.
3. Los IRX de sonido, pad y tarjeta se cargan desde `rom0:` o desde DATA.BIN; no aparecen en claro en el ELF ni en el IOPRP.
4. No se sabe si el juego tiene selector de 60 Hz, ni su resolución y modo de campos. Se medirá en los registros GS durante F1/F2.
5. La revisión de la ISO no está contrastada (Redump: ECONNREFUSED).
6. Falta confirmar si `hw_gs` incluye paraLLEl-GS (LGPL), que se menciona en el LICENSE de GT4Recomp.
7. El modelo de superficies de CoreGS puede fallar con el render-to-texture de Tekken 4. Hay que medirlo con un histograma de funciones GS.

## 4. Decisiones adoptadas y propuestas

- **Adoptadas, por mandato:**
  - Vulkan nativo.
  - Portabilidad a Windows, Linux, Steam Deck y Android ARM64.
  - Recuperabilidad desde GitHub y la ISO.
  - Ningún dato del juego en Git; el `.gitignore` ya está creado.
- **Propuestas:**
  - Base ps2-web-recomp.
  - IronGS como fork MIT de CoreGS en `b0008e8a…`, separado de GT4:
    - cargador Vulkan dinámico,
    - cabeceras de Khronos,
    - abstracción de plataforma,
    - núcleo Vulkan 1.2 sin interlock,
    - modo exacto con oráculo `cpuref`.
  - Capa `simd/` portable (escalar, SSE4.1, AVX2, NEON).
  - Todo AOT, sin JIT.
  - Validación diferencial en cuatro niveles: lockstep EE/VU, GS frente a cpuref, PCSX2 externo como oráculo de sistema y fixtures sintéticos.
  - Ver `DECISIONES_TECNICAS.md` §4–§7.

## 5. Decisiones pendientes del usuario [P]

| ID | Decisión | Recomendación |
|---|---|---|
| D-P1 | Base de recompilación y commit | ps2-web-recomp MIT @ `d8a0a45` |
| D-P2 | Relación con los proyectos GPL de Tekken 4 | Ideas y README sí; código no |
| D-P3 | Conflicto de nombre IronGS con `IronRender/src/irongs` | IronGS = fork de CoreGS; IronRender se queda como laboratorio sin tocar |
| D-P4 | GS principal: CoreGS (hardware) o compute exacto | CoreGS principal y compute como oráculo y reserva |
| D-P5 | Distribuir binarios o solo fuentes | Solo fuentes y compilación local |
| D-P6 | Perfil Vulkan para Android | Se decide en la fase Android |
| D-P7 | Repositorio GitHub (nombre, visibilidad) | Privado al principio |
| — | Autorizar F1 | — |

## 6. Almacenamiento

- El proyecto ocupa ≈4,2 GiB; la ISO es casi todo.
- La documentación pesa menos de 100 KB.
- No hay dependencias, clones ni compilaciones.
- Los temporales de análisis están en el scratchpad de la sesión y no se quedan en el proyecto.

## 7. Estado

**F0 está completada. Me detengo aquí.** F1 empezará solo con la autorización del usuario. La siguiente acción exacta está en `docs/RELEVO.md`.
