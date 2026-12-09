# Informe — Auditoría de seguridad del paquete v0.1.0 (detecciones de VirusTotal)

Fecha: 2026-12-08. Autor: Claude 1. Solo lectura: no se ha modificado, recompilado ni ejecutado ningún binario del paquete, y no he subido nada a VirusTotal ni a ningún otro servicio. Los scripts de análisis eran temporales y se han borrado.

## 0. Conclusión

**No hay indicios reales de malware.** Todos los hechos comprobables apuntan a un **falso positivo**:
- el ZIP analizado por VirusTotal es exactamente el paquete certificado;
- cada binario sale de una compilación propia trazable o es una DLL de Microsoft con firma válida;
- las dependencias coinciden con sus pines;
- cada API «sensible» del motor procede de SDL3 o del CRT de Microsoft, con su código fuente localizado;
- no hay URL, direcciones IP, red, empaquetado ni cifrado;
- Microsoft Defender no detecta nada.

Las dos detecciones (2/67) son veredictos genéricos o de aprendizaje automático, sin familia de malware asociada. No puedo demostrar con certeza qué características los dispararon, porque esos motores no publican su lógica. §5 enumera las características del paquete que con más probabilidad influyen.

## 1. Identidad del archivo analizado

| Comprobación | Resultado |
|---|---|
| SHA-256 del ZIP local `build/package/Tekken4NativeRecomp-v0.1.0-win64.zip` | `6b20b39b44b4bbe465c7f82e40a61a59f0698c3fecbd5d8a72d438766a174676`; `sha256sum -c` con el `.sha256`: **OK** |
| Informe público de VirusTotal para ese hash (consulta por hash, sin subir nada) | Mismo nombre y tamaño (7,38 MB), **2/67**: **Bkav Pro** `W32.Malware.2BB76FDA` y **Elastic** `Malicious (high Confidence)`; el resto *Undetected* (p. ej. Acronis Static ML, AhnLab-V3, AliCloud, ALYac, Antiy-AVL…) |
| ¿Es el paquete certificado? | **Sí**: el hash del ZIP analizado coincide con el del paquete generado y verificado en `INFORME_BINARIOS_V0_1_0.md` §7 |

La consulta por hash del motor (`63ed0b61…`) en VirusTotal no devolvió un informe propio (la página quedó en «Analysing file»). No dispongo, por tanto, del veredicto por archivo interno. No he subido archivos para obtenerlo.

## 2. Verificación individual

Las 18 entradas del manifiesto coinciden con su SHA-256 dentro del ZIP y con la carpeta del paquete.

| Archivo | SHA-256 (prefijo) | Procedencia comprobada | Firma |
|---|---|---|---|
| `engine/t4native.exe` | `63ed0b61` | Idéntico a `build/v010/bin/t4native.exe`, compilado desde la fuente de la etiqueta `v0.1.0`. Solo difiere del motor certificado anterior en la fecha de enlazado (2 bytes) | Sin firmar |
| `Tekken4Launcher.exe` | `d17b08f1` | Idéntico a `build/v010/launcher/Tekken4Launcher.exe`, compilado desde la etiqueta; autoprueba PASS | Sin firmar |
| `engine/msvcp140.dll` | `0f885b50` | Idéntico byte a byte al de `VS 2022 BuildTools\VC\Redist\MSVC\14.44.35112\x64\Microsoft.VC143.CRT` | **Válida**, Microsoft Windows |
| `engine/msvcp140_atomic_wait.dll` | `640b2aef` | Ídem | **Válida**, Microsoft Windows Software Compatibility Publisher |
| `engine/vcruntime140.dll` | `d5e4d9a3` | Ídem | **Válida**, Microsoft Windows |
| `engine/vcruntime140_1.dll` | `1f2d41c4` | Ídem | **Válida**, Microsoft Windows |
| Textos y licencias (12) | según `manifest.json` | Generados o copiados por `tools/make_package.py` | — |

**Microsoft Defender** (firmas 1.463.660.0, `MpCmdRun -Scan -ScanType 3 -DisableRemediation`) sobre el ZIP y sobre la carpeta descomprimida: *found no threats*.

## 3. Dependencias

| Dependencia | Pin (`deps.lock.json`) | Estado local |
|---|---|---|
| ps2-web-recomp | `d8a0a452`, remoto `snuri00/ps2-web-recomp` | HEAD = pin; remoto = lock. Para comprobar sus 27 archivos modificados, reconstruí la serie en una carpeta temporal (`git archive` del pin + los 18 parches de `patches/`): coincide **exactamente** con el árbol local (solo difieren los finales de línea). No hay cambios fuera de los parches fijados |
| SDL3 | `4efb4a0d`, remoto `libsdl-org/SDL` | HEAD = pin, remoto = lock, sin cambios locales. Enlazado estáticamente |
| Vulkan-Headers | pin del lock, remoto `KhronosGroup` | HEAD = pin, remoto = lock, sin cambios locales |
| glslang 16.7.0 | SHA-256 de la descarga | Solo herramienta de compilación de shaders, no se enlaza en el motor. El ZIP descargado ya no está en `deps/_downloads`, así que su hash no se ha podido recomprobar ahora (`fetch_deps.py` lo verificó al descargarlo) |
| IronGS (submódulo) | `3cd71b5` | HEAD = pin, sin cambios locales; remoto `Isaaki87/IronGS`, base `moesuito/coregs @ 7b9a763c` |
| Parches | hashes en `deps.lock.json` | `repo_audit.py`: 18 parches fijados OK |

## 4. Análisis estático de los binarios

### Motor `t4native.exe` (583 funciones importadas)

- **Secciones:**
  - `.text` 16,6 MB RX, entropía 6,28 (código normal);
  - `.rdata` 4,60;
  - `.data` 0,11 MB en disco y 40,7 MB virtuales (la RAM emulada de la PS2, sin inicializar);
  - `.rsrc` 7,91 (el icono comprimido).
- **Sin empaquetado:** no hay secciones ejecutables y escribibles a la vez, ni secciones de alta entropía sospechosas, ni ningún packer.
- **Mitigaciones:** ASLR, DEP/NX y High-Entropy VA activados; CFG no.
- **Cadenas:** ninguna URL salvo el espacio de nombres XML del manifiesto de Windows (`schemas.microsoft.com`). La única IP aparente es `0.1.0.0`, que es la versión.
- **Sin red:** no importa sockets, WinINet, WinHTTP ni descargas.

Importaciones que suelen pesar en las heurísticas, todas con su origen localizado en el código fuente:

| API | Origen | Uso |
|---|---|---|
| `SetWindowsHookExW` (WH_KEYBOARD_LL) | SDL3 `src/video/windows/SDL_windowswindow.c:1467` (`WIN_GrabKeyboard`) | Solo se instala si se pide captura de teclado. El motor nunca la pide: no hay `SDL_SetWindowKeyboardGrab` ni `SDL_HINT_KEYBOARD_GRAB` en `native/` |
| `GetAsyncKeyState`, `GetKeyState`, `RegisterRawInputDevices`, `GetRawInputData` | SDL3 `SDL_windowsevents.c`, `SDL_windowsmouse.c`, `SDL_windowsrawinput.c`, `SDL_rawinputjoystick.c` | Teclado, ratón y mandos del juego |
| `GetClipboardData`, `SetClipboardData` | SDL3 `SDL_windowsclipboard.c` | API de portapapeles de SDL; el motor no la usa |
| `CreateProcessW` | SDL3 `src/process/windows/SDL_windowsprocess.c` | API `SDL_CreateProcess`; el motor no la usa |
| `ShellExecuteW` | SDL3 `src/misc/windows/SDL_sysurl.c` | `SDL_OpenURL`; el motor no la usa |
| `SetupDiGetClassDevsA`, `DeviceIoControl` | SDL3 `SDL_windowsevents.c`, `hidapi/windows/hid.c` | Enumeración de dispositivos HID (mandos) |
| `RegOpenKeyExW` (solo lectura) | SDL3 `SDL_windows.c`, `SDL_windowsmouse.c`, `SDL_windowsvideo.c` | Nombres de dispositivos y ajustes del sistema; el motor no escribe en el registro (no importa `RegSetValue` ni `RegCreateKey`) |
| `LoadLibrary*`, `GetProcAddress` | SDL3 `SDL_sysloadso.c` y otros; cargador Vulkan de IronGS | Carga dinámica de `vulkan-1.dll` y de módulos del sistema |
| `AddVectoredExceptionHandler` | SDL3 `src/thread/windows/SDL_systhread.c` | Nombrar hilos para el depurador |
| `IsDebuggerPresent`, `SetUnhandledExceptionFilter` | CRT de MSVC `vcruntime/utility_desktop.cpp:101,223` | Arranque estándar del CRT; no es anti-depuración |
| `timeBeginPeriod`, `SetThreadPriority` | SDL3 `SDL_timer.c`; `native/sampler.cpp`; pacer | Temporización de fotogramas |

### Launcher `Tekken4Launcher.exe` (.NET Framework 4.8)

- Única importación nativa: `mscoree.dll`. Entropía de `.text` 6,35, sin URL, sin red y sin acceso al registro en el código (`launcher/*.cs`).
- Arranca el motor como proceso hijo:
  - mediante P/Invoke `CreateProcess` con identificadores heredables, para redirigir la salida a los registros (`launcher/Core.cs:440–480`);
  - con `CreateNoWindow = true` para listar mandos (`Core.cs:394`, `T4_LIST_GAMEPADS`).
- Usa `explorer.exe` para abrir las carpetas de datos y registros (`UI.cs:400–402`).
- Lee la ISO elegida por el usuario y escribe en `%LOCALAPPDATA%\Tekken4NativeRecomp` (o en `user\` en modo portátil).

## 5. Qué puede explicar las detecciones

Las características comprobadas que más probablemente pesan en motores heurísticos o de aprendizaje automático son estas. Son hipótesis, no lo he verificado con los propios proveedores:

1. **Binarios sin firmar, recién compilados y sin reputación** (hash nuevo, primera aparición pública).
2. **Combinación de APIs típica de entrada de usuario y procesos**: enganche de teclado de bajo nivel, `GetAsyncKeyState`, raw input, portapapeles, `CreateProcessW` y `ShellExecuteW`. Vienen todas de SDL3 y casi no se usan, pero un modelo estático solo ve las importaciones.
3. **Lanzador .NET que crea un proceso hijo oculto con salida redirigida**, un patrón que también usan los *droppers*.
4. **Motor grande (19,7 MB) con 40 MB de `.data` virtual** y código generado automáticamente, que no se parece a los binarios habituales.
5. **ZIP con PE dentro** (`contains-pe`), lo que activa el análisis de ejecutables empaquetados.

Sobre los dos motores:
- **Elastic:** `Malicious (high Confidence)` es la etiqueta de su modelo estático de aprendizaje automático.
- **Bkav Pro:** `W32.Malware.2BB76FDA` es un nombre genérico derivado de un hash.

Ninguna de las dos nombra una familia ni un comportamiento concreto. Los otros 65 motores, incluidos otros clasificadores estáticos como Acronis Static ML, no detectan nada, y Defender local tampoco.

## 6. Recomendaciones (sin modificar los ejecutables para eludir detecciones)

1. **Notificar el falso positivo** a Elastic y a Bkav, con el hash del ZIP y de los archivos internos, el enlace al código fuente y `PROVENANCE.md`. Tienen que enviarlo los responsables del proyecto. Yo no lo he enviado.
2. **Publicar los SHA-256** de cada archivo (ya están en `manifest.json` y en las notas de la Release) y explicar en la Release que el paquete tiene esta detección conocida y está auditado.
3. **Firma de código** (opcional, decisión tuya). Firmar con un certificado Authenticode no altera el código y suele reducir las detecciones por reputación. Requiere un certificado de pago y no es un cambio para eludir nada.
4. No cambiar el contenido de los binarios por motivos antivirus, como pediste.

## 7. Límites de esta auditoría

- No he ejecutado los binarios en un entorno aislado de análisis dinámico. El comportamiento se ha deducido del código fuente y del análisis estático.
- No he obtenido el veredicto por archivo interno en VirusTotal ni la explicación de los dos proveedores.
- La reproducibilidad del motor solo está verificada en el árbol de desarrollo, no en una máquina limpia (`recovery_test` no se ha ejecutado).
