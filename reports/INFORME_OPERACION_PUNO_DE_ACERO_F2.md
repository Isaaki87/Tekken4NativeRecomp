# Informe — Operación Puño de Acero, F2: fundación tecnológica de Tekken 4 Native Recomp e IronGS

Fecha: 2026-12-05 · Autor: Claude (Opus 5.5) · Estado: **F2 CERRADA. Publicada en GitHub (privado) y recuperada desde GitHub. Veredicto: GO para la F3**

Leyenda: **[V]** verificado en esta sesión · **[H]** hipótesis · **[P]** pendiente del usuario.

Redactado en dos tiempos. La ejecución de la F2 terminó con la publicación bloqueada porque los repositorios no existían. El cierre definitivo, del mismo día, añade la publicación, la recuperación desde GitHub y este veredicto (§5, §6.1, §9).

---

## 0. Resumen

| Bloque | Resultado |
|---|---|
| F2.1 Procedencia, licencias y dependencias | **GO**: no hay riesgo material. Las coincidencias con PCSX2 son tablas del hardware GS, código de terceros (IDCT de stb_image) y modismos triviales. [V] |
| F2.2 Repositorios | **Publicados (privados)**: `Isaaki87/IronGS` (`main` `737b4d8a`, historial completo de CoreGS, etiqueta base) y `Isaaki87/Tekken4NativeRecomp` (`main` `f10fc461`, submódulo IronGS fijado en `737b4d8a`). Los commits remotos coinciden con los locales. [V] |
| F2.3 IronGS | Cabeceras de Khronos, carga dinámica, ruta escalar para ARM64 y perfil GT4 opcional. Compila con clang 23.1.4. **CTest: 208/208** en serie, en una RTX 4080 SUPER. Comprobaciones de ARM64 y Linux: 44/44. [V] |
| F2.4 Recompilación PAL | ISO verificada. Solo se extrae el ELF de arranque. La traducción es determinista: 77 ficheros, árbol `2d115344…`, idéntico en dos ejecuciones y en un clon limpio. [V] |
| F2.5 Recuperación | Todos los scripts con logs. **`recovery_test.py` desde GitHub, en un directorio limpio y sin sustituciones: OK.** 208/208 pruebas en serie; los 77 ficheros generados coinciden con el lock y salen idénticos en dos ejecuciones; 38/38 módulos SPIR-V idénticos. [V] |
| Almacenamiento | +204 MB en el proyecto (4 680 836 778 B en total, de los que la ISO ocupa 4 476 342 811 B). El directorio temporal de auditoría (61 MB) se ha borrado. [V] |
| **Veredicto para la F3** | **GO.** La F2 está cerrada; la F3 no se ha iniciado y necesita autorización. Detalle en §9. |

---

## 1. F2.1: auditoría de procedencia, licencias y dependencias

### 1.1 Método

- Herramienta propia `tools/audit/provenance.py` (Apache-2.0), con tres subcomandos:
  - `lineage`: comparación fichero a fichero entre linajes.
  - `headers`: licencias, SPDX, copyright y palabras clave sensibles.
  - `similar`: winnowing de tokens en dos modos.
    - `norm`: identificadores y literales normalizados; detecta copia con cambios de nombre.
    - `raw`: tokens literales.
    - Además, solapamiento de comentarios en 8-gramas.
- La salida solo contiene rutas, líneas, recuentos y hashes. **No incluye texto de la referencia.**
- Regla de sala limpia aplicada:
  - El autor de IronGS no ha leído código de PCSX2 ni `Q-GSDX-COMPARISON.md`.
  - La herramienta solo devuelve ubicaciones y estadísticas.
- Referencias fijadas, en un directorio temporal fuera del repositorio (`_auditoria_f2_tmp`, 61 MB en total, **borrado** al terminar):
  - PCSX2 v2.8.2 `fd9d310ccbb6b8b62c976da8886a3c8fd3a10ff3`, checkout parcial de `pcsx2/GS` y `bin/resources/shaders` (16 MB).
  - paraLLEl-GS `cc6184af7e0c03da603045ca371ffa5dae9b0655`.
  - Control independiente: el GS de ps2-web-recomp @ `d8a0a452`.
- Evidencia versionada en `audit/f2/` (12 ficheros, 683 KB, con `auditoria_f2.log`).

### 1.2 Comparación L1 ↔ L2

| Comparación | Idénticos | Solo cambia el fin de línea | Modificados | Solo en el primero | Solo en el segundo |
|---|---|---|---|---|---|
| L1 (gt4-staticrecomp `b0008e8a`, `native/hw_gs`) ↔ L2 (coregs `7b9a763c`) | 0 | 4 | 141 (mediana de similitud 0,974) | 31: HUD, sampler, dispatch y stream sink propios de GT4, CMake por subdirectorio | 40: API pública, `profiles/gt4`, empaquetado, present_mode… |
| rc15 (`ebfe1ca5`) ↔ L2 inicial (`f8cb046`) | — | 49 | 103. Los cambios grandes están en el cargador, CMake y opciones, por la extracción; `core2_gpu` 0,93, `writeback_gpu` 0,92 | — | — |

**Conclusión:** L2 desciende de L1/rc15 de forma demostrable. Es una extracción con refactorización, no una reescritura.

### 1.3 Cabeceras y licencias de L2

- 185 ficheros:
  - 154 con SPDX Apache-2.0;
  - 4 con cabecera Apache sin SPDX;
  - 27 sin cabecera: ficheros de compilación y documentación, `stb_image.h` y `xxhash.h` (de terceros, con su propio aviso), `known_shader_variants.inc`, `flare_table` y algunas fixtures.
- Palabras clave:
  - PCSX2, GSdx, paraLLEl y ARMSX2 solo aparecen en CONTRIBUTING, en la norma que prohíbe leerlos.
  - «GPL» solo aparece en LICENSE y NOTICE: son los avisos de las licencias de terceros.
  - «tfx» es el campo TFX del registro del GS.
- L1 tenía 7 referencias a Q-GSDX y 6 a PCSX2 en comentarios. L2 las eliminó en `d001549` («Keep the generic core free of game names»). **No se oculta:** esas referencias muestran que el autor original tenía a la vista una especificación derivada de PCSX2. Es la salvedad de sala limpia ya señalada en F1 (D-F1-2).
- La relicencia de MIT a Apache-2.0 está en `4b11f0a7`, firmada por el único titular. IronGS conserva además el aviso MIT del linaje (ver §3).

### 1.4 Similitud con PCSX2 v2.8.2

| Modo | Cobertura de L2 | Fragmentos | Naturaleza |
|---|---|---|---|
| `norm` | 6,24 % | Dominada por tablas numéricas de baja diversidad (`known_shader_variants.inc` frente a `ffx_a.h`, con 2 tokens distintos). Solo 3 fragmentos tienen 12 o más tokens distintos | (a) `switch` de enum a texto en `hw_gs_decide.cpp:233-244` y `hw_cache.cpp:54-64`: modismo común. (b) Declaraciones de atributos de vértice en `hw_vertex.vert:22-28`: las impone el formato de vértice del GS |
| `raw` | 0,317 % | 34, con un máximo de 130 tokens | IDCT de stb_image (derivado de IJG) frente a `Mdec.cpp`: código de terceros común a ambos. Tablas de swizzle del GS (`hw_memory`, `hw_clut`, `keys`, `reference_gs_memory`) frente a `GSTables.cpp`: hechos del hardware. `GameDatabase`/`Counters`: listas de includes de 4–6 tokens |
| Comentarios | — | — | Solo el texto de la licencia MIT de AMD FidelityFX y frases triviales |
| Control: ps2-web-recomp `gs.cpp` (independiente) frente a PCSX2 | 0,648 % en `raw` | — | **Las mismas tablas.** Confirma que son hechos del hardware y no copia |

### 1.5 Similitud con paraLLEl-GS

- `raw`: 0,058 %, sin fragmentos no triviales.
- `norm`: 2 fragmentos no triviales, ambos el mismo `switch` de enum a texto.

### 1.6 Dependencias y licencias

| Componente | Revisión | Licencia | ¿Se enlaza? |
|---|---|---|---|
| IronGS (fork de CoreGS L2) | `737b4d8a…` sobre `7b9a763c` | Apache-2.0, con aviso MIT del linaje | Sí |
| stb_image, xxHash (vendorizados en CoreGS) | 2.30 / 0.8.3 | MIT o dominio público / BSD-2 | Sí |
| Diseño FSR1 (shader de escalado) | — | MIT (AMD) | Sí, como SPIR-V |
| ps2-web-recomp | `d8a0a452274447b8e1da984bba1a82f7716e3e8f` | MIT; `ipu/tables.hpp` BSD-2 (Play!) | Runtime en F2c+; en F2 solo las herramientas |
| Vulkan-Headers | `vulkan-sdk-1.4.363.0` = `6802bb47…` | Apache-2.0 OR MIT | Solo cabeceras |
| glslang | 16.7.0 (zip `33ac5264…`, `glslang.exe` `df70126a…`) | BSD/MIT/Apache; GPL-3 con excepción de Bison solo en la gramática | No (herramienta) |
| SDL3 | `release-3.4.22` = `4efb4a0d…` | Zlib | Planificado (F3+); no se ha traído |
| PCSX2 / paraLLEl-GS | — | GPL / LGPL | **No.** Solo se usaron como referencia de la auditoría, ya borrada |

**Veredicto F2.1: GO. No hay riesgo material.** Que no haya coincidencias **no es una garantía jurídica**, y sigue vigente la salvedad sobre la especificación Q-GSDX del autor original.

---

## 2. Revisiones exactas

| Elemento | Revisión |
|---|---|
| Repositorio principal (`main`) | `f10fc4612c6b729e4fb662b887a6063a0d91e7df`: revisión publicada y recuperada. Encima van los commits de documentación del cierre, también publicados (§5) |
| IronGS (submódulo) | `737b4d8a8568e5f78f57b3727488485572d21998`; base etiquetada `coregs-base-7b9a763c` |
| CoreGS upstream | `7b9a763c0cddd98ed425ca9c1de51481745834ff` (`moesuito/coregs`, remoto `upstream`) |
| ps2-web-recomp | `d8a0a452274447b8e1da984bba1a82f7716e3e8f`, comprobado con `rev-parse` en cada compilación |
| Vulkan-Headers | `6802bb4733b63ed5efd3adb308a6c885ef180ea1` |
| glslang | 16.7.0; SHA-256 del zip y del ejecutable fijados en `deps.lock.json` |
| Toolchain | clang 23.1.4, CMake 4.4.4, Ninja 1.13.2, Python 3.10.5, Git 2.47.1, MSVC 14.44.35207, Windows SDK 10.0.26100.0 (`toolchain.lock.json`; `bootstrap.py` OK) |

---

## 3. F2.3: estado de IronGS

Cambios respecto a CoreGS `7b9a763c`: un commit, 8 ficheros, +110/−18 líneas en el código de compilación y en `core2_upload.cpp`, más la documentación. **No hay ningún cambio de renderizado.** Ficheros modificados, marcados con «Modified by IronGS»:

1. **Cabeceras de Khronos.** `IRONGS_VULKAN_HEADERS_DIR` apunta a `deps/Vulkan-Headers/include`. No hace falta el Vulkan SDK.
2. **Carga dinámica.** Las bibliotecas ya resolvían Vulkan en tiempo de ejecución con `hw_gs_vulkan_loader`, y se mantiene así.
   - El nuevo `coregs_vulkan_loader` solo lo enlazan los fixtures y `coregs_replay`.
   - En Windows sin SDK, CMake genera `vulkan-1.lib` a partir de las 265 exportaciones del `vulkan-1.dll` del sistema (`llvm-readobj` + `llvm-dlltool`).
   - Si no hay biblioteca de enlace, los fixtures de GPU se omiten.
3. **ARM64.** El almacenamiento por columnas SSE2 de `core2_upload.cpp` solo se compila en x86. En las demás arquitecturas, o con `IRONGS_NO_SIMD`, se usa un equivalente escalar exacto byte a byte.
4. **Perfil GT4 opcional.** `IRONGS_BUILD_PROFILE_GT4` está activo cuando se compilan las pruebas, porque los fixtures heredados lo usan. Ningún host de juego lo enlaza. La API pública (`coregs::GameProfile`) ya era independiente del juego.
5. **Win32 fuera del núcleo.** `coregs_core` y `coregs_gpu` no dependen de Win32; `windows.h` solo aparece tras `#ifdef _WIN32`. La superficie Win32 (`hw_gs_backend.cpp`, host de ejemplo) se compila solo en WIN32. La plataforma de ventanas (SDL3) llega en la F3.
6. **Identidad.**
   - `IRONGS.md`: procedencia, cambios y compilación.
   - NOTICE: cabecera IronGS y aviso MIT de GT4Recomp/CoreGS; el NOTICE de CoreGS se conserva íntegro, como exige el §4(d) de Apache.
   - README: aviso inicial.

Verificación [V]:

| Prueba | Resultado | Log |
|---|---|---|
| Compilación Windows x64 (clang 23.1.4, Ninja, Release) | OK. Hay 289 avisos heredados (`getenv` obsoleto con el frontend GNU de clang, macros redefinidas en los tests); no se corrigen para no tocar el código | `logs/build_irongs-20261205-152335.log` |
| CTest completo, en serie | **208/208** en 222,7 s (RTX 4080 SUPER, driver 610.88, interlock) | `logs/build_irongs-20261205-153012.log` |
| CTest con `-j8` | 203/208. Fallan 5 fixtures de GPU por contención (VK_ERROR_DEVICE_LOST y falta de memoria de LLVM); los 5 pasan en serie | `logs/build_irongs-20261205-152335.log`, `…-152936.log` |
| Ruta escalar (`IRONGS_NO_SIMD`) | `core2_upload_swizzle` PASS (build aparte, ya borrado) | `logs/build_irongs-20261205-153019.log` |
| ARM64 (`--target=aarch64-pc-windows-msvc -fsyntax-only`) | 44/44 fuentes del núcleo, GPU y front end | sesión |
| Linux (WSL Ubuntu 24.04, clang 18.1.3, `-fsyntax-only`) | 44/44 | sesión |
| glslang 16.7.0 en lugar del pin 16.2.0 de CoreGS | Cambio intencionado. Se verifica con la misma suite (208/208), según lo previsto en F1 §6.2 | — |

Pendiente (no forma parte de la F2): compilación y enlace completos en Linux y ARM64, que requieren el cargador y glslang de esas plataformas (F8/F9); validación del interlock en RADV.

---

## 4. F2.4: estado de la recompilación PAL (SCES-50878, VER 1.00)

| Paso | Herramienta | Resultado [V] |
|---|---|---|
| Verificación de la ISO | `tools/disc.py verify --iso <ruta>` frente a `games/tekken4/iso.lock.json` | Tamaño 4 476 272 640, SHA-256 `826121dc…6e6a`, volumen `TEKKEN4`, `BOOT2 = cdrom0:\SCES_508.78;1`, `VER = 1.00`, `VMODE = PAL`, ELF en LBA 1112 con 1 966 528 B y SHA `30caf994…e5f4`. Tarda unos 8 s. La ISO se lee en su sitio, **sin copiarla** |
| Extracción mínima | `tools/disc.py extract-elf` | Solo `SCES_508.78`, en `cache/tekken4/` (ignorado), con el hash comprobado. **No se extraen DATA.BIN, DATA2.BIN, IOPRP ni IRX** |
| Configuración | `games/tekken4/recomp.json` y `entries.txt` (vacío) | Sin módulos SNR2. `windows.py list` no encuentra ventanas de código. Los 23 overlays DVP son microcódigo VU (vurecomp, a partir de programas grabados, en la F2c) |
| Herramientas | `tools/build_recomp.py` | eerecomp y vurecomp de ps2-web-recomp `d8a0a452` compilados con clang 23.1.4. Aviso de portabilidad en `vurecomp.cpp:660` (formato `%s` con `wchar_t` en Windows) heredado, sin corregir |
| Generación | `tools/gen_recomp.py --check-determinism` | eerecomp: 301 029 instrucciones (1175 KiB), **3 823 funciones**, 33 582 entradas, 0 semillas rechazadas, 75 unidades. 77 ficheros C++ (20 889 514 B) en `generated/tekken4` (ignorado). Árbol SHA-256 `2d11534453d4a18abe9453c461c4d7862eee4e13ce3b12b95cfb360ffb0bebae`: **IDÉNTICO** en una segunda traducción y en el clon de recuperación |
| Separación | — | El código propio está en `tools/` y `games/`. El generado, en `generated/`, nunca se versiona. `games/tekken4/generated.lock.json` solo guarda hashes |

- No se ha tocado la velocidad de simulación: no hay runtime ni pacer en la F2.
- No se ha intentado el primer arranque. El código generado no se compila todavía; eso es la F2c.

---

## 5. F2.2: repositorios y GitHub

| Repositorio | Local | Remoto previsto | Estado |
|---|---|---|---|
| Tekken4NativeRecomp | `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp`, `main`, 41 ficheros versionados | https://github.com/Isaaki87/Tekken4NativeRecomp (privado) | **Publicado**: `main` = `f10fc4612c6b729e4fb662b887a6063a0d91e7df` [V] |
| IronGS | `irongs/` (submódulo; historial completo de CoreGS + `737b4d8`; etiqueta `coregs-base-7b9a763c`) | https://github.com/Isaaki87/IronGS (privado) | **Publicado**: `main` = `737b4d8a8568e5f78f57b3727488485572d21998`, etiqueta `coregs-base-7b9a763c` = `7b9a763c…`, 16 commits [V] |

- **Exclusiones** (`.gitignore`): `*.iso`, `*.bin`, `*.img`, `*.elf`, `SCES_*`, `SLUS_*`, `*.url`, la carpeta de la ISO, `generated/`, `build*/`, `deps/`, `cache/`, `logs/`, estados, tarjetas, capturas, `.vkcache/` y ficheros de credenciales. `.gitattributes` fuerza LF.
- **Escaneo previo al commit** [V]:
  - `git ls-files` no contiene ISO, ELF, DATA, IRX, estados ni código generado.
  - Ningún fichero supera 500 KB.
  - No hay binarios: el único marcado era `entries.txt`, por estar vacío.
  - Búsqueda de tokens (`ghp_`, `github_pat_`, claves privadas, `password=`, `api_key`, correos): 0 resultados.
- **Autenticación.** Git Credential Manager abrió la sesión sin pedir nada; no hizo falta tu intervención. Antes de crear los repositorios, `ls-remote` pedía usuario porque GitHub contesta así a los repositorios que no existen. [V]
- **Publicación** [V]:
  - IronGS primero (`git push -u origin main` + la etiqueta base), con el historial completo de CoreGS, LICENSE, NOTICE (incluido el aviso MIT del linaje) e `IRONGS.md`.
  - Después el principal (`git push -u origin main`). Su `.gitmodules` apunta a `https://github.com/Isaaki87/IronGS.git` y el gitlink, a `737b4d8a…`.
- **Verificación de los commits remotos** con `git ls-remote` [V]:
  - Tekken4NativeRecomp: `HEAD` = `refs/heads/main` = `f10fc4612c6b729e4fb662b887a6063a0d91e7df`, igual que el local.
  - IronGS: `HEAD` = `refs/heads/main` = `737b4d8a8568e5f78f57b3727488485572d21998` y `refs/tags/coregs-base-7b9a763c` = `7b9a763c0cddd98ed425ca9c1de51481745834ff`, iguales que los locales.
- **Visibilidad** [V]: la API de GitHub sin autenticar devuelve 404 para los dos repositorios, así que no son públicos.
- **Escaneo de lo publicado (historial completo)** [V]:
  - Principal: 3 commits y 63 objetos. IronGS: 16 commits y 576 objetos.
  - En ninguna ruta de ningún commit hay `.iso`, `.bin`, `.elf`, `.irx`, `.img`, estados, `.ps2`, capturas, `.7z`, `.chd`, `.cso`, `.url`, `.pem`, `.key`, `.env`, `SCES_*`, `SLUS_*`, `DATA*.BIN` ni `credential*`.
  - Contenido de todos los commits: no hay tokens de GitHub (`ghp_…`, `gho_…`, `github_pat_`), claves privadas, claves AWS ni el correo del usuario. La única coincidencia es la línea de este informe que enumera los patrones buscados (falso positivo).
  - Ningún objeto del principal supera 500 KB.
  - Los commits llevan la identidad Git global configurada en el equipo (nombre `Isaaki87`); el repositorio es privado.
---

## 6. F2.5: scripts, recuperación y pruebas

Todos los scripts usan `tools/t4lib.py`. Cada ejecución escribe `logs/<herramienta>-<fecha>.log` con la línea de órdenes, la plataforma, la revisión del repositorio y toda la salida de los subprocesos.

| Script | Función |
|---|---|
| `bootstrap.py` | Compara la toolchain con `toolchain.lock.json`. No instala nada |
| `fetch_deps.py` | Fuentes git en el commit exacto (`fetch --depth 1` + `rev-parse`) y archivos con SHA-256 verificado |
| `disc.py` | `verify` / `extract-elf` (§4) |
| `build_irongs.py` | Configura, compila y ejecuta CTest de IronGS. `--scalar`, `--target`, `--ctest-args` |
| `build_recomp.py` | eerecomp y vurecomp |
| `gen_recomp.py` | Traducción, comprobación de determinismo y comparación con el lock |
| `clean.py` | Borra solo `build/` y `generated/` (opcionalmente `cache/`, `deps/` y `logs/`); nunca la ISO, `docs/`, `games/` ni `irongs/` |
| `recovery_test.py` | Clon con submódulos en un directorio temporal limpio, revisiones exactas, bootstrap, dependencias, ISO **por ruta**, IronGS + CTest, recompilador, regeneración comparada con el lock, SPIR-V comparado con el checkout, búsqueda de rutas de esta máquina en lo versionado, medición de disco y borrado |

Ejecuciones de `recovery_test.py` [V]:

| # | Origen | Resultado | Detalle |
|---|---|---|---|
| 1 | Clon local del repositorio. La URL del submódulo se sustituye con `url.insteadOf`, porque GitHub aún no existe | **OK** (1 min 39 s) | Revisiones OK (`5f15b53`, `737b4d8`). Bootstrap OK. Dependencias re-descargadas y verificadas. ISO verificada por ruta. IronGS con 134/134 pruebas de CPU (`--quick-tests`). Recompilador OK. Árbol generado **MATCH** + **IDENTICAL**. 0 referencias a la ruta original. Disco del clon: 203 MB. Directorio borrado (comprobado). `logs/recovery_test-20261205-153905.log` |
| 2 | Igual, con la comparación de SPIR-V añadida (`e2d212f`) | **OK** (1 min 40 s) | Revisiones OK (`e2d212f`, `737b4d8`). 134/134 pruebas de CPU. Árbol generado MATCH + IDENTICAL. **SPIR-V de IronGS idéntico** al del checkout (38 módulos, `a45610fa…`). 0 referencias a la ruta original. 203 MB; directorio borrado. `logs/recovery_test-20261205-154130.log` |
| 3 | **GitHub** (`https://github.com/Isaaki87/Tekken4NativeRecomp.git`), directorio limpio `%TEMP%\t4-recovery-20261205-154758`, **sin `insteadOf` ni sustituciones locales** | **OK** (4 min 0 s) | Ver §6.1. `logs/recovery_test-20261205-154758.log` |

- Los binarios de eerecomp y vurecomp no son idénticos bit a bit entre directorios (rutas incrustadas). Por eso se compara la salida regenerable: árbol generado y SPIR-V (`DECISIONES_TECNICAS.md` D-F2-8).
### 6.1 Recuperación desde GitHub (cierre definitivo) [V]

| Comprobación | Resultado |
|---|---|
| Clon `--recurse-submodules` desde GitHub | Principal `f10fc461…` (OK) e IronGS `737b4d8a…` (OK), clonado de `Isaaki87/IronGS` |
| Toolchain (`bootstrap.py`) | OK (windows-x86_64) |
| Dependencias (`fetch_deps.py`) | ps2-web-recomp y Vulkan-Headers en el commit exacto; glslang con SHA-256 verificado. OK |
| ISO por ruta, sin copiarla | `verify` OK (tamaño, SHA-256, SYSTEM.CNF, ELF). `extract-elf`: solo el ELF |
| **IronGS: 208 pruebas en serie** | **100 % (208/208)** en 179,06 s, RTX 4080 SUPER |
| Recompilador | eerecomp y vurecomp compilados desde `d8a0a452` |
| **77 ficheros generados** | `generated/tekken4`: 77 ficheros, 20 889 514 B, árbol `2d11534453d4a18abe9453c461c4d7862eee4e13ce3b12b95cfb360ffb0bebae`. **MATCH** con `games/tekken4/generated.lock.json` e **IDENTICAL** en una segunda traducción. El hash de árbol encadena la ruta y el SHA-256 de cada fichero, así que los 77 son idénticos uno a uno |
| **38 módulos SPIR-V** | Clon `a45610fa0195cbf8a9c75405d590fcb17ad2fa180c0f77df2f595034e77f4dfb` (38) = checkout original `a45610fa…` (38): **IDENTICAL** (nombre y SHA-256 de cada `.spv`) |
| Dependencias locales irreemplazables | 0 referencias a la ruta del checkout original en `tools/`, `games/`, `irongs/` y los locks |
| Disco del clon | 204 031 652 B: deps 133,8 MB, build 40,6 MB, generado 20,9 MB, irongs 4,0 MB, `.git` 1,4 MB |
| Limpieza | Directorio borrado; comprobado que ya no existe |

- **Hashes de fotogramas:** pendientes. No hay arranque hasta la F2c, según el mandato.

---

## 7. Almacenamiento

| Medición | Valor |
|---|---|
| Proyecto antes de la F2 | 4 476 342 811 B (ISO y documentación) |
| Proyecto después de la F2 | 4 680 836 778 B (+204 493 967 B ≈ 195 MiB) |
| Desglose | `deps/` 133,8 MB · `build/` 40,6 MB · `generated/` 20,9 MB · `irongs/` 5,2 MB · `cache/` 2,0 MB · `logs/` 1,0 MB · `audit/` 0,7 MB · `.git` 0,2 MB |
| Temporales | `_auditoria_f2_tmp` (61,3 MB) **borrado**. Build escalar (`build/irongs-scalar`) borrado. Clones de recuperación borrados automáticamente |
| Tras el cierre definitivo | 4 681 897 587 B (+205 MB sobre la línea base). El clon de recuperación de GitHub (204 MB) se borró automáticamente. Se borraron los temporales del scratchpad de la sesión. `build/` y `generated/` se conservan como estado de trabajo regenerable |
| Libre en C: | 323,95 GB |
| Presupuesto | < 15 GB, revisión a 20 GB, previsión de unos 6 GB: **muy por debajo** |

`clean.py` libera 61,5 MB (`build/` + `generated/`), y 197 MB si se le añaden `deps/` y `cache/`. Todo eso se regenera.

---

## 8. Bloqueos y riesgos

| # | Tipo | Descripción | Mitigación |
|---|---|---|---|
| B1 | ~~Bloqueo~~ **Resuelto** | No existían los repositorios privados de GitHub | Creados por el usuario. Publicados y recuperados desde GitHub (§5, §6.1) |
| R1 | Jurídico | Salvedad de sala limpia de CoreGS: el autor original tenía a la vista una especificación derivada de PCSX2 | Auditoría automatizada sin riesgo material. Regla de sala limpia en IronGS. PCSX2 queda solo como oráculo de imágenes |
| R2 | Jurídico | No hay garantía jurídica de la relicencia MIT→Apache (`4b11f0a7`) | El aviso MIT del linaje se conserva. El código coincidente sigue cubierto por la versión MIT |
| R3 | Técnico | CTest en paralelo inestable en GPU | Serie por defecto (D-F2-7) |
| R4 | Técnico | Linux y ARM64 solo verificados a nivel de sintaxis | Compilación completa en F8/F9 |
| R5 | Técnico | `vurecomp` con un aviso de formato `wchar_t` en Windows | Revisar en la F2c, cuando se use; posible fork mínimo de ps2-web-recomp |
| R6 | Datos | Revisión de la ISO no contrastada con Redump; «v1.00» frente a «v2.00» | Heredado de F0. Se reintenta cuando Redump responda |

---

## 9. Veredicto GO/NO-GO para la F3

**GO.** La F2 queda cerrada:

- Procedencia sin riesgo material (§1). Que no haya coincidencias no es una garantía jurídica, y la salvedad de sala limpia de CoreGS sigue vigente.
- IronGS publicado con su historial, licencias y atribuciones; 208/208 pruebas.
- Tekken4NativeRecomp publicado con IronGS como submódulo remoto fijado.
- Recompilación PAL determinista.
- **Recuperación total desde GitHub** en un directorio limpio, solo con la ISO por ruta: 77 ficheros generados y 38 SPIR-V idénticos.
- Sin datos protegidos ni credenciales en lo publicado.
- Almacenamiento: +205 MB.

No se ha modificado el renderizador en el cierre, no se ha iniciado la F3 y el proyecto original está intacto.
