# Informe — Operación «Escudo de Acero»: resolución de falsos positivos

Fecha: 2026-12-08. Autor: Claude 1.

**Qué no he hecho:**
- No he modificado ni recompilado ningún binario, ni he cambiado el motor.
- No he subido archivos a ningún servicio.
- No he enviado ninguna solicitud ni he rellenado formularios.
- No he ejecutado `recovery_test` ni campañas.

**Qué he consultado (solo lectura):**
- VirusTotal, buscando por hash.
- La documentación pública de VirusTotal, Elastic, SignPath, Microsoft y Certum.

## 0. Resumen

| Punto | Resultado |
|---|---|
| 1. Archivo que provoca las detecciones | **El ZIP como contenedor** (`6b20b39b…`, 2/67). El motor `t4native.exe` analizado por separado: **0 detecciones**. El launcher: «No security vendors flagged this file», aunque la lista de motores no llegó a cargarse (§1). Las DLL son de Microsoft y están firmadas |
| 2. Solicitudes | Redactadas para Elastic (campos del formulario) y Bkav (correo), en inglés (§3) |
| 3. Canales oficiales | **Elastic**: solo su formulario de Google, que pide iniciar sesión. **Bkav**: `fpreport@bkav.com` (alternativa `bkav@bkav.com`). Ambos salen de la tabla oficial de VirusTotal (§2) |
| 4. CFG y otras protecciones | CET (`/cetcompat`) y HighEntropyVA en el launcher: viables y de riesgo bajo. **CFG: viable en el compilador, pero con un coste sin medir en la ruta caliente del despachador**; necesita una medida A/B antes de activarse. Todo exige recompilar, así que queda propuesto para la v0.1.1 (§4) |
| 5. Firma gratuita | **No hay opción gratuita aplicable al paquete actual.** SignPath Foundation excluye proyectos con componentes propietarios, y el motor contiene código del juego traducido. Las opciones viables son de pago: Certum Open Source (desde unos 69 €) o Azure Artifact Signing (9,99 $/mes, con disponibilidad para particulares en España sin confirmar) (§5) |

**Orden recomendado:**
1. Enviar los dos informes de falso positivo con el hash actual.
2. No recompilar antes de que respondan, porque un binario nuevo tendría otro hash y los informes quedarían obsoletos.
3. Decidir más adelante las protecciones y la firma para la v0.1.1.

## 1. Archivo que provoca las detecciones

| Archivo | SHA-256 | VirusTotal (consulta por hash, 2026-12-08) |
|---|---|---|
| `Tekken4NativeRecomp-v0.1.0-win64.zip` | `6b20b39b44b4bbe465c7f82e40a61a59f0698c3fecbd5d8a72d438766a174676` | **2/67**: Bkav Pro `W32.Malware.2BB76FDA`; Elastic `Malicious (high Confidence)`. Etiquetas `zip`, `contains-pe` |
| `engine/t4native.exe` | `63ed0b61a4e6e52aa2ebbf12ff060dd694a0370563afc166b2ce53b2fc9a8bdb` | **No security vendors flagged this file as malicious**, con 69 entradas *Undetected*. Etiquetas de sandbox: `peexe`, `detect-debug-environment`, `64bits`, `obfuscated` |
| `Tekken4Launcher.exe` | `d17b08f1a8e5b0450e64efacb8380563d3e21723f9192ba3c929e2d57673e42b` | Encabezado: «No security vendors flagged this file as malicious». La lista de motores no se cargó (VirusTotal mostró reCAPTCHA y error 429, y no lo esquivé), así que **no está confirmado motor a motor**. Etiquetas: `detect-debug-environment`, `calls-wmi`, `obfuscated` |
| 4 DLL del runtime de VC++ | (ver `INFORME_SEGURIDAD_V0_1_0.md`) | No consultadas: son idénticas a las del redistribuible de Visual Studio y llevan firma válida de Microsoft |

**Conclusión:** Bkav y Elastic marcan el **ZIP**, no el motor. Lo más probable es que analicen el contenedor con un modelo propio (aprendizaje automático o firma genérica por hash) que no coincide con el veredicto por archivo. El veredicto exacto del launcher motor a motor está pendiente; puedes verlo con tu sesión en VirusTotal.

Sobre las etiquetas de sandbox:
- **`calls-wmi`:** el código del launcher no usa WMI (en `launcher/*.cs` no aparece `System.Management` ni `Win32_`). Es probable que venga del arranque de .NET o WPF, pero no lo he verificado.
- **`detect-debug-environment` y `obfuscated`:** son etiquetas heurísticas de las sandbox. En el motor, `IsDebuggerPresent` procede del CRT de Microsoft (`utility_desktop.cpp:223`). El código no está ofuscado: se genera automáticamente, y eso puede parecerse a código ofuscado para un clasificador.

## 2. Canales oficiales

Fuente: [VirusTotal — False Positive Contacts](https://docs.virustotal.com/docs/false-positive-contacts), tabla de proveedores, consultada el 2026-12-08:

| Proveedor | Canal oficial | Notas |
|---|---|---|
| **Elastic** | [Elastic False Positive Submission Form](https://docs.google.com/forms/d/e/1FAIpQLSfKZOPSPcucmgNR9_j316JnG_qYbJBpti5JSsNxQNQtTHjsxw/viewform), anunciado en [Submitting False Positives](https://discuss.elastic.co/t/submitting-false-positives/232322) | Desde el 2024-06-05 **no aceptan correos**: el formulario es la única vía. Pide iniciar sesión en Google. Dice que no garantiza actuar y que, si actúan, el cambio llega en un mes como máximo |
| **Bkav** | `fpreport@bkav.com` (alternativa `bkav@bkav.com`) | Por correo, con el hash y el enlace de VirusTotal |

[Recomendación de VirusTotal](https://docs.virustotal.com/docs/false-positive-contacts):
1. Pulsar **Reanalyze** por si el proveedor ya ha corregido la detección.
2. Si persiste, escribir al proveedor con el enlace al informe.
3. Si el proveedor la retira y VirusTotal no se actualiza, usar el formulario de falsos positivos de VirusTotal con la prueba de la retirada.

## 3. Solicitudes preparadas (para que las envíes tú)

**Requisito previo:** antes de enviarlas conviene hacer **públicos** los dos repositorios. Si no, los revisores no podrán ver el código fuente que se cita.

### 3.1 Elastic: valores para el formulario

| Campo | Valor |
|---|---|
| Email / Contact Email | *(tu correo; no lo incluyo aquí)* |
| Hash | `6b20b39b44b4bbe465c7f82e40a61a59f0698c3fecbd5d8a72d438766a174676` |
| VirusTotal Link | `https://www.virustotal.com/gui/file/6b20b39b44b4bbe465c7f82e40a61a59f0698c3fecbd5d8a72d438766a174676` |
| Company Name | `Tekken 4 Native Recomp (open-source project, no company)` |
| Contact Name | *(tu nombre)* |
| Company website | `https://github.com/Isaaki87/Tekken4NativeRecomp` |
| Filename | `Tekken4NativeRecomp-v0.1.0-win64.zip` |
| Comment | *(texto siguiente)* |

> This ZIP is the Windows release of Tekken 4 Native Recomp v0.1.0, an open-source (Apache-2.0) static recompilation project: a .NET launcher (Tekken4Launcher.exe, SHA-256 d17b08f1a8e5b0450e64efacb8380563d3e21723f9192ba3c929e2d57673e42b), a native game engine built with clang/SDL3/Vulkan (engine/t4native.exe, SHA-256 63ed0b61a4e6e52aa2ebbf12ff060dd694a0370563afc166b2ce53b2fc9a8bdb, 0 detections on VirusTotal on its own), and the unmodified, Microsoft-signed Visual C++ runtime DLLs. Source code, build scripts and per-file SHA-256 manifest: https://github.com/Isaaki87/Tekken4NativeRecomp (tag v0.1.0). The binaries were rebuilt from the tagged sources and contain no network code, no packer and no persistence. The keyboard hook, raw input, clipboard and process APIs in the import table come from SDL3 and are not used to monitor the user. We believe "Malicious (high Confidence)" on the ZIP is a false positive and would appreciate a review.

### 3.2 Bkav: correo

**Para:** `fpreport@bkav.com`
**Asunto:** `False positive: W32.Malware.2BB76FDA — Tekken4NativeRecomp-v0.1.0-win64.zip`

> Hello,
>
> Bkav Pro detects the following file as W32.Malware.2BB76FDA, which we believe is a false positive:
>
> - File: Tekken4NativeRecomp-v0.1.0-win64.zip
> - SHA-256: 6b20b39b44b4bbe465c7f82e40a61a59f0698c3fecbd5d8a72d438766a174676
> - VirusTotal: https://www.virustotal.com/gui/file/6b20b39b44b4bbe465c7f82e40a61a59f0698c3fecbd5d8a72d438766a174676
>
> It is the Windows release of Tekken 4 Native Recomp v0.1.0, an open-source (Apache-2.0) game recompilation project. Contents:
>
> - Tekken4Launcher.exe (.NET Framework launcher), SHA-256 d17b08f1a8e5b0450e64efacb8380563d3e21723f9192ba3c929e2d57673e42b
> - engine/t4native.exe (native engine: clang, SDL3, Vulkan), SHA-256 63ed0b61a4e6e52aa2ebbf12ff060dd694a0370563afc166b2ce53b2fc9a8bdb — no detections on VirusTotal when scanned on its own
> - Microsoft Visual C++ runtime DLLs, unmodified and Microsoft-signed
>
> The project has no network code, no packer and no persistence. Source code and build scripts: https://github.com/Isaaki87/Tekken4NativeRecomp (tag v0.1.0); every file's SHA-256 is listed in the package manifest.
>
> Could you please review the detection and remove it if confirmed?
>
> Thank you,
> *(nombre)* — Tekken 4 Native Recomp

## 4. CFG y otras protecciones

### Estado actual

Datos de `llvm-readobj` y de la cabecera PE del paquete:

| Protección | Motor | Launcher |
|---|---|---|
| ASLR (`DYNAMICBASE`) | Sí | Sí |
| DEP/NX | Sí | Sí |
| High-Entropy VA | Sí | **No** |
| CFG (`/guard:cf`) | **No** (`GuardCFFunctionCount: 0`) | No aplica de la misma forma (.NET) |
| CET shadow stack (`/cetcompat`) | **No** (no hay entrada en el directorio de depuración) | — |

Toolchain del motor:
- `clang++` 23.1.4 con el driver GNU, objetivo `x86_64-pc-windows-msvc`, enlazado con `lld-link`.
- El launcher se compila con `csc` de .NET Framework 4.8, con `/platform:anycpu` (`tools/build_launcher.py:31`).

### Viabilidad por protección

| Protección | Cómo se activaría | Riesgo para el motor | Coste de rendimiento |
|---|---|---|---|
| **CET shadow stack** (`/cetcompat`) | Opción de `lld-link` (`-Wl,/cetcompat`); no cambia el código generado | Bajo. No hay manipulación de direcciones de retorno en el código del anfitrión: `setjmp`/`longjmp` solo aparecen como emulación de la biblioteca IOP del juego (`iop/libs.cpp:808`), no como C de anfitrión. Las excepciones C++ son compatibles | Prácticamente nulo según el diseño de la protección (las comprobaciones las hace el hardware en CPUs con CET); **sin medir** en este motor |
| **High-Entropy VA en el launcher** | `csc /highentropyva+` | Ninguno conocido | Nulo |
| **CFG** (`/guard:cf`) | `clang -mguard=cf` + `lld-link /guard:cf` | Medio. El despachador de código traducido (`runtime/src/dispatch.cpp:431–470`) salta a las funciones del juego con llamadas de cola indirectas `[[clang::musttail]]` (`mu->function(...)`). Habría que comprobar que clang combina `musttail` con CFG sin errores ni cambios de comportamiento | **Desconocido y potencialmente apreciable.** El motor tiene **9 653 llamadas indirectas** y **3 790 saltos indirectos** en `.text` (recuento estático con `llvm-objdump`). CFG añade una comprobación de mapa de bits a cada llamada indirecta, y el despachador se ejecuta en cada salto dinámico y retorno del juego (ruta caliente). Hace falta una medida A/B antes de activarlo |
| `/guard:ehcont` | `lld-link` | Bajo | Pequeño; sin medir |

**Propuesta** (no ejecutada: implica cambiar el motor, recompilar y medir, que este encargo no permite). Para la v0.1.1, como paso separado y con tu autorización:
1. Activar `/cetcompat` y `/highentropyva+` (launcher), que son de riesgo bajo.
2. Hacer una prueba corta de CFG: compilar con CFG, comprobar la referencia exacta (MATCH) y hacer una A/B de tiempo de fotograma en 4C/4T y 2C/4T.
3. Activar CFG solo si el coste es despreciable.

**Por qué estas protecciones y no otras:** son endurecimiento legítimo que protege al usuario. **No garantizan** que desaparezcan las detecciones del ZIP, y no se proponen con ese fin. Además, cualquier recompilación cambia los hashes, por lo que los informes de §3 deben enviarse **antes** de cambiar los binarios.

## 5. Firma de código: alternativas

| Opción | Coste | ¿Aplicable a este proyecto? |
|---|---|---|
| **[SignPath Foundation](https://signpath.org/terms)** (gratuita para OSS) | Gratis | **No, tal como está.** Sus condiciones exigen que «the project may not contain any proprietary, non open-source component», con licencia OSI para todos los componentes. Además exigen compilación automatizada desde el repositorio, MFA, política de firma pública y que la Fundación figure como editor. El motor contiene código del juego traducido sin licencia libre, que tampoco se puede compilar en CI sin la ISO. El launcher sí se compila en CI, pero el proyecto en su conjunto no cumple la condición de «no proprietary code» |
| **[Certum Open Source Code Signing](https://shop.certum.eu/open-source-code-signing.html)** | Desde unos 69 € (tarjeta y lector) o más en la versión en la nube; validez de 1 año (precios de la tienda de Certum, sin verificar hoy) | **Posible, con reservas.** Se emite a particulares («Open Source Developer»), con verificación de identidad y la web del proyecto. Su uso está pensado para software de código abierto: conviene confirmar con Certum que admite un paquete que incluye código propietario de terceros |
| **[Azure Artifact Signing](https://azure.microsoft.com/pricing/details/artifact-signing/)** (antes Trusted Signing) | 9,99 $/mes (Basic, 5 000 firmas) | **Dudoso para un particular en España.** Una [respuesta en Microsoft Q&A](https://learn.microsoft.com/en-us/answers/questions/5810735/cant-create-a-new-trusted-signing-individual-ident) indica que la validación de particulares estaba limitada a EE. UU. y Canadá; no es una página oficial de condiciones y no lo he confirmado |
| Sigstore / cosign | Gratis | No sirve para Authenticode ni para SmartScreen o los antivirus; solo verifica la procedencia |

**Valoración:**
- No existe una firma gratuita aplicable al paquete actual.
- La opción realista es un certificado OV de particular (Certum OSS el más barato), sujeto a que Certum acepte el contenido.
- La firma ayuda con la reputación (SmartScreen y algunos motores), pero **no garantiza** que Elastic o Bkav retiren una detección del ZIP. Los informes de falso positivo siguen siendo la vía principal.
- Firmar añade una firma, pero no modifica el código.

## 6. Pasos siguientes (decisión tuya)

1. Hacer públicos los repositorios.
2. En VirusTotal, con tu sesión, pulsar *Reanalyze* en el ZIP y comprobar el veredicto del launcher motor a motor.
3. Enviar el formulario de Elastic (§3.1) y el correo a Bkav (§3.2).
4. Decidir si se prepara para la v0.1.1 el endurecimiento (`/cetcompat`, `/highentropyva+`, prueba de CFG con medida A/B) y si se compra un certificado.

Fuentes consultadas: [VirusTotal — False Positive Contacts](https://docs.virustotal.com/docs/false-positive-contacts), [Elastic — Submitting False Positives](https://discuss.elastic.co/t/submitting-false-positives/232322), [Elastic False Positive Submission Form](https://docs.google.com/forms/d/e/1FAIpQLSfKZOPSPcucmgNR9_j316JnG_qYbJBpti5JSsNxQNQtTHjsxw/viewform), [SignPath Foundation — conditions](https://signpath.org/terms), [Certum — Open Source Code Signing](https://shop.certum.eu/open-source-code-signing.html), [Azure Artifact Signing pricing](https://azure.microsoft.com/pricing/details/artifact-signing/), [Microsoft Q&A — individual identity](https://learn.microsoft.com/en-us/answers/questions/5810735/cant-create-a-new-trusted-signing-individual-ident).
