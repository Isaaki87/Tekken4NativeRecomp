# Relevo entre instancias de Claude

Las dos instancias tienen la misma función.

Antes de empezar:
- Lee este archivo, `ESTADO_PROYECTO.md` y `DECISIONES_TECNICAS.md`.
- Actualiza este archivo después de cada avance significativo.
- No hagas copias de estos documentos.

## Última entrada — 2026-12-05 (Claude, sesión F1)

**Tarea actual:** F1, «Certificación de los cimientos tecnológicos».
- **COMPLETADA**, con veredicto **GO CONDICIONADO**.
- La F2 no se ha iniciado y necesita la autorización del usuario y las decisiones D-F1-1 a D-F1-4.

**Trabajo completado en F1:**
- **F1.1, licencias.**
  - Se han identificado dos linajes de CoreGS:
    - L1 (MIT): GT4Recomp @ `b0008e8a`.
    - L2 (Apache-2.0): `moesuito/coregs` @ `7b9a763c`.
  - Hay una tabla de componentes con licencias y atribuciones. El análisis de GPL y LGPL y la valoración de la sala limpia, incluido el problema de Q-GSDX-COMPARISON, están en `DECISIONES_TECNICAS.md` §2.
- **F1.2, arquitectura de IronGS.**
  - Separación en módulos, tareas del fork, aislamiento de GT4 y evaluación del interlock: el interlock es la ruta principal y tiene respaldos validados por un oráculo. Ver §4.
- **F1.3, procedimiento PAL.** Análisis estático del ELF y procedimiento de recompilación en 8 pasos. Ver §5.
  - Overlays en `.vudata`.
  - SetGsCrt en `0x280BE0`, con el modo de vídeo decidido en tiempo de ejecución.
  - No hay IRX incrustados.
  - Unos 145 syscalls.
- **F1.4 y F1.5, recuperación y almacenamiento.**
  - Qué se versiona y qué se regenera, versiones fijadas, reconstrucción en 6 pasos y prueba obligatoria. Ver §6.
  - Almacenamiento actual: 4,2 GiB (es la ISO); quedan 303 GB libres en C:.
- Informe `reports/INFORME_OPERACION_PUNO_DE_ACERO_F1.md`.

**Resultados verificados:**
- Todas las versiones y los SHA de §6.2.
- clang 23.1.4 instalado en `C:\Program Files\LLVM`.
- MSVC 14.44.35207 y Windows SDK 10.0.26100.0.
- CMake 4.4.4 y Ninja 1.13.2.
- **No hay Vulkan SDK instalado**: falta en `C:\VulkanSDK`.

**Hipótesis pendientes:**
- Si RADV (Steam Deck) expone el interlock.
- Si ROAA sirve en Android.
- Si L2 contiene las correcciones de `hw_gs` hasta `cb1704b`.
- Si el grupo de overlays 1 es VU1 y el 2 es VU0.
- Si hay selector de 60 Hz.
- Dónde están los IRX de sonido, pad y tarjeta.
- Si DATA.BIN está comprimido o cifrado.
- Si `1cd38872` es la corrección del salto en la última instrucción de una unidad.
- La revisión de la ISO en Redump.

**Bloqueos:**
- Decisiones D-F1-1 (base y licencia de IronGS), D-F1-2 (riesgo de sala limpia), D-F1-3 (auditoría de similitud contra PCSX2) y D-F1-4 (SDL3).
- Autorización de la F2.
- Instalar el Vulkan SDK 1.4.363.1, una descarga grande que también necesita autorización.

**Siguiente acción exacta, si el usuario autoriza la F2:**
1. Crear el repositorio privado en GitHub.
   - `gh` no está instalado. Hay que preguntar cómo crearlo: instalar gh o usar la web.
   - Los commits se hacen con `-c user.name=Isaac -c user.email=<del usuario>` en cada orden, como en TTT.
2. Escribir `deps.lock.json` y `toolchain.lock.json` con los valores de §6.2.
3. Traer L2 @ `7b9a763c` (≈1,3 MB) y hacer el diff contra L1 por la API.
4. Ejecutar la auditoría de procedencia (§4b.3) **antes** de modificar IronGS.

**Archivos relevantes:**
- `docs/DECISIONES_TECNICAS.md` §2, §4, §5 y §6.
- `reports/INFORME_OPERACION_PUNO_DE_ACERO_F1.md`.
- Script de análisis del ELF usado en F1: estaba en el scratchpad de la sesión, que no se conserva. Se rehará como `tools/elf_analyze` en la F2b.

**No repetir:**
- El hash de la ISO.
- La investigación web de linajes y licencias de CoreGS (los SHA están en §2.1).
- La lectura de Q-GSDX-COMPARISON. Además, el agente que escriba código de IronGS **no** debe leerlo: queda en cuarentena.
- La búsqueda de la llamada a SetGsCrt (`0x280BE0`, llamadas desde `0x28AAC8` y `0x28AB40`).
- Clonar GT4Recomp entero. No es necesario.
- Abrir el `.url` que acompaña a la ISO.
