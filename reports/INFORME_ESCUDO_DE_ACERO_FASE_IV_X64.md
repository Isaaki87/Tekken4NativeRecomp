# Escudo de Acero, fase IV: launcher de Tekken 4 en x64 explícito

- **Fecha:** 2026-12-10.
- **Autorización:** migración del launcher a `/platform:x64`.
- **Motivo:** coherencia con el motor, que solo existe en x64, y con Tekken Tag Native Recomp.
- **No es una medida antivirus.**

## 0. Veredicto

**GO técnico** para el launcher x64 `5a798c35be6ce5650f31e4ba5232c0997c8ad705fd47b9b6112c4bf5ca477cd5`.

| Criterio | Resultado |
|---|---|
| Compatibilidad | Sin incompatibilidades. Compila sin avisos bajo `/warnaserror+` y sin tocar el código C#. WPF, P/Invoke, `STARTUPINFOEX`, el contrato de RecompLauncher, la interfaz y la sonda de mandos funcionan. |
| Seguridad | Se mantienen todas las protecciones: handles no heredados, motor solo desde `engine\`, catálogo SHA-256 con bloqueo, Explorer por ruta absoluta. |
| Reproducibilidad | Bit a bit: segunda compilación en la misma carpeta y compilación desde un directorio independiente con espacios en la ruta. |
| Motor certificado | `63ed0b61…` intacto. |

Es un GO de laboratorio. Faltan las pruebas físicas y en otros equipos de §8; no implica publicación.

## 1. Cambio aplicado

Un único cambio, en `tools/build_launcher.py:61`:

```diff
-    common = ['/nologo', '/target:winexe', '/platform:anycpu', ...
+    common = ['/nologo', '/target:winexe', '/platform:x64', ...
```

- El código C# no cambia; no apareció ninguna incompatibilidad.
- El compilador no cambia: Roslyn `4.14.0-3.26424.7 (a528c90a)` de VS 2022 Build Tools, con ensamblados de referencia .NET Framework 4.8.
- Siguen activos `/deterministic+ /pathmap /langversion:5 /highentropyva+ /warnaserror+`, el recurso `engine-catalog.json` y el resto de indicadores (§2 del informe de arquitectura).
- El respaldo sin Roslyn (csc de Framework 4) hereda el mismo `/platform:x64`.

Invocación:

```
python tools/build_launcher.py --out build/escudo-x64/launcher --engine build/v010/bin/t4native.exe
  --crt "C:/Program Files (x86)/Microsoft Visual Studio/2022/BuildTools/VC/Redist/MSVC/14.44.35112/x64/Microsoft.VC143.CRT"
  --verify-reproducible --self-test "<ISO>"
```

Log completo: `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\escudo-x64\build.log` (0 avisos).

## 2. Artefactos

| Artefacto | Ruta absoluta | Tamaño | SHA-256 |
|---|---|---|---|
| **Launcher x64 (nuevo)** | `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\escudo-x64\launcher\Tekken4Launcher.exe` | 195 072 B | `5a798c35be6ce5650f31e4ba5232c0997c8ad705fd47b9b6112c4bf5ca477cd5` |
| Catálogo incrustado (archivo) | `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\escudo-x64\launcher\engine-catalog.json` | — | `079bf0170ce4c052c074622f8ef357d551603082c35279d3206545647898b608` |
| **Paquete privado x64** | `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-win64-RECOMPLAUNCHER-X64.zip` | 7 735 803 B | `dc11c41d308def4d410292f6b38cb492eaf4f538e9393895070b510b289d4dd6` |
| Carpeta del paquete | `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-win64-RECOMPLAUNCHER-X64\` | — | — |
| Referencia AnyCPU (conservada) | `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\escudo\launcher\Tekken4Launcher.exe` | 195 584 B | `bbc25750ce22089cba179f821c101c90549390744206e9f8bee8b948b9353ea9` |
| Paquete INTEGRIDAD (conservado) | `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-win64-RECOMPLAUNCHER-INTEGRIDAD.zip` | 7 736 162 B | `712fb57ccd3debadf895386461ecd7083d137dc93e8974087ec6b7a0d5af6981` |

Contenido del motor en el paquete x64 (idéntico al de INTEGRIDAD):

| Archivo | Tamaño | SHA-256 |
|---|---|---|
| `engine/t4native.exe` | 19 710 976 | `63ed0b61a4e6e52aa2ebbf12ff060dd694a0370563afc166b2ce53b2fc9a8bdb` (certificado, igual a `build/v010/bin/t4native.exe`) |
| `engine/msvcp140.dll` | 557 728 | `0f885b509a685d2bbfa652fed26b5fb31d88fbdab0a978c641d1c7b8aa460aa9` |
| `engine/msvcp140_atomic_wait.dll` | 50 304 | `640b2aefced484d0368eea5bdd06addd0658a3a70a49256e560d6923b404a479` |
| `engine/vcruntime140.dll` | 124 544 | `d5e4d9a3e835fa679450145d6a7d94e36573a509317111904d9b3712c30d9066` |
| `engine/vcruntime140_1.dll` | 49 792 | `1f2d41c4aa5db0bc33ebf7b66d72943a817d7ce6cbe880502a9403823633093f` |

No se ha sobrescrito ningún paquete anterior: `RECOMPLAUNCHER-X64` es un nombre nuevo.

## 3. Cabecera PE y CLR

Lectura directa con el mismo analizador que en el informe de arquitectura.

| Campo | x64 `5a798c35` | AnyCPU `bbc25750` |
|---|---|---|
| Machine | **AMD64 (0x8664)** | I386 (0x14c) |
| Optional header | **PE32+ (0x20b)** | PE32 (0x10b) |
| Characteristics | 0x22 EXECUTABLE_IMAGE, LARGE_ADDRESS_AWARE | 0x22 |
| DllCharacteristics | 0x8560 HIGH_ENTROPY_VA, DYNAMIC_BASE, NX_COMPAT, NO_SEH, TS_AWARE | 0x8560 |
| ImageBase | 0x140000000 | 0x28000 |
| Secciones | .text .rsrc | .text .rsrc .reloc |
| Importaciones nativas | ninguna (sin stub `mscoree`) | mscoree.dll |
| CLR | 2.5, metadatos v4.0.30319, **Flags 0x1 ILONLY** | igual |

**Comprobado:** PE32+, Machine AMD64 e ILONLY. Es la misma forma que el launcher de Tekken Tag v0.2.1, que además no tiene HIGH_ENTROPY_VA.

**En ejecución** (`IsWow64Process2`): process machine 0x0 (nativo), máquina 0x8664. Carga `Framework64\v4.0.30319\clr.dll` y `Framework64\v4.0.30319\WPF\wpfgfx_v0400.dll`, igual que AnyCPU en esta máquina.

## 4. Resultados de validación

| # | Prueba | Resultado |
|---|---|---|
| V1 | Cabecera PE32+, AMD64, ILONLY | **PASS** (§3) |
| V2 | Autotest con la ISO | **PASS 29/29**: catálogo (6 pruebas nuevas), preparación con SHA-256 completo en 3 711 ms, recuperación sin hash completo en 19 ms |
| V3 | Reproducibilidad, misma carpeta (`--verify-reproducible`) | **PASS**: «a second build gives the same sha256» |
| V4 | Reproducibilidad desde un directorio independiente (copia de `launcher/` y `tools/` en `…\scratchpad\repro2\Otro dir`, con espacio y otra `/pathmap`) | **PASS**: `5a798c35…` idéntico; `engine-catalog.json` idéntico byte a byte |
| V5 | Arnés de herencia de handles (evento heredable abierto en el padre, `NativeSpawn.Start` del launcher, hijo que intenta usarlo) | **PASS**. x64: exit 0, no heredado, con log y sin log. Referencia `bbc25750`: exit 0. Control v0.1.0 `d17b08f1`: exit 10, **heredado**, el defecto original sigue detectándose. El arnés es x64. |
| V6 / I1 | `--prepare --game=<ISO>` | **PASS**: código 0, «Disc ready» y luego «Already built» |
| V7 / I2 | `--game=<ISO>`, paquete intacto | **PASS**: el motor arranca (ventana «Tekken 4 Native Recomp», log de 14,5 KB), `launcher.log` dice «engine files verified: …». Con el motor en marcha, escribir en `vcruntime140.dll` y renombrar `msvcp140.dll` se rechazan. |
| V8 / I3 | `t4native.exe` con 1 byte añadido | **PASS**: código 1, `err_integrity (t4native.exe)`, el motor no arranca |
| V9 / I4 | `version.dll` plantada en `engine\` | **PASS**: código 1, `err_integrity (version.dll)` |
| V10 / I5 | `vcruntime140_1.dll` sustituida | **PASS**: código 1, `err_integrity (vcruntime140_1.dll)` |
| V11 / I6 | Ventana y sonda de mandos | **PASS**. Intacto: «engine files verified», «gamepads: none» y cierre con código 0. Modificado: «gamepad detection failed: Un archivo del motor del juego se ha modificado…», sin lanzar el motor, y cierre con código 0. |
| V12 / I7 | Sin `engine\` y con `..\runtime\t4native.exe` plantado | **PASS**: código 1, «The package is missing engine/t4native.exe.», el señuelo no se ejecuta |
| V13 | Catálogo incrustado igual al de `make_package.py` | **PASS** en tres niveles, detallados tras la tabla |
| V14 | SHA-256 del motor certificado | **PASS**: `63ed0b61a4e6e52aa2ebbf12ff060dd694a0370563afc166b2ce53b2fc9a8bdb` en `build/v010/bin` y en el paquete |
| V15 | Microsoft Defender local (firmas 1.465.20.0) | **Sin amenazas**: launcher x64, carpeta del paquete y ZIP |
| V16 | `tools/repo_audit.py` | OK: 150 archivos, 18 parches fijados |

**Detalle de V13:**
- `make_package.py` informa «engine catalog of the launcher matches the packaged engine folder (5 files)».
- Una comparación independiente en Python entre `engine-catalog.json` y los hashes recalculados de `engine\` da `True` (5 archivos).
- El recurso incrustado, leído del exe con `GetManifestResourceStream`, es byte a byte idéntico a `engine-catalog.json` (SHA-256 `079bf017…`).

## 5. Coste de la verificación de integridad

Medido llamando a `EngineCatalog.Verify` del propio launcher x64, por reflexión desde PowerShell de 64 bits, sobre la carpeta `engine\` del paquete: 5 archivos, 20 493 344 B.

| Caso | Tiempo |
|---|---|
| Primera llamada (incluye compilación JIT; archivos ya en caché) | 48,4 ms |
| 20 llamadas siguientes | mín. 32,2 / mediana **32,8** / máx. 34,5 ms (≈ 596 MB/s) |
| Copia recién creada de `engine\` (JIT ya hecho) | 222,5 ms |

- **Interpretación:** en uso normal la verificación añade unos 30–50 ms por arranque, y unos 0,2 s la primera vez tras extraer el paquete.
- El caso de la copia nueva incluye la primera lectura de archivos recién escritos. Probablemente incluye también el análisis en tiempo real de Defender, que no se midió por separado.
- Con disco frío tras reiniciar puede ser mayor; no se midió, porque vaciar la caché de archivos requiere privilegios y alteraría el equipo.
- Comparación: preparar la ISO con SHA-256 completo cuesta 3 711 ms.
- El coste se paga antes de cada arranque y de cada sonda de mandos. No afecta al motor una vez en marcha.

## 6. Windows ARM64: limitaciones

| Aspecto | AnyCPU (`bbc25750`) | x64 (`5a798c35`) |
|---|---|---|
| Launcher | .NET Framework 4.8.1 lo ejecutaría como ARM64 nativo | Se ejecuta bajo la emulación x64 de Windows 11 ARM64 (con el CLR x64 de .NET Framework 4.8.1) |
| Motor `t4native.exe` | x64 bajo emulación en ambos casos | igual |
| Windows 10 ARM64 | Sin emulación x64: el motor no puede ejecutarse | El launcher tampoco |
| `CreateProcess` y `STARTUPINFOEX` | proceso ARM64 → hijo x64 | proceso x64 emulado → hijo x64 |

- **Estado: sin probar en ningún equipo ARM64**, ni con AnyCPU ni con x64. No se afirma compatibilidad.
- El rendimiento del motor bajo emulación tampoco está medido y es el factor limitante real.
- Pasar a x64 no quita ninguna capacidad práctica: el juego necesita en cualquier caso la emulación x64.
- Windows x86 de 32 bits: el launcher x64 no abre («esta aplicación no se puede ejecutar en el equipo»). Con AnyCPU abría, pero no podía arrancar el motor. Ninguna de las dos variantes permite jugar.

## 7. Restricciones cumplidas

- Tekken Tag sin tocar: solo se consultaron sus cabeceras, en la fase anterior.
- Motor, IronGS, EE, VU y simulación sin tocar. Motor `63ed0b61` verificado.
- Sin `recovery_test` y sin pruebas masivas de rendimiento.
- Mismo compilador, Roslyn 4.14.0-3.26424.7.
- Ningún cambio destinado a eludir antivirus: sin ofuscación, empaquetado ni retoques del binario.
- Ningún paquete anterior sobrescrito. `bbc25750` e INTEGRIDAD se conservan con sus hashes.
- Nada publicado ni subido. VirusTotal no se ha consultado para el nuevo hash.
- Temporales borrados por ruta explícita: `itest`, `repro2`, copias del arnés y la carpeta de datos del autotest (con el ELF extraído).
- Proyecto: 6,1 GB.
- **No se ha generado ningún otro documento**: el CHANGELOG y los demás informes no se han actualizado en esta fase.

## 8. Limitaciones y pendientes

| # | Pendiente |
|---|---|
| L1 | Nada en commit. `5a798c35` solo es reproducible desde el árbol de trabajo actual. |
| L2 | El determinismo depende de Roslyn 4.14.0-3.26424.7 y de los ensamblados de referencia 4.8. Conviene documentarlo en `docs/BUILDING.md`, que no se ha modificado porque esta fase solo autoriza este informe. |
| L3 | CHANGELOG sin la entrada «launcher x64», por la misma razón. |
| L4 | Pruebas físicas pendientes: RecompLauncher real, mando físico, PC limpio solo con .NET 4.8/4.8.1, ROG Ally X y ARM64. |
| L5 | «Cerrar al jugar»: el bloqueo se suelta al salir el launcher (riesgo residual bajo, ya documentado). |
| L6 | El compilador de respaldo (csc de Framework) no se ha recompilado en x64 en esta fase. Admite `/platform:x64` (Tekken Tag lo usa), pero no es determinista. |
| L7 | VirusTotal: sin consultar ni subir `5a798c35` / `dc11c41d`; subirlos requiere tu autorización. Cualquier resultado sería solo una observación y no prueba que la arquitectura influya. |
| L8 | Paquete público, Release, firma de código y solicitudes de falso positivo: siguen siendo decisiones tuyas. |
