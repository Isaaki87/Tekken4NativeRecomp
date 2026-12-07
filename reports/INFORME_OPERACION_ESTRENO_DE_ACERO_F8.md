# Informe — Operación «Estreno de Acero» (F8): candidata pública v0.1.0

Operación Puño de Acero, Tekken 4 Native Recomp. Fechas: 2026-12-07 y 2026-12-08. Autor: Claude 1.

**Marcas:**
- [V]: demostrado con los datos medidos.
- [H]: hipótesis compatible con los datos, no demostrada.
- [U]: pendiente de la prueba física del usuario.

## 0. Veredicto

**v0.1.0-rc2: GO técnico en laboratorio**, condicionado a la validación física del usuario (§10).
- La RC1 entregada el 2026-12-07 tenía un **defecto bloqueante de audio**, detectado por el usuario en su prueba física: no se oían golpes ni efectos. Está resuelto en la RC2 (§2).
- **No se ha publicado la versión definitiva y los repositorios siguen privados.** La publicación queda pendiente de autorización expresa del usuario.
- F9 no se ha iniciado y no está autorizada.

| Paquete PRIVADO (no distribuir) | Bytes | SHA-256 |
|---|---:|---|
| `build/package/Tekken4NativeRecomp-v0.1.0-rc2-win64-PRIVADO.zip` (motor `b38fdf93…`, launcher `8875273a…`, desde `67a083e`) | 7 409 647 | `9d7c23d0ae0d98f0ddc6f7ad6f18b03b9850bd3cb71c91685e7355a681dc1a35` |
| RC1 (sustituida, con el defecto de audio) | 7 408 723 | `11836a91e05c8339a800dbb9ca2054128e0418ccf89106335ab0b31b48c633e3` |

## 1. Cambios de F8

| Área | Cambio | Decisión |
|---|---|---|
| Arranque | Progresivo 480p a 60 Hz determinista por la máquina de estados del propio selector de vídeo del juego | D-F8-2 |
| Idioma | Parche 0014 del runtime (`osd_language`); clave `language` y `T4_LANGUAGE` del host; 5 idiomas del disco | D-F8-1 |
| Controles | Teclas por nombre (distribución del usuario), botones del mando por nombre SDL3, `T4_LIST_GAMEPADS` | D-F8-3 |
| Launcher | `launcher/` propio (C# 5/WPF, sin dependencias) | D-F8-3 |
| Icono y recursos | `t4.ico` propio; VERSIONINFO 0.1.0; manifiesto UTF-8 del motor | D-F8-4 |
| Paquete, auditoría y CI | `make_package.py`, `repo_audit.py`, `.github/workflows/ci.yml`; `recovery_test` incluye launcher y auditoría | D-F8-5 |
| **Audio** | **Parche 0015 del runtime: fin de las muestras sin repetición y ENDX** | **D-F8-7** |
| Referencias | Renovadas tras el parche 0015 (§2.5) | D-F8-7 |
| Herramientas | `run_diag`: `T4_DIAG_ENGINE` para A/B con otro motor | — |

No se han modificado Tekken Tag, IronRender ni IronGS. Las optimizaciones de F7 siguen activas: AOT de VU1, hilo GS, G1 y E1.

## 2. Defecto de audio: «no se oyen golpes ni efectos»

### 2.1 Reproducción en laboratorio [V]
- Capturas de audio (`PS2_DUMP_AUDIO`), niveles por bus (`PS2_SPU2_LEVELS`) y traza de registros de la SPU2 (`PS2_TRACE_SPU2`) en las rutas 480p, `combat_paul`, `combat_full` (230 s) y Practice con J1 atacando durante 3 minutos.
- La música **no** llega por ADMA (energía de entrada 0). Se toca con voces de la SPU2 en bucle (núcleo 1, voces 16, 17 y 20–23, más una pareja de *streams*).
- **Patrón anómalo:** el driver del IOP hacía key-on de cada voz una sola vez, recorriéndolas en orden (núcleo 0: voces 0 → 22; núcleo 1: 0 → 11), casi sin key-off. Al terminar, solo seguían vivas las 8 voces en bucle; todas las demás estaban apagadas con **ENDX = 0**.
- Volúmenes del juego (Options → Sound Options, capturado): Speaker Output **Stereo**, BGM Volume **10**, SE Volume **10**, sus valores por defecto. No es un problema de volumen.

### 2.2 F7 frente a F8: defecto anterior, no regresión [V]
- El motor de F7.9 (kit `60ee2810…`), en la misma ruta y con la misma traza, da el mismo patrón: 23 y 14 key-ons, 8 voces vivas.
- La SPU2 no ha cambiado desde el parche 0004 (F6). Ningún parche de F7 ni de F8 la toca hasta el 0015.
- El defecto existe desde que hay audio (F6).

### 2.3 Auditoría SPU2 y causa raíz [V]
Revisados en `runtime/src/iop/spu2.cpp`:
- **Voces:** ADSR, volúmenes fijos y de barrido.
- **KON/KOFF:** `0x1A0`–`0x1A6`.
- **ADPCM:** filtros, desplazamiento y banderas de bloque.
- **Mezcla:** buses seco y húmedo, reverberación y EVOL.
- **Encaminamiento:** MMIX (núcleo 0 `0x0FF0`, núcleo 1 `0x0FFC`), AVOL/BVOL, salida del núcleo 0 hacia el núcleo 1. El encaminamiento es correcto.

El fallo está en la secuencia ADPCM:
1. El runtime decodifica cada bloque de 28 muestras **un bloque por adelantado**.
2. Al decodificar por adelantado el último bloque de una muestra *one-shot* (marca de fin sin repetición), ponía la voz en Release con ENVX = 0 en ese mismo instante, **antes de reproducir ese bloque**.
3. La voz se apagaba sin pasar por el cambio de bloque, que es donde se pone ENDX. Así, **ENDX nunca se ponía para un efecto terminado**. En las muestras en bucle (la música) sí se ponía, por eso la música sonaba bien.
4. El driver de sonido de Tekken 4 espera ENDX para reutilizar una voz. En la ruta Arcade, 30 voces quedaron perdidas tras un solo uso.
5. Los efectos siguientes se concentraban en las 3 o 4 voces que el driver aún tenía libres (núcleo 1 voz 10: 112 key-ons; núcleo 0 voces 3 y 4) y **se cortaban unos a otros**: cada golpe interrumpía el sonido anterior, normalmente en ≈0,2 s.

### 2.4 Corrección (parche 0015, SHA-256 `1094a089…e781` en `deps.lock.json`) [V]
- La marca de fin de un bloque tiene efecto **cuando el bloque ya se ha reproducido**, como en el hardware (psx-spx, banderas ADPCM: tras el bloque con fin se salta a la dirección de bucle; sin repetición, Release con nivel 0).
- En ese momento se pone ENDX. Si no hay repetición, la voz pasa a Release con nivel 0.
- No se añaden ni se sustituyen sonidos. No cambian volúmenes, mezcla, muestras ni el driver del juego.
- Diagnósticos (desactivados por defecto):

| Variable | Qué hace |
|---|---|
| `PS2_SPU2_LEGACY_END=1` | Comportamiento anterior en el mismo binario: su WAV es **idéntico byte a byte** al de la RC1 |
| `PS2_SPU2_VOICE_STATS=1` | Por voz: key-ons, cortes, ENDX, muestras y energía |
| `PS2_SPU2_KEYON_LOG=1` | Key-ons con la hora del IOP |

### 2.5 Certificación del audio [V salvo [U]]

**Ruta Arcade completa** (`combat_full`, 230 s: arranque, menús, combate, Game Over y récords):

| Fase | Key-ons | Cortados antes | Cortados después |
|---|---:|---:|---:|
| Arranque y menús (0–34 s) | 23 | 1 (4,3 %) | 1 (4,3 %) |
| Combate arcade (34–218 s) | 200 | **53 (26,5 %)** | **1 (0,5 %)** |
| Game Over y récords | 1 | 0 | 0 |

- Las mismas 54 muestras pedidas antes y después: no hay sonidos nuevos ni sustituidos.
- Las voces de música tienen **la misma energía** antes y después.

**Practice con J1 atacando durante 3 minutos** (≈1 030 key-ons de efecto):

| | Antes | Después |
|---|---:|---:|
| Voces usadas para efectos | 3 (más ≈25 usadas una vez y perdidas) | 9, recicladas |
| Efectos cortados mientras sonaban | **600 (58 %)**; voz 3: 565 de 665 (85 %) | **35 (3 %)** |
| ENDX por efecto terminado | 0 | 1 (214/214, 164/164, 126/126…) |
| Audio de efectos reproducido | 14,4 M muestras | 30,6 M muestras |

**Por categoría:**
- **Música:** sin cambios; energía idéntica.
- **Golpes y efectos de combate:** reproducidos completos (0,5 % y 3 % de cortes, robo de voz normal del driver).
- **Voces** (anunciador, personajes): las comparten las mismas voces de efecto del driver; se benefician igual.
- **Efectos ambientales:** también.
- **Sonidos de menú:** completos antes y después (1 de 23 cortado por el propio driver).
- La comprobación auditiva de cada categoría corresponde a la prueba física del usuario con la RC2 [U].

**Comprobaciones adicionales:**
- El motor empaquetado de la RC2 da, en Practice, 202 key-ons de efecto con 6 cortes y ENDX en cada uno de los demás.
- Control negativo del audio: con `PS2_SPU2_LEGACY_END=1` vuelve el 26,5 % de cortes. El diagnóstico detecta el defecto.

**Equivalencia:**
- Rutas PAL50 y 480p: **imagen idéntica**, 24/24 hashes de fotograma en `combat`, `combat_paul`, `practice` y `mode_480p`.
- `ee_cycles` cambia de +298 a +7 010 ciclos sobre 12 000–68 000 millones (< 0,0001 %): el EE espera de otra forma al driver del IOP.
- En `mode_pal60` (solo diagnóstico), un fotograma de desfase en una animación cambia desde el fotograma 1 200 las decisiones aleatorias de la CPU. Es la misma ruta (mismos menús, rival Christie y escenario).
- Se renovaron 5 referencias de software, 6 de Vulkan y `ee_cycles` de `combat_full`. Esta referencia solo se compara por simulación; sus hashes de software no se repitieron por superar las campañas de 30 min.
- La escritura y una réplica independiente coinciden.

## 3. Arquitectura del launcher (D-F8-3)
- **Compilación:** un exe de 179 712 B, compilado con el `csc` de .NET Framework 4 incluido en Windows y `/warnaserror+`. Sin dependencias, procesos residentes ni descargas.
- **Interfaz:** WPF construida en código, con navegación Juego / Pantalla y sonido / Controles / Acerca de, barra de estado y botón JUGAR.
- **Datos:** en `%LOCALAPPDATA%\Tekken4NativeRecomp`; con `portable.txt` junto al exe, en `user\`.
  - Ajustes en JSON con escritura atómica y `.bak`.
  - `t4native.ini` regenerado antes de cada partida.
  - Tarjeta en `cards\Card1.ps2`, con las 5 últimas copias.
  - Registros del launcher y del motor (los 10 últimos).
- **ISO:**
  - comprobaciones: tamaño exacto, ISO9660 acotada, `SYSTEM.CNF` (BOOT2 `SCES_508.78`, VER 1.00, VMODE PAL), LBA, tamaño y SHA-256 del ELF;
  - SHA-256 completo la primera vez o si el fichero cambia;
  - extracción por `.part`; si falta el ELF, se recupera sin repetir el SHA-256 completo.
- **Motor:**
  - se lanza con `CreateProcess`, con la salida a un registro y sin las variables `T4_*`, `PS2_*` y `COREGS_*` del entorno;
  - si el código de salida no es cero, se muestra el final del registro.
  - Mientras se juega, el launcher se oculta y espera al proceso: **0 ms de CPU en 30 s** [V].
- **Errores:** mensajes claros para fichero inexistente, formato (.cue, .bin…), tamaño, estructura, juego o versión, hash, lectura, motor ausente, arranque y salida con error.
- **Autotest:** `--self-test` PASS con y sin ISO.

## 4. Mecanismo de idioma (D-F8-1)
- **Selección en el juego:** Tekken 4 PAL elige el idioma de texto con `GetOsdConfigParam`, en los bits 16–20 (versión 2 en los bits 13–15), igual que con una consola configurada en ese idioma.
- **Parche 0014:** pone ese idioma, con los códigos en 1, fr 2, es 3, de 4, it 5.
- **Fuera de los 5 idiomas:** JP (0) y NL (6) caen al inglés y PT (7) al español, así que solo se ofrecen los 5 del disco.
- **Desde el launcher:** el idioma elegido cambia la interfaz al instante y se pasa al juego. La primera vez sigue el idioma de Windows.
- Sin traducciones artificiales.
- **Certificación visual:** los 5 idiomas, en menús, ayudas y subtítulos de Story [V].

## 5. Mecanismo progresivo (D-F8-2)
- **Selector del juego:** objeto en `0x003716A0` con tabla de estados en `0x00310AF8`:
  - 3 = espera al jugador en la página 4;
  - 9 = oculta la página y fija el modo de `s+2`;
  - 8 = cierra el selector.
- **Lo que hace el host:** en el primer VBlank del EE con `s[0] == 3` y la página 4, tras comprobar la tabla, escribe `s+2 = 2`, `s+1 = 8` y `s[0] = 9`.
- **El juego ejecuta su propio código:** `SetGsCrt` 0/0x50/1 en el fotograma 56. El selector no llega a verse.
- No se fuerzan registros GS, no se simulan pulsaciones ni se usan temporizadores.
- Si la tabla no coincide o pasan 1 200 fotogramas, se abandona con un mensaje en el registro.
- PAL60 y PAL50 solo para diagnóstico. Imagen x1 y 4:3.

## 6. Procedencia del icono (D-F8-4)
- `tools/make_icon.py` lo dibuja con PIL a partir de formas geométricas: placa de acero y un «4» carmesí.
- Sin fuentes, imágenes ni recursos del juego.
- `launcher/t4.ico`: 16/32/48/64/128/256 px, 41 422 B, SHA-256 `ecc4651a…c2e9`.
- Incrustado en el launcher (`/win32icon`) y en `t4native.exe` (`native/t4native.rc`).

## 7. Certificación funcional

| Prueba | Resultado |
|---|---|
| Arranque progresivo 480p/60, fotograma 56 | [V] |
| 5 idiomas: menús, ayudas, subtítulos | [V] visual |
| Intro, menús, Arcade (combate completo, Game Over), Story (en los 5 idiomas), Practice | [V] |
| Versus 2 jugadores | [U]: el guion solo controla el puerto 1 |
| Audio en vivo, 0 subdesbordamientos | [V] |
| Golpes y efectos | [V] tras el 0015; [U] auditiva |
| Mando: detección de un DualSense, reasignación | [V] |
| Mando del J2 | [U] |
| Teclado: nombres, Esc/F11 reservadas | [V] |
| Guardar y cargar: Options → Memory Card → Save, formateo, «Save complete»; al reiniciar lee los datos; Load | [V] |
| Ventana ↔ pantalla completa (F11) | Sin cambios desde la prueba física de F6 [U] |
| Cerrar y reabrir, persistencia de ajustes | [V] UIA en 5 idiomas |
| Errores: ISO inexistente o .cue/tamaño (autotest); motor ausente (paquete extraído) | [V] |
| Rutas con espacios, corchetes, ñ y CJK («utf 名前 ü») | [V] |
| Referencias F7 con `PS2_VU_CHECK=1` (RC2): 12/12 MATCH, 34,62 M llamadas VU1, 0 discrepancias, 0 escapes, 0 subdesbordamientos | [V] |

**Controles negativos:**

| Control | Resultado |
|---|---|
| Idioma español frente a la referencia 480p | MISMATCH (ciclos y hashes) |
| Inyección VU1 `vf:3000` | 1 discrepancia detectada |
| `PS2_SPU2_LEGACY_END` | Reproduce el defecto de audio |

## 8. Comparación con F7 (banco: Ryzen 7 5700X3D + RTX 4080 SUPER)

Mismas condiciones y la misma sesión, motores alternados, ruta 480p, fase de combate:

| Motor | Sin límite (fps) | 60 Hz con ventana (fps) | P99 a 60 Hz (ms) |
|---|---:|---:|---:|
| F7.9 (kit `60ee2810`) | 70,31 | 58,83 / 58,72 | 23,7 / 23,5 |
| F8 RC1 | 67,1 (2 pasadas) | 58,1 / 58,3 / 58,5 | 23,6 / 23,4 / 24,0 |
| F8 RC2 | 70,55 / 70,56 / 70,65 | 59,21 / 59,04 / 58,87 / 58,54 / 59,55 | 21,9 / 23,2 / 23,4 / 23,3 / 20,0 |

- **Sin pérdida frente a F7** [V].
- El 2026-12-07 el mismo banco daba 73,5–73,9 sin límite y 59,9–60,0 a 60 Hz con todos los motores. Hoy da menos con todos por igual: estado de la máquina, no de F8 [H] (causa concreta no aislada).
- El límite estricto de 60 fps se mantiene.

## 9. Limitaciones conocidas
- **Ally X:** 480p a 60 Hz es estable solo con cargador. Con batería baja de 60: Turbo ≈57 fps; 13 W ≈52 fps, medido en F7.7B.
- PAL50 y PAL60 solo para diagnóstico interno; el launcher no los ofrece.
- Imagen 4:3 a resolución x1.
- Textos FR/DE/IT del launcher sin revisión nativa.
- **CI de GitHub Actions:** el flujo está publicado, pero no se ha podido ver su resultado. El navegador integrado no tiene sesión y el repositorio privado da 404. Sus tres pasos se ejecutan también en local y en `recovery_test`.
- **Diferencia residual:** la referencia de software de `combat_full` conserva los hashes de fotograma anteriores (no se comparan; §2.5).

## 10. Pendiente del usuario (validación física de la RC2)
1. Golpes, efectos, voces, ambiente y menús audibles en combate, en el PC y en la Ally X.
2. Versus de 2 jugadores con dos mandos (J2).
3. F11 ventana ↔ pantalla completa.
4. Guardar y cargar en su equipo.
5. Ally X con cargador: 480p/60 estable.

## 11. Recuperación
`recovery_test.py` desde un clon limpio de GitHub: **OK** [V], `logs/recovery_test-20261208-002920.log` (local, no versionado):
- Clon limpio de GitHub en `aeffe0a`, con IronGS `c7f7e58`; 13 minutos.
- Los 15 parches aplicados y verificados como serie.
- IronGS: CTest 211/211.
- Traducción y programas VU1 AOT regenerados idénticos.
- `diag`, las 5 referencias de software y 2 de Vulkan: MATCH.
- SPIR-V idéntico (38 ficheros).
- `repo_audit`: 127 ficheros y 15 parches OK.
- Launcher compilado en el clon: autotest con la ISO PASS.
- Sin rutas absolutas de esta máquina.
- 415 912 803 B; directorio borrado al terminar.
- Una primera pasada (`80a0151`) reprodujo todo con MATCH, pero se detuvo al final: la consola redirigida (cp1252) no podía mostrar la «ñ» de la carpeta de prueba del autotest. Se corrigió en `tools/t4lib.py` (`aeffe0a`) y se repitió entera.

## 12. Commits (`origin/main`, repositorio privado)

| Commit | Contenido |
|---|---|
| `3810f1d` | Código de F8 (arranque, idioma 0014, controles, icono y manifiesto, launcher, herramientas, CI, kits) |
| `295266b` | `recovery_test` con `repo_audit` y autotest del launcher |
| `f993520` | Pausa: relevo, D-F8-1…6, hoja de ruta |
| `80a0151` | **Audio: parche 0015, referencias renovadas, D-F8-7** |
| `67a083e` | RC2 (versión 0.1.0-rc2) |
| `aeffe0a` | `t4lib`: la consola no falla con caracteres que no puede mostrar |
| (este informe) | Documentación de cierre de la certificación de laboratorio |

## 13. Tamaño final
- Proyecto completo, con la ISO: **5 248 272 174 B (≈4,89 GiB)**; objetivo < 15 GB.
  - `build/` 364 MB: runtime 145, kit Ally 39 + 15, IronGS 36, paquetes 35, estados de F6 84.
  - `deps/` 202 MB; `generated/` 21 MB; `logs/` 164 MB.
- Temporales propios de F8 borrados por ruta explícita: `build/f8` (1,8 GB), `build/f8a` (314 MB, con las capturas WAV), 94 carpetas `build/diag/f8*` (157 MB), la carpeta descomprimida de la RC1 y los datos del autotest.
- Se conservan las ZIP RC1 y RC2, el kit Ally X y los ZIP del usuario.

## 14. GO/NO-GO por requisito obligatorio

| Requisito | Estado |
|---|---|
| Arranque progresivo 480p/60 determinista, init original preservado, sin pulsaciones ni temporizadores | **GO** |
| PAL50/PAL60 solo diagnóstico; x1 y 4:3 | **GO** |
| Idiomas del disco (5) ofrecidos, cambio inmediato del launcher, persistencia, idioma real del juego, sin traducciones artificiales, certificación visual | **GO** |
| Launcher con identidad de T4 sobre la arquitectura del de Tekken Tag (Tekken Tag intacto); todas sus funciones; sin dependencias ni residentes | **GO** |
| Icono 16–256 incrustado en exe y launcher, con procedencia verificada | **GO** |
| Instalación: validación de versión, región e integridad; rutas especiales; recuperación de instalaciones incompletas; sin rutas del desarrollador; guardados y ajustes conservados; sin datos del juego distribuidos; regeneración desde la ISO | **GO** |
| Certificación funcional en laboratorio (arranque, idiomas, intro, menús, Arcade/Story/Practice, combates, guardar/cargar, errores, persistencia) | **GO** |
| Audio: música, golpes, voces, efectos y menús | **GO en laboratorio** tras D-F8-7; escucha física [U] |
| Versus 2J, mando J2, F11 | **PENDIENTE [U]** |
| Referencias F7 con controles negativos | **GO** (12/12, 3 controles detectan) |
| Rendimiento sin pérdida por el launcher ni por F8; límite de 60 fps | **GO** (§8) |
| Kit Ally X / limitaciones documentadas | **GO** (el paquete RC2 sirve de kit; §9) |
| Recuperación desde GitHub, auditoría de licencias y secretos | **GO** (§11; `repo_audit`: sin datos del juego, secretos ni ficheros sin SPDX; NOTICE con SDL3, launcher e icono) |
| GitHub Actions funcionando | **PENDIENTE de verificar** (sin sesión en el navegador) |
| 4 documentos actualizados; < 15 GB; temporales propios limpios | **GO** |
| Sin publicación definitiva ni repositorios públicos; F9 no iniciada | **GO** (cumplido) |
