# Informe técnico: Operación Escudo de Acero, resolución final (launcher)

- **Proyecto:** Tekken4NativeRecomp
- **Fecha:** 2026-12-09
- **Alcance autorizado:** solo `Tekken4Launcher.exe`. Motor `t4native.exe`, IronGS, EE, VU y simulación intactos.

## 0. Resumen

| Punto | Resultado |
|---|---|
| Ejecutable detectado | `Tekken4Launcher.exe` **d17b08f1a8e5b0450e64efacb8380563d3e21723f9192ba3c929e2d57673e42b** (launcher v0.1.0 de los paquetes público y PRIVATE). VirusTotal: **5/69**. |
| Malware, dependencia comprometida | **No.** Ni en el código ni en las dependencias ni en la compilación. |
| Vulnerabilidades reales corregidas | 4: herencia de handles en los dos lanzamientos, motor fuera del paquete, Explorer por ruta de búsqueda. |
| Endurecimiento y limpieza | Sin reflexión, versión de archivo, ASLR de alta entropía, compilación determinista. |
| Launcher nuevo | **b9104d3d63cc6ad9f2dfa09365beb2789fd5410eef228db9f40e43e2b9de1203** (189 440 B). Reproducible bit a bit, incluso desde otra carpeta. |
| Pruebas | Autotest 23/23 PASS. Prueba de herencia (antes: hereda, ahora: no). Modos `--prepare`/`--game` de RecompLauncher, interfaz, motor plantado, aislamiento. Defender local sin amenazas. |
| Paquete de validación | `build/package/Tekken4NativeRecomp-v0.1.0-win64-RECOMPLAUNCHER-ESCUDO.zip`: **ce56a29755e7503ce13b10ca51bca9f3af0582762c9b44c0c4ce8d214abab804** (7 733 947 B). Motor **63ed0b61** idéntico al certificado. |
| Alertas restantes | Desconocidas: el launcher nuevo no se ha subido a VirusTotal (requiere tu autorización). Las 5 detecciones del launcher anterior son heurísticas o de aprendizaje automático; sin indicio de comportamiento malicioso, son con alta probabilidad falsos positivos. Solicitudes preparadas (§7), no enviadas. |

> **Actualización 2026-12-09, verificación de integridad del motor (§10):**
> - **Launcher vigente:** b9104d3d queda sustituido por **bbc25750ce22089cba179f821c101c90549390744206e9f8bee8b948b9353ea9** (195 584 B), reproducible.
> - **Paquete vigente:** `Tekken4NativeRecomp-v0.1.0-win64-RECOMPLAUNCHER-INTEGRIDAD.zip`, **712fb57ccd3debadf895386461ecd7083d137dc93e8974087ec6b7a0d5af6981** (7 736 162 B).
> - **Motor:** sigue siendo 63ed0b61.
> - **VirusTotal:** el launcher v0.1.0 (d17b08f1) marca ahora **8/70** (ver la comparativa Tag/T4). La subida autorizada era para b9104d3d, que ya no es el candidato. Subir bbc25750 requiere confirmarlo.

Las modificaciones **no persiguen eludir antivirus**. Cada una corrige un defecto concreto o mejora la trazabilidad. No hay ofuscación, empaquetado, cifrado, cambios de nombres ni retoques sobre el binario. Es posible que los veredictos de aprendizaje automático no cambien.

## 1. Identificación

Consulta por hash en VirusTotal, sin subir ningún archivo.

| Archivo | SHA-256 | VirusTotal |
|---|---|---|
| Launcher v0.1.0 (paquetes público y PRIVATE) | d17b08f1… | **5/69**. Primer envío 2026-12-08 21:42:51 UTC, por un tercero o por ti; yo no lo subí. |
| Launcher del paquete RECOMPLAUNCHER-LOCAL | 40664fde203cb9ea0de46dddc1b03f8df7ef847c95b3d4950c39cc4511958a5a | No está en VirusTotal |
| ZIP RECOMPLAUNCHER-LOCAL | 8b7a8bcea6795733e0d5ebb4126a51b5cbe65f19ef5b20516b929d414455cc9b | No está en VirusTotal |
| ZIP público v0.1.0 | 6b20b39b… | 2/67 (Bkav, Elastic), informe anterior |
| Motor `t4native.exe` | 63ed0b61… | 0 detecciones, informe anterior |

Detecciones sobre d17b08f1:

| Motor | Etiqueta | Tipo |
|---|---|---|
| Bkav Pro | W32.Malware.2BB76FDA | Genérica |
| Elastic | Malicious (high Confidence) | Aprendizaje automático |
| Microsoft | Trojan:Win32/Wacatac.B!ml | Aprendizaje automático en la nube (`!ml`) |
| SecureAge | Malicious | Genérica |
| Trapmine | Malicious.moderate.ml.score | Aprendizaje automático |

Los otros 64 motores no detectan nada; entre ellos Kaspersky, ESET, BitDefender, Sophos, CrowdStrike y Symantec.

**Comportamiento en las sandbox de VirusTotal** (CAPE, Zenbox, Jujubox):
- Sin procesos creados (sin ISO no se lanza el motor).
- Sin ficheros escritos de interés.
- Única resolución DNS: `assets.msn.com`, tráfico de fondo de Windows. El launcher no contiene código de red.
- Texto observado: el título de ventana «Tekken 4 Native Recomp».

**Etiquetas de comportamiento:**
- `detect-debug-environment` corresponde a `IsDebuggerPresent` y `UnhandledExceptionFilter`, que vienen del runtime de .NET. El código fuente no los usa.
- `calls-wmi`: el binario no referencia `System.Management` ni ninguna API WMI. Atribuible al sistema o al runtime de la sandbox.
- `obfuscated`: falso. El IL es legible, con nombres originales, y no está empaquetado.

**Defender local** (motor 4.18.26100.4, firmas 1.465.20.0): ninguna amenaza en d17b08f1. La detección de Microsoft solo aparece en el modelo de la nube.

## 2. Auditoría

**Código:** `launcher/Core.cs`, `UI.cs`, `Lang.cs` y `SelfTest.cs` (1 552 líneas), más los cambios no confirmados de la integración con RecompLauncher: `RunDirect`, `RECOMPLAUNCHER_DATA` y `recomplauncher.json`. Lo que hace el launcher:
- Lee la ISO elegida por el usuario: estructura ISO9660 limitada y SHA-256.
- Extrae solo el ELF de arranque a la carpeta de datos.
- Escribe `settings.json` y `t4native.ini`, guarda copias de la tarjeta de memoria y lanza el motor con su salida en un log.
- Abre el Explorador a petición.

Lo que no hace: no usa la red, no escribe en el registro, no crea persistencia, no se eleva (el manifiesto es `asInvoker`), no descarga nada, no carga código dinámico y no inyecta en otros procesos.

**Dependencias:**
- Solo la biblioteca de clases de .NET Framework 4.8 y WPF, que vienen con Windows.
- Sin NuGet ni código de terceros.
- El icono y el manifiesto son propios.

**Entorno de compilación:**
- Antes: el `csc` de .NET Framework, versión 14.8.10001.0 (C# 5). No es determinista (fecha y MVID nuevos en cada compilación). Compilaba contra los ensamblados de implementación instalados.
- Ahora: `csc` Roslyn 4.14.0-3.26424.7 de Visual Studio 2022 Build Tools, firmado por Microsoft y ya instalado. Usa `/deterministic`, compila contra los ensamblados de referencia de .NET Framework 4.8 y fija `/langversion:5`.
- El binario no contiene rutas personales.

### Hallazgos

| # | Hallazgo | Gravedad | Estado |
|---|---|---|---|
| H1 | `NativeSpawn.Start` llamaba a `CreateProcess(bInheritHandles=TRUE)` sin lista: el motor heredaba **todo** handle heredable del launcher, no solo NUL y el log. Demostrado en §5.2. | Media-baja (exposición de handles, CWE-403) | Corregido |
| H2 | La detección de mandos usaba `Process.Start`, que en .NET Framework hereda todos los handles. Además pasaba al motor los interruptores de laboratorio (`T4_*`, `PS2_*`, `COREGS_*`). | Baja | Corregido |
| H3 | Si faltaba `engine\`, el launcher buscaba `..\runtime\t4native.exe`, **fuera del paquete**. Un ejecutable plantado junto a la carpeta descomprimida, por ejemplo en Descargas, se ejecutaba. Demostrado en §5.3. | Media-baja (plantado de binario) | Corregido |
| H4 | «Abrir datos/logs» lanzaba `explorer.exe` por nombre, resuelto por la ruta de búsqueda. | Baja | Corregido |
| H5 | El autotest, incluido en el exe distribuido, obtenía un método privado por reflexión (`GetMethod(NonPublic)` + `Invoke`). | Ninguna (operación innecesaria) | Eliminado |
| H6 | Sin `HIGH_ENTROPY_VA`. | Endurecimiento | Activado |
| H7 | Compilación no reproducible: no se podía demostrar qué fuente produjo el binario. | Trazabilidad | Resuelto |
| H8 | Sin información de versión: empresa, descripción y copyright vacíos. | Trazabilidad | Añadida |

**Revisado y sin cambios:**
- `RECOMPLAUNCHER_DATA`: el anfitrión decide la carpeta. Es el diseño de la integración.
- Validación de ajustes: ya impide inyectar líneas en el `.ini`, y el autotest lo comprueba.
- Entrecomillado de argumentos: correcto, con autotest.
- `SetDefaultDllDirectories`: no aplicado. WPF y el runtime cargan sus DLL por ruta completa, y quien puede escribir en la carpeta del paquete puede sustituir el propio exe, así que el beneficio es mínimo y el riesgo de romper la carga de WPF, real.
- CFG y CET no aplican a un ensamblado .NET AnyCPU: el código nativo es del runtime.

## 3. Modificaciones

| Archivo | Cambio |
|---|---|
| `launcher/Core.cs` | `NativeSpawn` usa `STARTUPINFOEX` con `PROC_THREAD_ATTRIBUTE_HANDLE_LIST`: el hijo hereda exactamente NUL y el log, o solo NUL. |
| | Nuevo `EngineProcess.Kill`, que usa `TerminateProcess` sobre su propio hijo. |
| | La detección de mandos pasa por `NativeSpawn`, con salida a NUL y entorno limpio (`CleanEnvironment()`, compartido con el arranque). |
| | Un paquete (`manifest.json` junto al launcher) nunca busca el motor fuera de `engine\`. El respaldo `..\runtime` queda solo para el árbol de compilación, que no tiene manifiesto. |
| `launcher/UI.cs` | `OpenFolder` abre `%WINDIR%\explorer.exe`. `KeyName` pasa a `internal`. |
| `launcher/SelfTest.cs` | Llama a `Shell.KeyName` directamente, sin reflexión. |
| `launcher/AssemblyInfo.cs` (nuevo) | Título, descripción, empresa («Tekken 4 Native Recomp contributors»), producto, copyright con licencia y URL. Versiones 0.1.0.0, de archivo 0.1.0.1. |
| `tools/build_launcher.py` | Roslyn determinista contra los ensamblados de referencia 4.8, con respaldo automático al `csc` de Windows. `/highentropyva+` y `/debug-`. |
| | `/pathmap` y la referencia explícita a `System.Xml`. |
| | `--verify-reproducible`. El autotest ignora `RECOMPLAUNCHER_DATA`. |
| `CHANGELOG.md` | Entrada en *Unreleased*. |

Sin cambios en `t4native.exe`, IronGS, EE, VU, la simulación, `recomplauncher.json`, los textos del kit ni `make_package.py`, más allá de lo que ya había sin confirmar de la integración con RecompLauncher.

## 4. Compilación

```
python tools/build_launcher.py --out build/escudo/launcher --verify-reproducible --self-test "<ISO>"
```

- **Resultado:** `build/escudo/launcher/Tekken4Launcher.exe`, **b9104d3d…1203**, 189 440 B.
- **Reproducible:** una segunda compilación da el mismo SHA-256 (`--verify-reproducible`).
- **Copia limpia:** solo las fuentes y las dos herramientas, en otra carpeta; mismo SHA-256 b9104d3d. `/pathmap` elimina la ruta local.
- **Respaldo con el `csc` de Windows (C# 5):** compila sin avisos, 00a0048e…, 192 512 B. No es determinista, como se documenta.
- **Cabecera PE**, antes 0x8540 y ahora 0x8560: `HIGH_ENTROPY_VA`, `DYNAMIC_BASE`, `NX_COMPAT`, `NO_SEH`, `TS_AWARE`. PE32 AnyCPU (IL), que se ejecuta como proceso de 64 bits.
- `tools/repo_audit.py`: 150 archivos rastreados, 18 parches fijados, OK.

## 5. Pruebas (entorno aislado)

Todas las pruebas se hicieron sobre una copia del paquete en la carpeta temporal de la sesión, con carpetas de datos nuevas (`RECOMPLAUNCHER_DATA` y `T4_LAUNCHER_DATA`). La ISO solo se leyó. Sin `recovery_test` y sin campañas de rendimiento. Los temporales se borraron después: copia del paquete, ELF extraído y datos de prueba.

### 5.1 Autotest
23/23 PASS: textos en 5 idiomas, ajustes, 92 nombres de tecla, entrecomillado, discos erróneos, preparación con SHA-256 completo (3,97 s), recuperación sin hash (21 ms), `.ini` y persistencia.

### 5.2 Herencia de handles (H1)
El arnés de prueba, que no se distribuye, abre un evento heredable y llama al `NativeSpawn.Start` real de cada launcher. Un proceso hijo comprueba con `CompareObjectHandles` si lo recibió.

| Launcher | Hijo | Salida del hijo en el log |
|---|---|---|
| d17b08f1 (v0.1.0) | **hereda el evento** | sí |
| 40664fde (RecompLauncher local) | **hereda el evento** | sí |
| b9104d3d (nuevo) | no lo hereda | sí |
| b9104d3d sin log (sonda de mandos) | no lo hereda | salida a NUL |

### 5.3 Funciones (paquete RECOMPLAUNCHER-ESCUDO)

| Prueba | Resultado |
|---|---|
| T1 `--prepare` sin `--game` | Código 1, «Specify the disc image with --game=<ISO path>.» |
| T2 `--prepare --game=` de un archivo de 40 000 B | Código 1, `wrong-input game This is not the supported disc image…`, el formato que espera RecompLauncher |
| T3 `--prepare --game=<ISO>` | Código 0. Progreso 0 → 0,95 «Preparing…» → `progress 1 Disc ready`. ELF 30caf994…, el esperado. |
| T4 repetir T3 | Código 0, `progress 1 Already built` |
| T5 `--game=<ISO>` | El motor arranca: ventana «Tekken 4 Native Recomp», log `engine-*.log` de 16 KB escrito por el handle heredado, `.ini` con es/60/4:3/gs_thread. Cerrado por la prueba a los 20 s. |
| T6 paquete sin `engine\` y `..\runtime\t4native.exe` plantado | **Nuevo:** código 1, «The package is missing engine/t4native.exe.», no ejecuta nada. **Anterior 40664fde:** ejecutó el plantado (código 42, «DECOY RAN» en el log). |
| T7 interfaz gráfica | La ventana se abre y la sonda de mandos funciona (`gamepads: none`, `gamepads.txt` creado por el motor). 0 conexiones TCP y UDP. Ningún proceso hijo residual. Se cierra con código 0. |
| Aislamiento | `%LOCALAPPDATA%\Tekken4NativeRecomp` (instalación del usuario) sin cambios: fechas de `settings.json` y `launcher.log` idénticas. |
| Defender local | Ninguna amenaza: launcher nuevo, ZIP ESCUDO y launcher anterior. |

**No verificado:**
- Ejecución dentro de RecompLauncher real; solo se probó el contrato de línea de órdenes.
- Mando físico conectado: la sonda informó «none».
- Partida completa.

## 6. Paquete de validación

`C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-win64-RECOMPLAUNCHER-ESCUDO.zip`

| Archivo | SHA-256 |
|---|---|
| ZIP (7 733 947 B) | ce56a29755e7503ce13b10ca51bca9f3af0582762c9b44c0c4ce8d214abab804 |
| Tekken4Launcher.exe | b9104d3d63cc6ad9f2dfa09365beb2789fd5410eef228db9f40e43e2b9de1203 |
| engine/t4native.exe | 63ed0b61a4e6e52aa2ebbf12ff060dd694a0370563afc166b2ce53b2fc9a8bdb (sin cambios) |
| DLL de VC++ 14.44 | 0f885b50, 640b2aef, d5e4d9a3, 1f2d41c4 (sin cambios) |
| recomplauncher.json | 456470114c6fd401b473599f66bfef63a861aab836308ce6bd59c76a31d294df |

- Manifiesto: privado («Do not distribute»), `source_tag` v0.1.0.
- No sobrescribe ningún paquete existente: el público 6b20b39b y RECOMPLAUNCHER-LOCAL siguen intactos.

## 7. Alertas restantes y solicitudes de revisión

**Situación del launcher nuevo:** no se sabe qué dirán los motores de VirusTotal, porque subirlo requiere tu autorización. Los modelos de aprendizaje automático pesan rasgos genéricos que siguen presentes y que no corresponde «disimular»:
- ejecutable .NET nuevo, sin firma y de baja prevalencia;
- P/Invoke a `CreateProcess`.

**Conclusión técnica para d17b08f1:** con alta probabilidad, falso positivo.
- Las 5 detecciones son genéricas o de aprendizaje automático, sin familia concreta.
- La sandbox no muestra acciones maliciosas.
- El código fuente es público en la etiqueta v0.1.0 y está auditado.
- Defender local no lo detecta.

Canales oficiales, comprobados en la tabla de [VirusTotal — False Positive Contacts](https://docs.virustotal.com/docs/false-positive-contacts) el 2026-12-09:

| Motor | Canal |
|---|---|
| Microsoft | <https://www.microsoft.com/en-us/wdsi/filesubmission>. Rol «Software developer» y opción «Incorrectly detected as malware/malicious». Iniciar sesión es opcional (sirve para seguimiento). Máximo 50 MB. |
| Elastic | Formulario de Google enlazado en la tabla, con inicio de sesión. Campos ya redactados en `INFORME_OPERACION_ESCUDO_DE_ACERO.md` §2. |
| Bkav | fpreport@bkav.com, bkav@bkav.com |
| SecureAge | <https://www.secureage.com/contact-us> |
| Trapmine | fp@trapmine.com |

Texto común, en inglés, para correo o formulario (completar nombre y contacto):

> Subject: False positive — Tekken4Launcher.exe (SHA-256 d17b08f1a8e5b0450e64efacb8380563d3e21723f9192ba3c929e2d57673e42b)
>
> Hello. Your engine flags Tekken4Launcher.exe (SHA-256 above; VirusTotal: <https://www.virustotal.com/gui/file/d17b08f1a8e5b0450e64efacb8380563d3e21723f9192ba3c929e2d57673e42b>) as malicious. It is the open-source launcher of Tekken 4 Native Recomp (Apache-2.0, source: https://github.com/Isaaki87/Tekken4NativeRecomp, tag v0.1.0, folder `launcher/`). It is a small WPF application for .NET Framework 4.8 that checks the user's own disc image (SHA-256), extracts the boot executable to the user's data folder and starts the bundled game engine with its output in a log file. It has no network code, no registry writes, no persistence, does not elevate (asInvoker) and is not packed or obfuscated. The VirusTotal sandboxes show no malicious behaviour. A hardened build of the same launcher (SHA-256 b9104d3d63cc6ad9f2dfa09365beb2789fd5410eef228db9f40e43e2b9de1203) is reproducible bit for bit from the sources. We believe this is a false positive and ask you to review it. Thank you.

**Orden recomendado:**
1. Haz públicos los repositorios, para que el revisor vea la fuente.
2. Decide si el launcher nuevo sustituye al de la Release.
3. Si es así, sube b9104d3d a VirusTotal, con tu autorización.
4. Envía las solicitudes con los hashes que vayan a distribuirse.

## 8. Pendiente (decisiones tuyas)

1. Autorizar la subida a VirusTotal del launcher nuevo o del ZIP ESCUDO para conocer el resultado real.
2. Enviar las solicitudes de §7: Microsoft, Elastic, Bkav, SecureAge, Trapmine.
3. Commit y push. Sin confirmar:
   - estos cambios;
   - la integración con RecompLauncher (`recomplauncher.json`, README, `make_package.py`, `RunDirect`), que ya estaba en el árbol de trabajo;
   - los informes de seguridad anteriores.
4. Regenerar el paquete público y la Release con el launcher nuevo. El motor no cambia, pero el ZIP público cambiaría de hash, así que habría que actualizar `PROVENANCE.md` y `.sha256`.
5. Firma de código: sigue siendo la medida de reputación más eficaz. Opciones en el informe anterior, §5.
6. Prueba dentro de RecompLauncher real y con mando conectado.

## 9. Restricciones cumplidas

- No se ha tocado `t4native.exe` (63ed0b61), IronGS, EE, VU ni la simulación.
- Sin `recovery_test` y sin pruebas masivas de rendimiento.
- Nada publicado, subido ni enviado: VirusTotal solo se consultó por hash.
- No se iniciaron ACERO HD ni ACERO LIBRE.
- Ningún cambio con la finalidad de eludir antivirus.

## 10. Verificación de integridad del motor (añadida 2026-12-09, con aprobación)

Origen: la comparativa con Tekken Tag (`INFORME_ESCUDO_DE_ACERO_COMPARATIVA_TAG_T4.md`, D5). El launcher de Tekken Tag comprueba el motor y sus DLL contra un catálogo incrustado (`engines.json`). El de Tekken 4 no lo hacía.

### Diseño

| Pieza | Comportamiento |
|---|---|
| Catálogo | `tools/build_launcher.py --engine <t4native.exe> --crt <Microsoft.VC143.CRT>` escribe `engine-catalog.json` (SHA-256 de `t4native.exe` y de las 4 DLL de VC++), lo incrusta como recurso y lo deja junto al exe. Sin `--engine` el catálogo queda vacío y el launcher no comprueba nada (compilaciones desde fuente, lo que queda anotado en `launcher.log`). |
| Comprobación (`EngineCatalog.Verify`) | Antes de **cada** arranque, tanto la partida como la sonda de mandos: abre cada archivo del catálogo y calcula su hash sobre ese mismo handle. Rechaza también cualquier `*.dll` en `engine\` que no esté catalogada, porque el motor la cargaría. Mensaje en 5 idiomas (`err_integrity`). |
| Bloqueo | Los archivos comprobados quedan abiertos con `FileShare.Read` mientras el launcher conserva el proceso: se pueden leer (el cargador también), pero no escribir, renombrar ni borrar. Así se cierra la ventana entre comprobar y ejecutar. Con «cerrar al jugar» el bloqueo se suelta al salir el launcher, y la imagen del exe ya está mapeada por `CreateProcess`. |
| Empaquetado | `tools/make_package.py` exige `engine-catalog.json` junto al launcher y que coincida exactamente con `engine\` del paquete (`t4native.exe` + `*.dll`). Si no coincide, falla. |

**Límite:** quien pueda escribir en la carpeta del paquete puede sustituir también el launcher. La comprobación protege contra corrupción, extracción incompleta, DLL plantadas y motores ajenos, no contra un atacante con control total de la carpeta.

### Archivos

| Archivo | Cambio |
|---|---|
| `launcher/Core.cs` | `Disc.Sha256(Stream…)`, `Engine.Check()`, `EngineCatalog`, `EngineLock`, `EngineIntegrityException`, `EngineProcess.Hold`. `Start` y `ListGamepads` comprueban antes de lanzar. |
| `launcher/Lang.cs` | Texto `err_integrity` en EN/ES/FR/DE/IT. |
| `launcher/SelfTest.cs` | 6 pruebas nuevas del catálogo. |
| `tools/build_launcher.py` | `--engine`, `--crt` y el recurso `engine-catalog.json`. |
| `tools/make_package.py` | Coincidencia obligatoria entre catálogo y paquete. |
| `CHANGELOG.md` | Entrada en *Unreleased*. |

### Compilación y paquete

- **Launcher:** `build/escudo/launcher/Tekken4Launcher.exe` **bbc25750ce22089cba179f821c101c90549390744206e9f8bee8b948b9353ea9** (195 584 B).
  - `--verify-reproducible`: idéntico en la segunda compilación.
- **Catálogo incrustado:**

  | Archivo | SHA-256 (prefijo) |
  |---|---|
  | t4native.exe | 63ed0b61 |
  | msvcp140.dll | 0f885b50 |
  | msvcp140_atomic_wait.dll | 640b2aef |
  | vcruntime140.dll | d5e4d9a3 |
  | vcruntime140_1.dll | 1f2d41c4 |

- **Compilación sin catálogo** (fuente): compila y el autotest pasa («none (source build)»).
- **Compilador de respaldo** (`csc` de Windows, C# 5): compila.
- **Paquete:** `build/package/Tekken4NativeRecomp-v0.1.0-win64-RECOMPLAUNCHER-INTEGRIDAD.zip` **712fb57ccd3debadf895386461ecd7083d137dc93e8974087ec6b7a0d5af6981** (7 736 162 B).
  - `make_package`: «engine catalog of the launcher matches the packaged engine folder (5 files)».
  - Motor 63ed0b61 sin cambios.
  - No se ha sobrescrito ningún paquete anterior.

### Pruebas

| Prueba | Resultado |
|---|---|
| Autotest con ISO | **29/29 PASS** (23 anteriores + 6 nuevas: archivos válidos, bloqueo de escritura, motor modificado, DLL no catalogada, archivo ausente, catálogo incrustado). |
| `make_package` con un launcher sin catálogo | Falla: «does not match the packaged engine folder». |
| I1 `--prepare` (paquete intacto) | Código 0, «Already built» / «Disc ready» |
| I2 `--game` (intacto) | El motor arranca (ventana «Tekken 4 Native Recomp», log de 14,8 KB). Mientras corre: escribir en `vcruntime140.dll` → rechazado (IOException); renombrar `msvcp140.dll` → rechazado. `launcher.log`: «engine files verified: …» |
| I3 `t4native.exe` con 1 byte añadido | Código 1, `err_integrity (t4native.exe)`. El motor **no** arranca. |
| I4 `version.dll` plantada en `engine\` | Código 1, `err_integrity (version.dll)` |
| I5 `vcruntime140_1.dll` sustituida | Código 1, `err_integrity (vcruntime140_1.dll)` |
| I6 interfaz gráfica | Intacto: «engine files verified», sonda de mandos correcta y cierre con código 0. Modificado: «gamepad detection failed: Un archivo del motor del juego se ha modificado…» (en español, el idioma de Windows), sin lanzar el motor. |
| Defender local | Sin amenazas: launcher bbc25750 y ZIP INTEGRIDAD. |
| `repo_audit.py` | OK |

Las pruebas se hicieron sobre copias en la carpeta temporal de la sesión, con datos aislados. Después se borraron, incluido el ELF extraído.

### Pendiente

- Subir bbc25750 a VirusTotal, con tu confirmación del nuevo hash.
- Commit y push.
- Decidir si se regenera el paquete público.
