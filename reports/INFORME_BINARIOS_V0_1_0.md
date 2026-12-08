# Informe técnico — Binarios de la v0.1.0 «First Strike»

Fecha: 2026-12-08. Autor: Claude 1. Etiqueta de referencia: `v0.1.0` → `348c1a8` (IronGS `3cd71b5`).

## 1. Resumen

| Paquete | Estado |
|---|---|
| **PRIVATE** (listo para jugar) | **Generado y verificado.** `build/package/Tekken4NativeRecomp-v0.1.0-win64-PRIVATE.zip` |
| **win64** (binario público para la Release, D-P5) | **Generado y verificado.** `build/package/Tekken4NativeRecomp-v0.1.0-win64.zip` + `.sha256` (§7) |
| **Código fuente** | **Generado y verificado.** `build/package/Tekken4NativeRecomp-v0.1.0-source.zip` + `.sha256` (§5) |
| **PUBLIC** (GitHub Release) | **No generado.** Requiere desarrollo adicional importante; se informa antes de proceder, como pediste (§4) |

No se ha publicado nada. No se han hecho campañas, optimizaciones ni `recovery_test`.

## 2. Paquete PRIVATE

**Ruta:** `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-win64-PRIVATE.zip`
**Tamaño:** 7 732 466 B. **SHA-256:** `f721f8eb6f425221a7825b4850c973e1c093d5d60366ffeac62c393e2e7edd1f`.
La carpeta descomprimida está al lado, en `build/package/Tekken4NativeRecomp-v0.1.0-win64-PRIVATE/`, y el ZIP pasa la comprobación de integridad (`testzip`).

**Es solo para tus equipos: el motor contiene código traducido del juego. No lo distribuyas.**

### Contenido (17 archivos)

| Archivo | Tamaño (B) | SHA-256 (prefijo) | Origen |
|---|---|---|---|
| `Tekken4Launcher.exe` | 188 416 | `d17b08f1` | Recompilado desde la fuente de la etiqueta; autoprueba con ISO: PASS |
| `engine/t4native.exe` | 19 710 976 | `63ed0b61` | Recompilado desde la fuente de la etiqueta (§3) |
| `engine/msvcp140.dll` | 557 728 | `0f885b50` | Runtime de Visual C++ (VS 2022, redist 14.44, archivos 14.44.35211) |
| `engine/msvcp140_atomic_wait.dll` | 50 304 | `640b2aef` | Ídem |
| `engine/vcruntime140.dll` | 124 544 | `d5e4d9a3` | Ídem |
| `engine/vcruntime140_1.dll` | 49 792 | `1f2d41c4` | Ídem |
| `LEEME.txt` / `README.txt` | 4 778 / 4 465 | `5effdc16` / `101266b1` | `kits/v010` de la etiqueta: uso, modos, controles, datos y limitaciones |
| `licencias/` (8 archivos) | — | — | Apache-2.0 del proyecto, NOTICE, IronGS LICENSE y NOTICE, ps2-web-recomp MIT, aviso BSD-2 de las tablas IPU (Play!), SDL3 Zlib y el aviso del runtime de Microsoft |
| `manifest.json` | — | — | Tamaño y SHA-256 de cada archivo; revisión `4a9c064` |

El paquete no incluye ISO, ELF, recursos del juego, tarjetas de memoria, estados ni capturas. El empaquetador rechaza esos tipos de archivo y vuelve a comprobar la lista dentro del ZIP.

### Dependencias

- **Motor:** importa `MSVCP140`, `MSVCP140_ATOMIC_WAIT` y `VCRUNTIME140`, además de DLL del sistema Windows. Hasta ahora el paquete daba por hecho que el equipo tenía instalado el *VC++ Redistributable*. Ahora esas DLL van junto al motor, sin modificar (*Distributable Code* de la licencia de Visual Studio). La versión 14.44.35211 es igual o posterior a la del toolset con el que se compiló (14.44.35207). Lo he comprobado en ejecución: el proceso carga las cuatro DLL desde `engine\`, no desde System32.
- **SDL3:** va enlazado estáticamente.
- **Vulkan:** el motor usa el `vulkan-1.dll` del controlador de la GPU, que no se distribuye.
- **Launcher:** solo necesita `mscoree.dll`, es decir, .NET Framework 4.8, que viene con Windows 10 y 11.

### Configuración

La configuración por defecto la crea el launcher en el primer arranque, en `%LOCALAPPDATA%\Tekken4NativeRecomp` (o en `user\` si existe `portable.txt`):
- 60 Hz progresivo, 4:3 y perfil `auto`;
- Compás con 4 o más núcleos físicos, secuencial con menos;
- memorias de Núcleo activas;
- tarjeta `cards\Card1.ps2` con 5 copias automáticas.

Es la configuración certificada. No se añade un archivo de configuración aparte, porque el launcher no lo necesita.

### Uso (3 pasos)

1. Descomprime el ZIP.
2. Abre `Tekken4Launcher.exe` y en «Elegir ISO…» selecciona tu imagen PAL SCES-50878.
3. Pulsa **JUGAR**.

## 3. Correspondencia con la etiqueta y verificación

- **Fuente:** entre `ce1985f` (la corrección 16:9) y `v0.1.0` solo cambian documentación, `kits/v010/*.txt` y `tools/make_package.py`. Ningún archivo del motor, IronGS, los parches, la configuración del juego ni el launcher. El submódulo está en `3cd71b5` y el árbol de trabajo estaba limpio.
- **Motor:** recompilado a partir de esa fuente (`build/v010/bin`). Frente al motor certificado anterior (`346d398b…`) solo cambian **2 bytes**, en el desplazamiento 0x80, que es el `TimeDateStamp` de la cabecera COFF (la fecha de enlazado). El código y los datos son idénticos byte a byte.
- **Launcher:** recompilado desde la fuente de la etiqueta. La autoprueba con la ISO real da PASS (ini, idioma, teclas, mandos, 50 Hz y 16:9, persistencia).
- **Funcionamiento básico del motor del paquete** (una sola ejecución, `engine\t4native.exe` del paquete, referencia `mode_480p`, 2 400 imágenes): simulación **MATCH** exacta (EE 11 955 776 316 ciclos, 0 fallos, 0 fallos de traducción) y cuadrícula de color con diferencia máxima **0** en 24/24 imágenes.
- El flujo launcher → `engine\t4native.exe` dentro de un paquete se probó de extremo a extremo en F8. El launcher es el mismo código, así que no lo he repetido.
- Los datos temporales de la prueba (`build/diag/v010_pkg_smoke`) se han borrado.

### Cambio en `tools/make_package.py` (posterior a la etiqueta; commit local, sin subir)

- Nombre del paquete: `…-win64-PRIVATE` (antes `PRIVADO`). Se puede cambiar con `--suffix`.
- `--crt DIR`: copia junto al motor las DLL del runtime de Visual C++ y añade `licencias/Microsoft-VC-Runtime-NOTICE.txt`.

No afecta al contenido de juego ni al motor.

El paquete anterior `Tekken4NativeRecomp-v0.1.0-win64-PRIVADO.zip` (`82898e64…`) sigue en `build/package/`. Este lo sustituye: es igual pero añade el runtime de VC++ y el aviso del parón de 0,5 s. Puedes borrarlo cuando quieras; yo no lo he borrado.

## 4. Paquete PUBLIC: evaluación antes de desarrollar

**Qué podría contener sin problemas legales:**
- el launcher precompilado, que es código propio Apache-2.0 sin nada del juego (el icono se dibuja con formas geométricas);
- el código fuente de la etiqueta (principal + IronGS);
- las herramientas existentes.

Nada de eso contiene código traducido ni recursos protegidos.

**Por qué no es un simple empaquetado.** Para que el usuario genere el motor hace falta compilarlo en su equipo con la cadena certificada:
- clang **23.1.4 exacto**;
- Visual Studio 2022 Build Tools con MSVC 14.44 y Windows SDK 10.0.26100 (varios GB, instalación con administrador);
- CMake, Ninja, Python 3.10 o superior y Git.

Con las herramientas actuales, eso son 6 instalaciones manuales y 12 órdenes. Además:
- Los ZIP de «Source code» de GitHub **no incluyen el submódulo IronGS**, así que el paquete debe llevar su propia copia de la fuente.
- La compilación completa en un equipo limpio **nunca se ha verificado**; el único medio es `recovery_test` o una máquina o VM limpia, y ambos requieren tu autorización.

**Opciones:**

| Opción | Contenido | Pasos del usuario | Desarrollo | Riesgo |
|---|---|---|---|---|
| **A. Mínima** | Launcher precompilado + fuente de la etiqueta (con IronGS) + un único script `INSTALAR.cmd`: comprueba herramientas (`bootstrap.py`), pide la ISO, ejecuta los 11 pasos y deja la carpeta lista para jugar con el runtime de VC++ | Instalar 6 herramientas a mano (guiado por el script) + 1 doble clic + elegir ISO | Moderado: script nuevo, mensajes y empaquetador PUBLIC | Medio: sin verificar en un equipo limpio hasta que autorices esa prueba |
| **B. Completa** | Lo de A + aprovisionamiento automático de la cadena: LLVM 23.1.4, CMake, Ninja y Python portátiles, VS Build Tools silencioso con componentes fijados, y un botón «Preparar motor» en el launcher (con progreso y errores en 5 idiomas) | 1 doble clic + elegir ISO (+ aceptar la instalación de VS Build Tools) | **Importante:** launcher (C#), descargas e instaladores, fijación de MSVC 14.44, textos en 5 idiomas, prueba en VM limpia | Alto: instalar software de terceros en el equipo del usuario, varios GB, compilación de varios minutos sin medir |

**Recomendación:** A ahora y B para la v0.1.1, verificando A en una VM limpia cuando lo autorices. **Necesito tu decisión antes de desarrollar cualquiera de las dos.**

## 5. Paquete de código fuente (actualización 2026-12-08)

Sigue el modelo de `TekkenTagNativeRecomp-v0.2.0-source.zip`:
- archivos en la raíz del ZIP, sin carpeta prefijo;
- un README propio del archivo;
- un manifiesto con el SHA-256 de cada archivo;
- rutas personales sustituidas por `%USERPROFILE%`;
- un `.sha256` aparte con el formato `hash  nombre`.

**Diferencia con el modelo:** el `.sha256` termina en LF y no en CRLF. Con CRLF, `sha256sum -c` (Git Bash) no encuentra el archivo; con LF funcionan tanto `sha256sum -c` como `Get-FileHash`.

| Archivo | Tamaño | SHA-256 |
|---|---|---|
| `Tekken4NativeRecomp-v0.1.0-source.zip` | 1 696 489 B | `39451a72538997eb2a5560fdf8563dc5779f10d99ced3dca59ac751627000bf6` |
| `Tekken4NativeRecomp-v0.1.0-source.zip.sha256` | 104 B | — |

**Contenido (332 entradas):**
- Los 144 archivos de la etiqueta `v0.1.0` (`348c1a8`).
- Los 186 de IronGS en su revisión fijada (`irongs/`, `3cd71b5` = IronGS `v0.1.0`).
- `SOURCE_ARCHIVE.md`: qué contiene, qué excluye y cómo compilar.
- `SOURCE_MANIFEST.json`: revisiones, dependencias fijadas, exclusiones, archivos saneados y SHA-256 de los 330 archivos de código.

Por áreas, incluye:
- motor y anfitrión (`native/`), launcher (`launcher/`), herramientas y scripts de compilación (`tools/`);
- los 18 parches fijados de ps2-web-recomp (`patches/`), `deps.lock.json` y `toolchain.lock.json`;
- configuración y hashes de referencia (`games/tekken4/`, sin datos del juego) y textos de paquete (`kits/`);
- `README.md`, `CHANGELOG.md`, `docs/` (incluido `BUILDING.md`), `reports/` y `audit/`;
- CI, `LICENSE`, `NOTICE` y la licencia y el NOTICE de IronGS.

Las dependencias de terceros no van incluidas, igual que en la etiqueta: `fetch_deps.py` las descarga con el commit y el SHA-256 fijados (ps2-web-recomp, Vulkan-Headers, SDL3, glslang).

**Excluido:** ISO, ELF y archivos del juego, código generado (`generated/`), programas VU, cachés, `build*/`, `deps/`, `logs/`, binarios del motor y del launcher, paquetes privados, secretos.

**Cambios respecto a la etiqueta:** ninguno en el código. En 8 archivos de documentación y registro:
- las rutas `C:\Users\<usuario>` pasan a `%USERPROFILE%`;
- el nombre de pila de la receta de commits pasa a `<owner>`.

Los 8 archivos son `audit/f2/auditoria_f2.log`, `docs/ESTADO_PROYECTO.md`, `docs/RELEVO.md` y cinco informes de `reports/`; la lista está en el manifiesto. El nombre de usuario de GitHub se mantiene en las URL del repositorio, porque es necesario para clonar.

**Verificación:**
- `testzip`: sin errores.
- 330/330 archivos coinciden con el SHA-256 del manifiesto; 144 + 186 = 330 coincide con `git ls-tree` de la etiqueta y del submódulo.
- Están presentes los archivos clave (`README.md`, `CHANGELOG.md`, `LICENSE`, `NOTICE`, `docs/BUILDING.md`, los dos lock, `launcher/Core.cs`, `irongs/LICENSE` y `NOTICE`, `.gitmodules`, CI).
- Comprobaciones automáticas, todas sin resultados: extensiones y rutas protegidas, firmas de código traducido (`kUnits`, `entries_NNNN`), patrones de secretos, y el nombre o el correo del propietario fuera de las URL.
- `sha256sum -c`: OK. `Get-FileHash` da el mismo hash.

No he recompilado nada, no he desarrollado un instalador y no he ejecutado `recovery_test` ni ninguna campaña.

**Nota sobre lo que se ha generado.** El generador es un script temporal de la sesión, no está en el repositorio:
- lee la etiqueta con `git archive` y no el árbol de trabajo;
- las fechas internas del ZIP son las del commit de la etiqueta.

## 7. Binario público de la Release (actualización 2026-12-08, D-P5)

**Decisión.** Tras la auditoría comparativa con Tekken Tag (`reports/INFORME_COMPARATIVO_DISTRIBUCION_TAG_T4.md`), decidiste aplicar a los dos proyectos el mismo criterio: publicar el motor precompilado con un `PROVENANCE.md`. D-P5 queda registrada como resuelta en `docs/DECISIONES_TECNICAS.md`.

| Archivo | Tamaño | SHA-256 |
|---|---|---|
| `Tekken4NativeRecomp-v0.1.0-win64.zip` | 7 735 549 B | `6b20b39b44b4bbe465c7f82e40a61a59f0698c3fecbd5d8a72d438766a174676` |
| `Tekken4NativeRecomp-v0.1.0-win64.zip.sha256` | 103 B | — |
| `RELEASE_NOTES_v0.1.0.md` | — | Texto para la Release (EN/ES), con los SHA-256 de los dos ZIP |

**Contenido (19 entradas en la carpeta `Tekken4NativeRecomp-v0.1.0-win64/`):**
- `Tekken4Launcher.exe` y `engine/t4native.exe`, **idénticos byte a byte** a los del paquete PRIVATE ya probado (`d17b08f1…`, `63ed0b61…`).
- Las 4 DLL del runtime de VC++.
- `PROVENANCE.md`, nuevo y redactado sobre el modelo de Tekken Tag. Declara:
  - el contenido del motor: código EE traducido (75 unidades), microprogramas VU1, ps2-web-recomp con los 18 parches, IronGS y SDL3;
  - que el código del juego no tiene licencia libre y que no se han obtenido derechos;
  - que no contiene datos ni recursos;
  - que no tiene GPL;
  - la cadena de compilación;
  - los hashes del runtime y del launcher;
  - las fuentes y su reproducibilidad (solo verificada en el árbol de desarrollo);
  - las cuestiones abiertas.
- `README.txt` y `LEEME.txt` (`kits/v010pub`): los de la v0.1.0 con la cabecera pública en lugar de «paquete privado, no distribuir».
- `licencias/`: los 9 archivos del paquete PRIVATE más `Vulkan-Headers-LICENSE.md`, añadido en los dos modos.
- `manifest.json` con `private: false`, `source_tag: v0.1.0`, la revisión, `vc_runtime` y el SHA-256 de cada archivo.

**Verificación:**
- `testzip` sin errores.
- `sha256sum -c` da OK.
- No hay archivos prohibidos: el empaquetador los rechaza y vuelve a comprobar la lista dentro del ZIP.
- Los binarios son idénticos a los del paquete PRIVATE, que pasó la referencia `mode_480p` (MATCH, diferencia 0) y cargó el runtime desde `engine\`. No lo he repetido, porque los bytes son los mismos.

**Cambios en el repositorio (commits locales, sin subir):**
- `tools/make_package.py`: `--public` (sin sufijo, exige `--crt`, incluye `PROVENANCE.md` y escribe `.sha256`) y `--tag`.
- `kits/v010pub/`.
- `README.md`, `CHANGELOG.md` y `docs/BUILDING.md`: ofrecen las dos vías, el paquete precompilado o compilar desde las fuentes. El aviso legal ya no dice «no se distribuye código del juego»: dice que el motor precompilado lo contiene, sin licencia libre.
- `docs/DECISIONES_TECNICAS.md` (D-P5) y `docs/RELEVO.md`.

La etiqueta `v0.1.0` no cambia. El ZIP de fuentes es de la etiqueta y su README todavía dice «Source-only release». Las notas de la Release lo aclaran; si prefieres que el ZIP de fuentes refleje el nuevo README, habría que regenerarlo desde `main`, no desde la etiqueta.

**Pendiente de ti:**
1. Subir los commits locales (`main`), cuando lo autorices.
2. Hacer públicos los dos repositorios (principal e IronGS).
3. Crear la Release `v0.1.0` con los dos ZIP, sus `.sha256` y el texto de `RELEASE_NOTES_v0.1.0.md`.

No he publicado nada.

## 6. Rutas entregadas

- win64 (público): `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-win64.zip`
- SHA-256 del win64: `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-win64.zip.sha256`
- Notas de la Release: `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\RELEASE_NOTES_v0.1.0.md`

- PRIVATE (ZIP): `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-win64-PRIVATE.zip`
- PRIVATE (carpeta): `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-win64-PRIVATE\`
- Código fuente: `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-source.zip`
- SHA-256 del código fuente: `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-source.zip.sha256`
- PUBLIC: no generado (§4).
- Este informe: `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\reports\INFORME_BINARIOS_V0_1_0.md`
