# Escudo de Acero: comparativa de launchers, Tekken Tag frente a Tekken 4

- **Fecha:** 2026-12-09
- **Tipo:** auditoría de solo lectura.
- **Sin cambios en:** código, motor, IronGS, EE y VU. Sin `recovery_test`. No se ha publicado ni subido nada: VirusTotal se consultó solo por hash.

## 0. Conclusión

1. **El código no explica la diferencia.** El launcher de Tekken Tag distribuido (v0.2.1, `d566e81b…`, **0/69**) es *más* complejo y tiene *más* superficie que el de Tekken 4 v0.1.0 (`d17b08f1…`, ahora **8/70**):
   - consulta de actualizaciones por red;
   - creación de ZIP;
   - XInput;
   - reflexión en sus pruebas;
   - el mismo patrón `CreateProcess` con herencia de handles.

   Ningún rasgo de comportamiento que tenga solo el launcher de Tekken 4 justifica sus detecciones.
2. **Las detecciones de Tekken 4 son de reputación y aprendizaje automático.** 6 de las 8 lo declaran (`!ml`, `.ml`, `ml.score`, `Static ML`, `confidence_60%`, `Generic.ml`) y las otras 2 son genéricas. En las sandbox no hay comportamiento malicioso.
3. **Diferencias estáticas observables** que estos modelos suelen ponderar. Son una hipótesis, no algo demostrado, porque los fabricantes no publican sus rasgos:

   | Rasgo | Tekken Tag | Tekken 4 |
   |---|---|---|
   | Información de versión (producto, descripción, empresa, versión) | Completa | Vacía, `File Version 0.0.0.0` |
   | Formato | PE64 (`/platform:x64`) | PE32 AnyCPU |
   | Fecha del análisis | 2026-12-05, sin reanalizar | 2026-12-08, reanalizado el 2026-12-09 (de 5 a 8 motores) |

4. **El resultado de Tekken Tag es una foto de hace 4 días.** No hay garantía de que un reanálisis hoy siga dando 0. Tampoco se sabe qué control aplica exactamente RecompLauncher: no está documentado en lo revisado.
5. **Defectos reales en los dos.** El de handles ya está corregido en el launcher nuevo de Tekken 4 (`b9104d3d`, informe de resolución final). Tekken Tag conserva tres defectos menores (§6). A Tekken 4 le falta la verificación de integridad del motor que Tekken Tag sí hace.

## 1. Versiones exactas comparadas

| | Tekken Tag v0.2.1 (distribuido) | Tekken Tag v0.2.0 | Tekken 4 v0.1.0 (distribuido) | Tekken 4 nuevo (no distribuido) |
|---|---|---|---|---|
| Archivo | `Launcher.exe` | `Launcher.exe` | `Tekken4Launcher.exe` | `Tekken4Launcher.exe` |
| SHA-256 | d566e81bc72174bbc804bf0e10cacdf664909d506a9db68e2d6f06186cb8deb8 | 37fa214d7983374dab72b4f8b9cf259c43d68ccbfc35e36bae2f08fbbbf96473 | d17b08f1a8e5b0450e64efacb8380563d3e21723f9192ba3c929e2d57673e42b | b9104d3d63cc6ad9f2dfa09365beb2789fd5410eef228db9f40e43e2b9de1203 |
| Tamaño | 159 744 B | — | 188 416 B | 189 440 B |
| ZIP | 7bfa95d8… | e193ccd8… | 6b20b39b… | ce56a297… (ESCUDO, privado) |

Procedencia:
- **Tekken Tag v0.2.1:** es la Release «Latest» de `Isaaki87/TekkenTagNativeRecomp`, publicada el 2026-12-05. El *digest* del asset que da la API de GitHub es 7bfa95d8…, idéntico al ZIP local `outputs/cierre_v021/paquete/`.
- **Fuentes de Tekken Tag:** `source/TekkenTagNativeRecomp-v0.2.1-launcher-source.zip`, incluido en el propio paquete.
- **Fuentes de Tekken 4:** etiqueta v0.1.0 y árbol de trabajo actual.

## 2. Arquitectura, lenguaje, compilador y dependencias

| Aspecto | Tekken Tag v0.2.1 | Tekken 4 v0.1.0 |
|---|---|---|
| Lenguaje y UI | C# 5, WPF (y `System.Windows.Forms`) | C# 5, WPF |
| Runtime | .NET Framework 4.8 (`Launcher.exe.config` con `supportedRuntime` y conmutadores de rutas largas) | .NET Framework 4.8, sin `.config` |
| Compilador | `csc` de .NET Framework (`launcher/build.ps1`), **`/platform:x64`** | `csc` de .NET Framework (`tools/build_launcher.py`), **`/platform:anycpu`** |
| Reproducible | No | No (el nuevo sí: Roslyn `/deterministic`) |
| Referencias | System, Core, Serialization, IO.Compression (+FileSystem), Xaml, Windows.Forms, WPF | System, Core, Serialization, Xaml, WPF |
| Código de terceros | Ninguno | Ninguno |
| Recursos incrustados | `engines.json` (catálogo con SHA-256 del motor y las DLL), icono | Icono |
| Información de versión | AssemblyTitle, Product, Company «Native Recomp project», File/Informational version 0.1.0.2 / 0.1.0-RC2 | Ninguna (el nuevo sí) |
| Manifiesto | `asInvoker`, PerMonitorV2, `longPathAware` | `asInvoker`, PerMonitorV2 |
| Cabecera PE | PE64, DYNAMIC_BASE, NX, sin HIGH_ENTROPY_VA | PE32, DYNAMIC_BASE, NX, sin HIGH_ENTROPY_VA (el nuevo sí) |
| Fuente | 6 ficheros, ~104 KB (Core, UI, Updates, RecompLauncherIntegration, Tests, Rc2Tests) | 4 ficheros, ~89 KB (Core, UI, Lang, SelfTest) |

## 3. BAT y ejecución directa

- **Ningún paquete contiene `.bat`, `.cmd` ni PowerShell.** Ninguno de los dos launchers invoca `cmd.exe` ni `powershell`.
- `build/jugar.cmd` de Tekken 4 existe solo en el árbol de desarrollo y no se distribuye.

| | Tekken Tag | Tekken 4 |
|---|---|---|
| Modos de RecompLauncher | `--rl-prepare` / `--rl-play`, con `--data-root {data}` y ajustes como argumentos `--rl-*` validados contra una lista blanca (`RecompLauncherIntegration.cs`) | `--prepare` / `--game=` (árbol de trabajo, sin publicar). Ajustes por `{data}/settings.json` |
| Marca de preparado | `{data}/recomplauncher-ready-v1` + `Installation/resources/game.elf` | `{data}/cache/SCES_508.78` |
| Datos | `RECOMPLAUNCHER_DATA` o `--data-root` | `RECOMPLAUNCHER_DATA` |
| Formato de errores | `wrong-input game …`, `progress x …` | Igual |

## 4. APIs de Windows y gestión de procesos, permisos y handles

| Uso | Tekken Tag v0.2.1 | Tekken 4 v0.1.0 |
|---|---|---|
| P/Invoke | CreateFile, **CreateProcess**, CloseHandle, WaitForSingleObject, GetExitCodeProcess, GetShortPathName, `xinput1_4!XInputGetState` | CreateFile, **CreateProcess**, CloseHandle, WaitForSingleObject, GetExitCodeProcess |
| Arranque del motor | `CreateProcess(..., bInheritHandles=TRUE, 0x08000400)`: hereda **todos** los handles heredables. Además abre la ISO con `FileShare.Inheritable` durante el lanzamiento | Mismo patrón y mismas banderas. Hereda todos los handles heredables (demostrado en el informe de resolución) |
| Otros procesos | `Process.Start(UseShellExecute)` para README, licencias y página de la Release (esta última solo si `TrustedPage`: https, github.com, este repositorio). **`notepad.exe` con `UseShellExecute=false`** como respaldo | `Process.Start` del motor para listar mandos (hereda handles); `explorer.exe` por nombre |
| Red | **Sí**: `HttpWebRequest` a la API de GitHub para buscar actualizaciones, solo a petición del usuario. Sin redirecciones, límite de 1 MiB, 15 s | No |
| Reflexión en el exe | `Rc2Tests`: `GetMethod("Play", NonPublic)` + `Invoke` | `SelfTest`: `GetMethod("KeyName", NonPublic)` + `Invoke` |
| Registro, persistencia, elevación | No, no, no (`asInvoker`) | No, no, no (`asInvoker`) |
| Entorno | Lista de variables construida por el plan de arranque (`PS2_SCALE` y otras) | Copia del entorno sin `T4_*`, `PS2_*` ni `COREGS_*`, más `T4_CONFIG` y `T4_GS` |

**Conclusión de esta sección:** en APIs y procesos, el launcher de Tekken Tag expone *más* y no menos. Ningún rasgo de comportamiento exclusivo del de Tekken 4 explica las detecciones.

## 5. Extracción de archivos y gestión de la ISO

| | Tekken Tag | Tekken 4 |
|---|---|---|
| Lector ISO9660 | Propio y acotado: PVD, directorio raíz ≤ 8 MiB, extensiones dentro de la imagen | Propio y acotado: PVD, raíz ≤ 1 MiB, lecturas comprobadas contra la longitud |
| Identidad | Serie SLUS-20001 v2.00, tamaño y SHA-256 completo | BOOT2, VER, VMODE, tamaño y SHA-256 completo; LBA y tamaño exactos del ELF |
| Extracción | Solo `game.elf`, a una carpeta `staging-<guid>` que luego se mueve; se comprueba el hash | Solo `SCES_508.78`, como `.part` que luego se mueve; se comprueba el hash |
| Defensas de rutas | `Files.Child` (contra recorrido de rutas y rutas absolutas), `Files.NoLinks` (rechaza puntos de reanálisis), `GetShortPathName` para rutas Unicode | Rutas fijas bajo la carpeta de datos; sin comprobación de enlaces |
| Integridad del motor | **Sí**: `CheckEngine` compara el SHA-256 de `TekkenTag.exe` y de cada DLL con `engines.json` antes de arrancar | **No**: solo comprueba que el archivo exista |
| Otros archivos | ZIP de diagnóstico con logs filtrados, copias y restauración de tarjeta | Copias de tarjeta (5) y logs |

## 6. Complejidad, superficie y defectos

| # | Defecto o diferencia | Tekken Tag | Tekken 4 | Valoración |
|---|---|---|---|---|
| D1 | Herencia de todos los handles al motor | Presente | Presente en v0.1.0; corregido en b9104d3d | Defecto real en ambos (gravedad media-baja) |
| D2 | `notepad.exe` por ruta de búsqueda con `CreateProcess` (`UseShellExecute=false`): busca primero en la carpeta del launcher | Presente | — | Defecto real menor (plantado de binario), solo en Tekken Tag |
| D3 | Motor buscado fuera del paquete (`..\runtime`) | — | Presente en v0.1.0; corregido | Defecto real, solo en Tekken 4 |
| D4 | Reflexión sobre miembros privados en el exe distribuido | `Rc2Tests` | `SelfTest`; eliminado en b9104d3d | Innecesario en ambos |
| D5 | Sin verificación de hash del motor y las DLL | — (Tekken Tag verifica) | Ausente en v0.1.0 y b9104d3d; **añadida en bbc25750** (2026-12-09) | Corregido en Tekken 4: ver el informe de resolución final, §10 |
| D6 | Sin comprobación de enlaces ni recorrido de rutas | Protegido | Rutas fijas; riesgo bajo | Diferencia aceptable |
| D7 | Red (actualizaciones) | Presente, acotada y opcional | Ausente | Diferencia justificada; más superficie en Tekken Tag |
| D8 | Información de versión | Sí | No (b9104d3d: sí) | Trazabilidad |
| D9 | x64 frente a AnyCPU | x64 | AnyCPU | Justificable: el motor es solo x64 |
| D10 | HIGH_ENTROPY_VA | No | No (b9104d3d: sí) | Endurecimiento |

**Medida aproximada de superficie** (ver §4): Tekken Tag tiene más P/Invoke (7 frente a 5), más formas de lanzar procesos, red, ZIP, más código (~104 KB frente a ~89 KB) y más pruebas incluidas en el exe.

## 7. Resultados antivirus (VirusTotal, consulta por hash, 2026-12-09)

| Archivo | Resultado | Último análisis | Detecciones |
|---|---|---|---|
| Tekken Tag `Launcher.exe` v0.2.1 (d566e81b) | **0/69** | 2026-12-05 12:11 UTC (único) | — |
| Tekken Tag `Launcher.exe` v0.2.0 (37fa214d) | **0/69** | hace 4 días | — |
| Tekken Tag ZIP v0.2.1 (7bfa95d8) | **0/67** | hace 4 días | — |
| Tekken Tag ZIP v0.2.0 (e193ccd8) | **0/67** | hace 4 días | — |
| Tekken 4 `Tekken4Launcher.exe` v0.1.0 (d17b08f1) | **8/70** | **2026-12-09 22:26 UTC** (reanálisis) | Ver detalle abajo |
| Tekken 4 ZIP v0.1.0 (6b20b39b) | **2/67** | hace 1 día | Bkav Pro `W32.Malware.2BB76FDA`; Elastic `Malicious (high Confidence)` |
| Tekken 4 launcher nuevo (b9104d3d) | No analizado | — | Subida autorizada pero no realizada (Chrome no conectado) |

Detecciones exactas de d17b08f1 a 2026-12-09:
- Bkav Pro: `W32.Malware.2BB76FDA`
- CrowdStrike Falcon: `Win/malicious_confidence_60% (W)`
- Elastic: `Malicious (high Confidence)`
- Kingsoft: `Malware.kb.c.900`
- Microsoft: `Trojan:Win32/Wacatac.B!ml`
- Palo Alto Networks: `Generic.ml`
- SecureAge: `Malicious`
- Trapmine: `Malicious.moderate.ml.score`

Antes del reanálisis eran 5/69; CrowdStrike, Kingsoft y Palo Alto son nuevos.

**Etiquetas de VirusTotal:**
- Tekken Tag: `peexe 64bits assembly`.
- Tekken 4: `peexe calls-wmi assembly detect-debug-environment obfuscated`.

Las etiquetas de comportamiento de Tekken 4 proceden de las sandbox. `detect-debug-environment` corresponde a `IsDebuggerPresent` y `UnhandledExceptionFilter` del runtime .NET. El código no usa WMI ni está ofuscado (informe de resolución, §1). Que Tekken Tag no tenga etiquetas de comportamiento puede deberse a que su análisis en sandbox fue distinto o no generó esas firmas. No se ha podido comparar con el mismo instante.

**Límites:**
- Los análisis no son del mismo día.
- Varios fabricantes con aprendizaje automático (CrowdStrike, Microsoft, Palo Alto) cambian de veredicto con la reputación y la prevalencia. Además, un archivo que ya marcan otros motores tiende a acumular detecciones.
- Un reanálisis de Tekken Tag hoy podría dar otro resultado. No se ha pedido porque requiere una acción sobre el servicio que no estaba en el encargo.

## 8. Diferencias justificadas y recomendaciones

**Justificadas:**
- Tekken Tag tiene red y diagnóstico ZIP por diseño del producto.
- Tekken 4 usa rutas fijas, así que necesita menos defensas de rutas.
- El modo de RecompLauncher usa argumentos en Tekken Tag y un fichero de ajustes en Tekken 4.

**Recomendaciones.** Ninguna tiene como fin eludir antivirus. Todas requieren tu aprobación, y no se ha aplicado ninguna en esta auditoría.

1. **Tekken 4 (hecho el 2026-12-09, launcher bbc25750):** verificar el SHA-256 de `engine\t4native.exe` y de las DLL antes de arrancar, como hace `CheckEngine` en Tekken Tag (D5). Mejora la integridad real del paquete.
2. **Tekken 4:** valorar `/platform:x64` (D9). Es coherente con un motor solo x64 y con Tekken Tag, y no cambia funciones. Si se aplica, sería por coherencia técnica, no por las detecciones.
3. **Tekken Tag** (fuera del alcance actual, que prohíbe trabajar en Tekken Tag; queda solo anotado):
   - D1: lista explícita de handles.
   - D2: `notepad.exe` desde la carpeta del sistema o con `UseShellExecute`.
   - D4: sacar `Rc2Tests` del exe distribuido o quitar la reflexión.
4. **Medir y no suponer:**
   - Subir b9104d3d a VirusTotal (ya autorizado; pendiente de conectar Chrome).
   - Comparar en el mismo día con un reanálisis de d566e81b, si lo autorizas.
5. **Falsos positivos:** las solicitudes del informe de resolución (§7) deben añadir CrowdStrike, Kingsoft y Palo Alto Networks. Sus canales hay que confirmarlos en la tabla oficial de VirusTotal antes de enviar.
6. **Firma de código:** sigue siendo la medida de reputación más eficaz para ambos proyectos. Ninguno de los dos está firmado.

## 9. Restricciones

- Sin modificaciones de código en ningún proyecto.
- Sin tocar motor, IronGS, EE ni VU.
- Sin `recovery_test`.
- Sin publicaciones ni subidas.
- Las fuentes de Tekken Tag se extrajeron a la carpeta temporal de la sesión para leerlas y se borraron después.
