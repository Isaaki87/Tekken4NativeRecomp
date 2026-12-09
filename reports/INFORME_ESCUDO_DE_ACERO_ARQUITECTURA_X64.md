# Escudo de Acero: verificación de arquitectura (AnyCPU frente a x64)

- **Fecha:** 2026-12-10.
- **Tipo:** auditoría y análisis. Sin cambios de código, sin recompilar y sin tocar Tekken Tag, IronGS, EE, VU ni el motor. Sin `recovery_test`. Nada publicado ni subido: VirusTotal solo se consultó por hash.

## 0. Respuestas

| # | Pregunta | Respuesta |
|---|---|---|
| 1 | ¿AnyCPU o x64? | **AnyCPU.** El launcher vigente `bbc25750…` es PE32, Machine I386 y CLR `ILONLY`, sin `32BITREQUIRED` ni `32BITPREFERRED`. |
| 2 | Cabeceras PE y CLR | Ver §1. Tekken Tag v0.2.1 (`d566e81b…`) es **x64**: PE32+, Machine AMD64, `ILONLY`. |
| 3 | Parámetros de compilación | Tekken 4: `/platform:anycpu` (`tools/build_launcher.py:61`). Tekken Tag: `/platform:x64` (`launcher/build.ps1`). Detalle en §2. |
| 4 | ¿Por qué no se migró a x64? | **No llegó a autorizarse.** En la comparativa Tag/T4 figuraba como recomendación 2 («valorar `/platform:x64`»), con la nota de que toda recomendación requería tu aprobación. La pregunta de cierre fue solo sobre la verificación de integridad, y tu respuesta («Sí, añádela») aprobó esa verificación. No hubo un error de implementación: hubo una recomendación sin aprobar. El informe final debió decirlo de forma explícita. |
| 5 | ¿Conviene x64? | **Sí, por coherencia técnica.** El motor es solo x64 y el launcher **ya se ejecuta como proceso nativo de 64 bits** (§3). x64 explícito declara en la cabecera lo que ya ocurre en ejecución. El cambio de comportamiento en Windows x64 es nulo y el riesgo, bajo (§4). |
| 6 | Impedimentos (WPF, P/Invoke, STARTUPINFOEX, Roslyn, RecompLauncher) | **Ninguno identificado** (§5). Queda una única comprobación pendiente: que `/warnaserror+` no falle al compilar. |
| 7 | Pendientes de INTEGRIDAD | Ver §7. |

**Sobre los antivirus:** no hay evidencia de que la arquitectura cause las detecciones, y este informe no se las atribuye. Los datos de §6 mezclan varias variables a la vez y no permiten aislarla.

## 1. Cabeceras PE y CLR (inspección directa)

Lectura con un analizador propio de cabecera PE y del `IMAGE_COR20_HEADER`, sobre los archivos exactos.

| Campo | Tekken 4 INTEGRIDAD `bbc25750` | Tekken 4 v0.1.0 `d17b08f1` | Tekken Tag v0.2.1 `d566e81b` |
|---|---|---|---|
| Tamaño | 195 584 B | 188 416 B | 159 744 B |
| Machine | I386 (0x14c) | I386 (0x14c) | **AMD64 (0x8664)** |
| Optional header | PE32 (0x10b) | PE32 (0x10b) | **PE32+ (0x20b)** |
| Characteristics | 0x22 EXECUTABLE_IMAGE, LARGE_ADDRESS_AWARE | 0x102 EXECUTABLE_IMAGE, 32BIT_MACHINE | 0x22 EXECUTABLE_IMAGE, LARGE_ADDRESS_AWARE |
| Subsystem | 2 (Windows GUI) | 2 | 2 |
| DllCharacteristics | 0x8560 HIGH_ENTROPY_VA, DYNAMIC_BASE, NX_COMPAT, NO_SEH, TS_AWARE | 0x8540 (sin HIGH_ENTROPY_VA) | 0x8540 (sin HIGH_ENTROPY_VA) |
| ImageBase | 0x28000 | 0x26000 | 0x140000000 |
| Secciones | .text .rsrc .reloc | .text .rsrc .reloc | .text .rsrc |
| Importaciones nativas | mscoree.dll (stub `_CorExeMain`) | mscoree.dll | ninguna (PE32+ IL no necesita el stub) |
| CLR header | 2.5, metadatos v4.0.30319 | 2.5, v4.0.30319 | 2.5, v4.0.30319 |
| CLR Flags | 0x1 ILONLY | 0x1 ILONLY | 0x1 ILONLY |
| **Plataforma resultante** | **AnyCPU** | **AnyCPU** | **x64** |

En un PE32 IL con solo `ILONLY` (sin `32BITREQUIRED` ni `32BITPREFERRED`), Windows x64 carga el CLR de 64 bits. Es AnyCPU «puro», no «32-bit preferred».

**Etiquetas de VirusTotal (2026-12-10):**
- `bbc25750`: `peexe assembly detect-debug-environment calls-wmi obfuscated`.
- `d566e81b`: `peexe assembly 64bits detect-debug-environment`.

La etiqueta `64bits` refleja solo Machine AMD64 / PE32+. Tekken Tag también muestra ahora `detect-debug-environment` y aun así tiene 0 detecciones.

## 2. Parámetros exactos de compilación

**Tekken 4** (`tools/build_launcher.py`, árbol de trabajo; `bbc25750` se compiló así):

```
csc.exe (Roslyn 4.14.0-3.26424.7, VS 2022 Build Tools)
  /noconfig /nostdlib+ /deterministic+ /langversion:5 /pathmap:<repo>\launcher=launcher
  /nologo /target:winexe /platform:anycpu /optimize+ /debug- /highentropyva+ /utf8output /codepage:65001
  /warnaserror+ /out:build/escudo/launcher\Tekken4Launcher.exe /win32manifest:launcher\app.manifest
  /win32icon:launcher\t4.ico /resource:launcher\t4.ico,t4.ico /resource:<out>\engine-catalog.json,engine-catalog.json
  /r:<Reference Assemblies .NETFramework v4.8>\{mscorlib,System,System.Core,System.Xml,System.Runtime.Serialization,
      System.Xaml,WindowsBase,PresentationCore,PresentationFramework}.dll
  AssemblyInfo.cs Core.cs Lang.cs UI.cs SelfTest.cs
```

- Invocación: `python tools/build_launcher.py --out build/escudo/launcher --engine build/v010/bin/t4native.exe --crt <…\14.44.35112\x64\Microsoft.VC143.CRT> --verify-reproducible --self-test <ISO>`.
- Respaldo sin Roslyn: el `csc` de .NET Framework 4 (C# 5), con los mismos indicadores salvo `/noconfig /nostdlib /deterministic /langversion /pathmap`, y las referencias tomadas de `Framework64\v4.0.30319`.
- `d17b08f1` (v0.1.0): `csc` de .NET Framework 4, `/platform:anycpu`, sin `/highentropyva+` y sin determinismo.

**Tekken Tag** (`launcher/build.ps1`, en `source/TekkenTagNativeRecomp-v0.2.1-launcher-source.zip`):

```
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /platform:x64 /optimize+ /utf8output
  /codepage:65001 /out:Launcher.exe /win32manifest:app.manifest /resource:engines.json,engines.json /resource:TT.ico,TT.ico
  /win32icon:TT.ico /r:{System,System.Core,System.Runtime.Serialization,System.IO.Compression,System.IO.Compression.FileSystem,
  System.Xaml,System.Windows.Forms}.dll /r:WPF\{WindowsBase,PresentationCore,PresentationFramework}.dll
  Core.cs RecompLauncherIntegration.cs UI.cs Tests.cs Updates.cs Rc2Tests.cs
```

Tekken Tag no usa `/highentropyva+`, `/warnaserror+` ni `/deterministic`.

## 3. Bitness real en ejecución (medida)

El paquete INTEGRIDAD se abrió en modo ventana con datos aislados y se consultó con `IsWow64Process2`:
- **process machine 0x0** (nativo, no WOW64) sobre una máquina nativa 0x8664.
- **Módulos cargados:** `Framework64\v4.0.30319\clr.dll`, `clrjit.dll`, `mscoreei.dll`, `WPF\wpfgfx_v0400.dll` y `WPF\PresentationNative_v0400.dll`.
- .NET Framework instalado: Release 0x82718 (4.8.1).

Por tanto, **todas las pruebas ya hechas** se ejecutaron en un proceso de 64 bits:
- autotest 29/29;
- herencia de handles con `STARTUPINFOEX`;
- arranque del motor;
- bloqueo de integridad;
- sonda de mandos.

## 4. Conveniencia técnica de x64 explícito

| Aspecto | AnyCPU (actual) | x64 explícito |
|---|---|---|
| Windows x64 | Proceso de 64 bits | Proceso de 64 bits. **Mismo comportamiento.** |
| Windows x86 (32 bits) | El launcher abre, pero el motor no puede ejecutarse: `CreateProcess` falla y se muestra `err_start` | Windows rechaza el launcher («no compatible»). En ambos casos el juego no funciona, porque el motor es x64. |
| Windows ARM64 | Con .NET Framework 4.8.1 se ejecuta en ARM64 nativo, y el motor x64 bajo emulación | Launcher y motor bajo emulación x64. No probado en ninguno de los dos casos. |
| Coherencia con el motor | Implícita | **Explícita**: la cabecera declara lo que ya ocurre |
| Coherencia con Tekken Tag | Distinta | Igual (`/platform:x64`) |
| Cabecera | PE32 + stub `mscoree` + `.reloc` | PE32+, sin stub nativo y ImageBase alta, con HIGH_ENTROPY_VA efectivo sobre una base de 64 bits |
| Reproducibilidad | Determinista con Roslyn | Igual; cambia el hash |

**Conclusión:** x64 explícito es técnicamente correcto y coherente. Su beneficio real es la claridad y la coherencia, no la seguridad ni el rendimiento: en Windows x64 el comportamiento ya es de 64 bits. La única pérdida teórica es el arranque nativo en ARM64, sin valor práctico porque el motor es x64 de todos modos.

## 5. Impedimentos revisados

| Área | Análisis | Impedimento |
|---|---|---|
| WPF | Ya se ejecuta con el WPF de 64 bits (`Framework64\WPF`, §3). Tekken Tag usa WPF en x64. | No |
| P/Invoke | Las firmas usan `IntPtr` y `Marshal.SizeOf` en ejecución. Las estructuras (`SECURITY_ATTRIBUTES`, `STARTUPINFO`, `STARTUPINFOEX`, `PROCESS_INFORMATION`) ya se ordenan con el diseño de 64 bits porque el proceso es de 64 bits. No hay `int` usados como punteros. | No |
| STARTUPINFOEX / PROC_THREAD_ATTRIBUTE_HANDLE_LIST | Probado en 64 bits: arnés y arranques reales. `InitializeProcThreadAttributeList` pide el tamaño en ejecución. | No |
| Roslyn y referencias | `/platform:x64` es estándar. Las referencias 4.8 son MSIL puro, así que no debería aparecer CS1607 (aviso de arquitectura de referencia). | Probablemente no; **verificar al compilar** por `/warnaserror+` |
| Respaldo `csc` de Framework | Admite `/platform:x64`; Tekken Tag lo usa. | No |
| Determinismo | `/deterministic` no depende de la plataforma. | No |
| RecompLauncher | `start.program` invoca `Tekken4Launcher.exe` por ruta, sin restricción de arquitectura conocida. Tekken Tag x64 funciona con RecompLauncher. | No conocido. No se ha probado Tekken 4 dentro de RecompLauncher real con ninguna de las dos arquitecturas. |
| Arnés de pruebas | Compilado como x64; carga el ensamblado del launcher, que sigue siendo cargable en x64. | No |
| Catálogo de integridad y `make_package` | No dependen de la plataforma del launcher. | No |

## 6. Antivirus: lo que los datos permiten y no permiten afirmar

Consulta por hash, 2026-12-10, tras los reanálisis que realizaste.

| Archivo | Arquitectura | Info. de versión | Resultado | Detecciones exactas |
|---|---|---|---|---|
| Tekken Tag `d566e81b` | x64 | Sí | **0/70** | — |
| Tekken 4 `d17b08f1` (v0.1.0) | AnyCPU | No | **8/70** | Bkav Pro `W32.Malware.2BB76FDA`; CrowdStrike Falcon `Win/malicious_confidence_60% (W)`; Elastic `Malicious (high Confidence)`; Kingsoft `Malware.kb.c.900`; Microsoft `Trojan:Win32/Wacatac.B!ml`; Palo Alto Networks `Generic.ml`; SecureAge `Malicious`; Trapmine `Malicious.moderate.ml.score` |
| Tekken 4 `bbc25750` (INTEGRIDAD) | AnyCPU | Sí | **2/68** | CrowdStrike Falcon `Win/malicious_confidence_60% (D)`; Malwarebytes `MachineLearning/Anomalous.93%` |
| ZIP INTEGRIDAD `712fb57c` | — | — | **1/67** | Malwarebytes `MachineLearning/Anomalous.93%` |

**No se puede afirmar** que la arquitectura cause las detecciones:
- entre `d17b08f1` y `bbc25750` la arquitectura **no cambió** (los dos son AnyCPU), y aun así se pasó de 8 a 2 detecciones;
- entre Tekken 4 y Tekken Tag cambian a la vez arquitectura, código, tamaño, recursos, referencias, historial y prevalencia.

Lo único que separaría la arquitectura es una comparación controlada: dos compilaciones idénticas salvo `/platform`, analizadas a la vez. Solo sería legítima como medición secundaria de un cambio adoptado por razones técnicas (§4), nunca como objetivo.

**Solicitudes de falso positivo** para las detecciones vigentes, canales comprobados en la tabla oficial de VirusTotal el 2026-12-10:

| Fabricante | Canal |
|---|---|
| CrowdStrike | VTscanner@crowdstrike.com |
| Malwarebytes | <https://forums.malwarebytes.com/forum/122-false-positives/> |

Del launcher anterior siguen pendientes Kingsoft (ti@mingting.cn) y Palo Alto (vt-pan-false-positive@paloaltonetworks.com), además de los del informe de resolución §7.

El texto base sigue siendo el del informe de resolución §7, con el hash `bbc25750ce22089cba179f821c101c90549390744206e9f8bee8b948b9353ea9`. No se ha enviado nada.

## 7. Pendientes de certificación de la fase INTEGRIDAD

| # | Pendiente | Estado |
|---|---|---|
| P1 | **Commit de las fuentes.** El binario `bbc25750` es reproducible, pero solo desde el árbol de trabajo: nada está en commit. Mientras no lo esté, la reproducibilidad no la puede verificar un tercero. | Pendiente de tu autorización |
| P2 | Versión exacta del compilador. El determinismo exige Roslyn 4.14.0-3.26424.7 y los ensamblados de referencia 4.8. Otra versión puede dar otros bytes. Conviene registrarlo en `docs/BUILDING.md` o en el manifiesto del paquete. | Pendiente |
| P3 | Prueba dentro de RecompLauncher real: instalación sencilla, `prepare`, `start`, ajustes. Solo se ha probado el contrato de línea de órdenes. | Pendiente |
| P4 | Mando físico conectado. La sonda siempre informó «none». | Pendiente |
| P5 | PC limpio sin Visual Studio, con solo .NET 4.8/4.8.1, y la Ally X. | Pendiente |
| P6 | ARM64: sin probar en ninguna arquitectura del launcher. | Sin probar |
| P7 | «Cerrar al jugar»: el bloqueo de integridad se suelta al salir el launcher, cuando el motor quizá aún carga DLL. Ventana documentada, no medida. | Riesgo residual bajo |
| P8 | Falsos positivos vigentes: CrowdStrike y Malwarebytes (exe y ZIP); además los del launcher v0.1.0 si sigue publicado. | Textos listos, no enviados |
| P9 | Paquete público y Release: el ZIP público v0.1.0 (`6b20b39b`, launcher `d17b08f1`) sigue sin regenerar; habría que actualizar `PROVENANCE.md` y `.sha256`. | Decisión tuya |
| P10 | `recomplauncher.json` de Tekken 4 no declara `system.windows.version` (Tekken Tag declara «10»). No hay campo de arquitectura conocido en lo revisado y no se debe inventar. | Opcional |
| P11 | Firma de código. | Decisión tuya |
| P12 | Si se aprueba x64: recompilar, repetir el autotest, la reproducibilidad, el arnés de handles, las pruebas I1–I6 y la ventana, regenerar el paquete y actualizar los hashes en los informes. | Esperando autorización |

## 8. Propuesta (no aplicada)

Cambiar `'/platform:anycpu'` por `'/platform:x64'` en `tools/build_launcher.py:61`. Es un solo indicador, sin tocar código C#. Después, repetir la batería de P12.

Motivo: coherencia con un motor solo x64 y con Tekken Tag. No es una medida antivirus, y el resultado en VirusTotal solo se registraría como observación.
