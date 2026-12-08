# Informe técnico — Binarios de la v0.1.0 «First Strike»

Fecha: 2026-12-08. Autor: Claude 1. Etiqueta de referencia: `v0.1.0` → `348c1a8` (IronGS `3cd71b5`).

## 1. Resumen

| Paquete | Estado |
|---|---|
| **PRIVATE** (listo para jugar) | **Generado y verificado.** `build/package/Tekken4NativeRecomp-v0.1.0-win64-PRIVATE.zip` |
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

## 5. Rutas entregadas

- PRIVATE (ZIP): `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-win64-PRIVATE.zip`
- PRIVATE (carpeta): `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-win64-PRIVATE\`
- PUBLIC: no generado (§4).
- Este informe: `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\reports\INFORME_BINARIOS_V0_1_0.md`
