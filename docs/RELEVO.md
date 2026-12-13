# Relevo entre instancias de Claude

Las dos instancias tienen la misma función.

Antes de empezar:
- Lee este archivo, `ESTADO_PROYECTO.md` y `DECISIONES_TECNICAS.md`.
- Actualiza este archivo después de cada avance significativo.
- No hagas copias de estos documentos.

## Última entrada — 2026-12-12 (ACERO HD fase 1: migración a IronGS 0.2.0) — GO, FASE 1 CERRADA, SIN PUSH

- Rama local `acero-hd` (desde `main` `424ca42`): submódulo IronGS `3cd71b5` → `4d8f68a` (IronGS 0.2.0, núcleo genérico). Sin cambios de código en Tekken 4. `main`, v0.1.1, paquetes, launcher y `build/runtime`/`build/v010` intactos.
- Motor 0.2.0 en `build/acero_hd/bin/t4native.exe` (`98ff350c…`); compilar solo ahí (`build_runtime.py --build-dir build/acero_hd/bin --target t4native`; el aviso «ps2run was not linked» es inocuo con `--target t4native`).
- Certificación frente al motor v0.1.1 (`63ed0b61…`): 7/7 referencias con 172/172 imágenes SHA idénticas, más 50p, 16:9 y 50p+16:9 (188/188); simulación exacta; rendimiento neutro (ABBA en ventana acompasado); 0 cortes de audio. DISPLAY_CONTAIN: 0 activaciones en Tekken 4. La barrera de presentación elimina el `SYNC-HAZARD-WRITE-AFTER-WRITE` de 0.1.0 (capa de validación).
- A x2/x3 las tres correcciones HD actúan (con ellas apagadas, 0.2.0 = 0.1.0); calidad no evaluada. Escala y Lanczos solo por variable de entorno.
- Ojo: `run_diag` fuerza `T4_VIDEO_MODE=selector`, así que para 50p hay que añadir `COREGS_CORE2_PROGRESSIVE_CAPTURE=1`.
- Volver a 0.1.0: `git switch main` + `git -C irongs checkout 3cd71b5`. Informe: `INFORME_OPERACION_ACERO_HD_FASE_1.md` (raíz). **Fase 2, push y fusión: sin autorizar.**

## Entrada anterior — 2026-12-08 (Claude 1, D-P5: binario público de la v0.1.0) — PAQUETE LISTO, SIN PUBLICAR

- Auditoría comparativa Tag/T4 (`reports/INFORME_COMPARATIVO_DISTRIBUCION_TAG_T4.md`): sin diferencia técnica; Tekken Tag ya publica su motor con código traducido. El usuario decide aplicar el mismo criterio (D-P5 resuelta).
- Paquete `build/package/Tekken4NativeRecomp-v0.1.0-win64.zip` (+ `.sha256`): motor `63ed0b61…` y launcher `d17b08f1…` idénticos al PRIVATE probado, runtime VC++ junto al motor, `PROVENANCE.md`, textos `kits/v010pub`. `make_package.py --public --tag`. Fuentes `…-source.zip` (`39451a72…`).
- README, CHANGELOG y BUILDING ya no dicen «solo fuentes». Commits locales sin subir. La Release y la visibilidad de los repositorios las hace el usuario. Informe `reports/INFORME_BINARIOS_V0_1_0.md` §7.

## Entrada anterior — 2026-12-08 (Claude 1, «Estreno de Acero»: publicación de la v0.1.0) — PUBLICACIÓN DE CÓDIGO FUENTE

- Autorización del usuario: estado visual aceptado, desarrollo de la v0.1.0 congelado, publicar. Sin binarios del motor (contiene código traducido del juego): la v0.1.0 es una publicación **solo de código fuente**; cada usuario compila con su ISO (`docs/BUILDING.md`).
- Nuevos: `README.md` (inglés, revisado a partir del README del usuario `12ca6e0`), `CHANGELOG.md`, `docs/BUILDING.md`; parón de ≈0,5 s añadido a `kits/v010`; `make_package.py` por defecto `0.1.0` y `kits/v010`.
- Auditoría: `repo_audit.py` OK; historial de ambos repositorios sin archivos protegidos, código generado ni secretos; las rutas `C:\Users\<usuario>` y el correo del autor de los commits quedan como datos personales visibles si el repositorio se hace público (decisión del usuario).
- `main` = `v010-privada`, etiqueta `v0.1.0` (principal e IronGS). Repositorios **privados**: hacerlos públicos y crear la GitHub Release (sin binarios) los decide y hace el usuario. Informe `reports/INFORME_PUBLICACION_V0_1_0.md`.
- Sin `recovery_test`. Validación física de la v0.1.0 pendiente; parones de ≈0,5 s abiertos.

## Entrada anterior — 2026-12-08 (Claude 1, preparación de la v0.1.0 privada) — PAQUETE LISTO, SIN PUBLICAR, DEFECTO CONOCIDO ABIERTO

- **Actualización (corrección 16:9, `ce1985f`):** Hor+ solo en la cámara del escenario y formato por imagen en el hilo GS (D-F11-3). Paquete regenerado `82898e64…`; kit `build/kit_panoramico50.zip` `9d559b67…` con el motor v0.1.0 (`346d398b…`).

- Informe: `reports/INFORME_PREPARACION_V0_1_0_PRIVADA.md`. Rama `v010-privada` (principal `3cd897b`, IronGS `3cd71b5`); `main` = RC2 intacta; `build/runtime` = RC2.
- v0.1.0 = RC2 + Compás (F9.2+F9.3) con ≥4 núcleos físicos (perfil `auto`; secuencial por debajo) + Núcleo siempre + 50p y 16:9 (experimental) en el launcher. Motor `8b2ce3e4…` en `build/v010/bin`.
- Paquete `build/package/Tekken4NativeRecomp-v0.1.0-win64-PRIVADO.zip` (7 433 148 B, `0183e541…`). 7/7 MATCH por defecto, 144/144 imágenes idénticas, control negativo detectado, launcher PASS.
- **Abierto:** parones aislados de ≈0,5 s (hilo GS parado, todos los hilos casi ociosos), ≈1 cada 20–40 min, solo vistos con Compás/Núcleo. El usuario debe decidir: publicar documentado, perfil secuencial por defecto, o investigar.
- **No publicar, no fusionar con `main`, no `recovery_test` sin autorización expresa del usuario.** ACERO HD = v0.1.1.

## Entrada anterior — 2026-12-08 (Claude 1, F11 «Acero Panorámico 50») — 50p GO DE LABORATORIO, 16:9 EXPERIMENTAL, PENDIENTE LA PRUEBA FÍSICA

**Tarea:** cuatro modos seleccionables (60/50 Hz progresivos × 4:3/16:9). **HECHO en laboratorio.**

- Informe: `reports/INFORME_OPERACION_ACERO_PANORAMICO_50_F11.md`. Decisiones: D-F11-1 (50p, IN-548), D-F11-2 (launcher, estados), D-F11-3 (16:9 por sondas, *culling* NO-GO, HUD).
- Ramas solo locales: principal `f11-panoramico50` `45ccac3` + `2c1b201` (+ documentación) desde `f10-nucleo`; IronGS `f11-panoramico50` `caf161d`. Compilar en `build/f11_panoramico50/bin`. Checkout de deps en pin + 0001–0018.
- **Decisión del usuario (2026-12-08):** v0.1.0 = RC2 + mejoras certificadas de F9–F11; 16:9 experimental por el HUD; RC2 se conserva como referencia de seguridad; ACERO HD = v0.1.1. **No publicar, no fusionar con `main`, no ejecutar `recovery_test` sin su autorización expresa.**
- Kit `build/kit_panoramico50.zip` (7 342 017 B, `d60b1600…`): `medir.cmd -Iso … -Label pano_17w_bat -Rondas 3 -Panoramico`, luego `pano_13w_bat`.
- Sesiones largas de ≥10 min no repetidas por prioridad (cubiertas por combate completo, reposo de 12 000 fotogramas y 42 sesiones acompasadas); quedan en el kit físico.
- **Ojo:** parón aislado de 872 ms en una sesión 2C/2T (p60w) y máximos de 59/88 ms en 4C/4T, fuera del combate: mismas paradas del hilo anfitrión que en F10, sin causa.
- **Siguiente:** resultados del kit; después, con autorización, preparar la v0.1.0.

## Entrada anterior — 2026-12-08 (Claude 1, F10 «Núcleo de Acero») — GO PARCIAL DE LABORATORIO, PENDIENTE LA PRUEBA FÍSICA A 17 W Y 13 W

**Tarea:** encontrar el techo real de IronGS y bajar su coste sin perder fidelidad. **HECHO en laboratorio.**

- Informe: `reports/INFORME_OPERACION_NUCLEO_DE_ACERO_F10.md`. Decisión: D-F10-1.
- Ramas solo locales: principal `f10-nucleo` `0f810fc` (+ commit de documentación) desde `f93-compas` `d85ec88`; IronGS `f10-nucleo` `f38e201` desde `c7f7e58`. Compilar en `build/f10_nucleo/bin` (`tools/build_runtime.py --build-dir build/f10_nucleo/bin --target t4native`).
- **Núcleo** = Compás + `COREGS_CLUT_DECODE_MEMO=1` + `COREGS_CORE2_PALETTE_KEY_MEMO=1`, apagado por defecto. Motor `c9ab57c8…`.
- **Resultado banco:** CPU del hilo GS −0,3 a −0,9 ms/f, exacta; `translate` 1,27 → 0,93 ms/VBlank. Equivalencia: 7 referencias MATCH, 216/216 imágenes completas idénticas, audio idéntico, control negativo (`COREGS_CLUT_DECODE_MEMO=neg`) detectado.
- **Kit** `build/kit_nucleo.zip` (7 334 509 B, `adc3b28a…`): `medir.cmd -Iso … -Label nucleo_17w_bat -Rondas 4 -Nucleo`, y luego `nucleo_13w_bat`. Alterna Compás y Núcleo por ronda.
- **Descartado:** IN-545 (quitar el *drain* de la sombra por GPU) es más caro que la espera; hilo de presentación de IronGS: no concluyente.
- **Ojo:** dos paradas aisladas del hilo anfitrión (482 y 517 ms con GS ocioso) en 118 sesiones, no reproducidas; vigilar `frame_ms` frente a `work_ms` en el kit.
- **Siguiente:** traer los ZIP de `kit_nucleo`; después **OPERACIÓN ACERO PANORÁMICO** (mandato).

## Entrada anterior — 2026-12-08 (Claude 1, F9.3 «Compás de Acero») — GO DE LABORATORIO CONDICIONADO (≥4 NÚCLEOS), PENDIENTE LA PRUEBA FÍSICA A 17 W Y 13 W

**Tarea:** sincronía, ritmo, latencia y eficiencia sobre Tridente, sin tocar EE, VU0, microprogramas VU1, IronGS, la RC2 ni Tridente. **HECHO en laboratorio.**
- Informe: `reports/INFORME_OPERACION_COMPAS_DE_ACERO_F9_3.md`. Decisión: D-F9-3.

**Rama:** `f93-compas` (desde `f92-tridente` `73db512`): parche 0017, `deps.lock.json` con 0017, anfitrión (`host_sdl3.cpp`, `cpu_place.*`), kit `-Compas`, `kit_report.py`, informe y documentos. **`main` sigue siendo la RC2.**

**Procesos activos:** ninguno.

**Hecho [V]:**
- **Causa del hueco entre sin límite y acompasado:** esperas, no potencia. El GS despertaba solo por su espera de 4 ms (en la ruta crítica de cada fotograma) y el pacer dormía en rebanadas de 1 ms.
- **Despertar perdido [H]** en el anillo de render con el protocolo de bandera; esquivado con notificación incondicional en eventos. No subir la espera del GS.
- **El mismo defecto en el anillo VU, previo de F9.2:** paradas de 35–50 ms en 14 de 18 sesiones de Tridente, casi siempre fuera del combate. `T4_VU_WAKE=1` lo elimina (0 en 18). El kit F9.2 lo tiene.
- **Compás** = `T4_VU_THREAD=1 T4_GS_WAKE=2 T4_PACER=hr T4_POLL_LATE=1 T4_VU_WAKE=1`, todo apagado por defecto. Motor `build/f93_compas/bin/t4native.exe` `1da6ad5d…`.
- **Banco 16t:**
  - frente a Tridente: latencia de presentación 3,15 → 0,65 ms;
  - mando → presentación 29,3 → 17,3 ms (secuencial 22,4);
  - sesión completa: 7 → 0 fotogramas >33 ms;
  - −19 % de cambios de contexto; +1,0 ms de CPU por fotograma.
  - 4C/4T igual. 2 núcleos: NO-GO (secuencial mejor).
- **Equivalencia:** 7 × {secuencial, Tridente, Compás, Compás final} MATCH, audio idéntico a F9.2, controles negativos detectados, 0 cortes.
- **Kit** `build/kit_compas.zip` (7 329 566 B, `6a0c15f5…`): `medir.cmd -Iso … -Label compas_17w_bat -Rondas 3 -Compas`, y luego `compas_13w_bat`. Compara secuencial, Tridente y Compás en la misma sesión.

**Lecciones:**
- Un tiempo agotado largo destapa despertares perdidos: medir la edad del trabajo pendiente antes de alargar esperas.
- La latencia de mando dependía del punto de lectura: Tridente la había empeorado en +7 ms sin que la latencia de presentación lo mostrara.
- No ejecutar pruebas de rendimiento del kit con la batería de equivalencia en paralelo.
- Medir siempre la sesión completa además del combate: el despertar VU perdido estaba fuera de la ventana de F9.2.

**Pendiente del usuario:**
- prueba de `kit_compas.zip` en la Ally X con batería a 17 W y a 13 W; traer los `results_*.zip`;
- sigue pendiente lo de F9.2 y la RC2.

**Siguiente acción exacta:** con los ZIP, ejecutar `python tools/kit_report.py <zip>` y comparar `480p_juego_compas` con `480p_juego_vu` y `480p_juego`.
- Si hay 60 estables y silenciosos a 17 W: proponer **OPERACIÓN ACERO PANORÁMICO**.
- Si a 13 W persisten las limitaciones: **OPERACIÓN ACERO 50**.
- Antes de compilar otra rama, ajustar `deps/ps2-web-recomp`: 0001–0016 para `f92-tridente`, 0001–0015 para `main`.
- **No publicar, no fusionar y no ejecutar `recovery_test` sin autorización.**

---

## Entrada anterior — 2026-12-08 (Claude 1, F9.1 «Pulso de Acero» y F9.2 «Tridente de Acero») — F9.2 GO DE LABORATORIO CONDICIONADO, PENDIENTE LA PRUEBA FÍSICA CON BATERÍA

**Tarea:** cerrar el diagnóstico F9.1 y poner VU1 en su propio hilo (F9.2) sin tocar la RC2. **HECHO en laboratorio.**
- Informes:
  - `reports/INFORME_OPERACION_PULSO_DE_ACERO_F9_1.md`;
  - `reports/INFORME_OPERACION_TRIDENTE_DE_ACERO_F9_2.md`.
- Decisiones: D-F9-1, D-F9-2.

**Rama:** `f92-tridente` (desde `main` `d798824`), con el parche 0016, `deps.lock.json` con 0016, el anfitrión y el kit. **`main` sigue siendo la RC2.**

**Procesos activos:** ninguno.

**Temporales:** borrados (`build/diag/f92_*`, 286 MB). Se conservan:
- `build/f92_tridente/`: motor experimental, rendimiento, equivalencia y base del parche;
- `build/kit_tridente.zip`, `build/kit_pulso.zip`;
- `build/f91/`.

**Hecho [V]:**
- **RC2 intacta:** `build/runtime/t4native.exe` `b38fdf93…`; ZIP `9d7c23d0…`. Sin `recovery_test` ni recuperaciones desde GitHub.
- **Fase A:** datos físicos de la RC2 del 8 de diciembre (extracción del usuario; los ZIP no están en este equipo). Con batería, falta de margen de CPU a 2,67 GHz. El hilo GS da 14,5 ms con batería.
- **Auditoría del hilo VU:** despertar perdido en Windows (anillo SPSC; defecto previo), riesgo FIX2 de anillo lleno, accesos del EE a VU1, `g_vu_side` en estados (sí se guarda; se siembra al cargar), parada, PATH1 (0 señales).
- **Parche 0016** (`ff0f26b0…`) y `T4_VU_THREAD` (por defecto 0). Motor `build/f92_tridente/bin/t4native.exe` `0fafa0dd…`.
- **Equivalencia:** 7 referencias MATCH apagado/encendido, audio idéntico, estados cruzados idénticos, estrés MATCH, controles negativos 4/4.
- **Banco:**
  - 8C/16T: trabajo EE 13,89 → 6,88 ms, P99 16,36 → 10,81; sin límite 73 → 106 fps.
  - 4C/4T y 4C/8T: igual de bien.
  - 2C/4T y 2C/2T: peor (latencia ×3) → NO-GO por debajo de 4 núcleos físicos.
- **Kit** `build/kit_tridente.zip` (7 323 417 B, `b0983f64…`): `medir.cmd -Iso … -Label tridente_bat -Rondas 3 -Tridente`. Compara las dos arquitecturas en la misma sesión. Probado en el banco: 4/4 MATCH.

**Lecciones:**
- En Windows, `Ring::post` del runtime no despierta al consumidor dormido en `wake_cv_`: el hilo GS de la RC2 solo despierta por su espera de 4 ms. Candidato de mejora aparte (`T4_GS_WAKE`).
- Un control negativo debe tocar un mecanismo que se ejerce de verdad: el de la barrera de memoria VU1 no discriminaba (accesos solo en el arranque).
- Los estados no son reproducibles byte a byte ni entre dos ejecuciones iguales: comparar las diferencias contra ese ruido.
- La copia del ELF que hace el kit es de solo lectura: quitar el atributo antes de borrarla.

**Pendiente del usuario:**
- validación física de la RC2 (sin cambios);
- prueba de `kit_tridente.zip` en la Ally X, solo Turbo con batería; traer `results_tridente_bat.zip`.

**Siguiente acción exacta:** con `results_tridente_bat.zip`, ejecutar `python tools/kit_report.py <zip>` y comparar `480p_juego` con `480p_juego_vu`.
- Si mejora sin regresiones: proponer la integración con la regla de ≥4 núcleos físicos.
- Si no: el hilo GS manda; preparar F9.3 (sincronías de IronGS).
- Antes de compilar `main`, dejar `deps/ps2-web-recomp` en pin + 0001–0015.
- **No publicar, no fusionar en `main` y no ejecutar `recovery_test` sin autorización.**

---

## Entrada anterior — 2026-12-08 (Claude 1, F8 «Estreno de Acero») — RC2 CERTIFICADA EN LABORATORIO, PENDIENTE LA VALIDACIÓN FÍSICA

**Tarea:** defecto bloqueante de audio de la RC1 (prueba física del usuario: «la música suena, no se oyen golpes ni efectos») y cierre de la certificación de laboratorio de F8. **HECHO.**
- Informe: `reports/INFORME_OPERACION_ESTRENO_DE_ACERO_F8.md`.
- Decisión: D-F8-7.

**Procesos activos:** ninguno. **Temporales:** borrados (`build/f8`, `build/f8a`, `build/diag/f8*`, la RC1 descomprimida, los datos del autotest). Se conservan las ZIP RC1 y RC2, el kit Ally y los ZIP del usuario.

**Hecho [V]:**
- **Causa raíz del audio:**
  - el runtime silenciaba las muestras *one-shot* al decodificar por adelantado su último bloque, así que ENDX nunca se ponía;
  - el driver de sonido del IOP espera ENDX para reutilizar voces: perdía voces y concentraba los efectos en 3 o 4, que se cortaban entre sí.
  - Defecto anterior: desde F6, igual con el motor F7.9.
- **Parche 0015:** el fin actúa tras reproducir el bloque, como en el hardware.
  - Cortes en combate Arcade: 26,5 % → 0,5 %; en Practice: 58 % → 3 %.
  - Las mismas 54 muestras pedidas; música idéntica.
  - Volúmenes del juego por defecto (Stereo, BGM 10, SE 10).
  - Diagnósticos `PS2_SPU2_LEGACY_END`, `PS2_SPU2_VOICE_STATS` y `PS2_SPU2_KEYON_LOG`.
- **Referencias renovadas:**
  - imagen idéntica en PAL50 y 480p; `ee_cycles` de +298 a +7 010;
  - PAL60 (diagnóstico): cambia el azar de la CPU desde el fotograma 1 200;
  - réplica 12/12 MATCH, VU1 34,62 M llamadas, 0 discrepancias, 0 subdesbordamientos.
- **Controles negativos:** idioma ES, inyección VU1 y `PS2_SPU2_LEGACY_END`. Los tres se detectan.
- **Rendimiento:**
  - en la misma sesión, F7.9 y RC2 iguales: 70,3 frente a 70,6 fps sin límite; ≈58,5–59,6 a 60 Hz.
  - El banco da hoy menos que el 2026-12-07 con todos los motores por igual [H: estado de la máquina].
  - Launcher: 0 ms de CPU durante la partida.
- **Recuperación desde GitHub `aeffe0a`:** OK (IronGS 211/211, árbol generado y VU1 AOT idénticos, referencias MATCH, launcher con la ISO PASS).
- **Paquete PRIVADO** `build/package/Tekken4NativeRecomp-v0.1.0-rc2-win64-PRIVADO.zip`: 7 409 647 B, SHA-256 `9d7c23d0ae0d98f0ddc6f7ad6f18b03b9850bd3cb71c91685e7355a681dc1a35`.
- **Commits:** `80a0151` (audio), `67a083e` (RC2), `aeffe0a` (`t4lib`: consola cp1252) y la documentación de cierre.

**Lecciones:**
- Con la salida redirigida, la consola de Python en Windows es cp1252: `t4lib.echo` sustituye los caracteres que no puede mostrar.
- No borrar una carpeta mientras un proceso en segundo plano escribe en ella (se perdió la copia de consola de la segunda recuperación; el registro de la herramienta está completo).
- En el árbol de `deps/` (CRLF por autocrlf), las ediciones con la herramienta Edit dejan LF: normalizar antes de generar un parche LF.

**Pendiente del usuario (validación física de la RC2):**
- golpes, efectos, voces, ambiente y menús, en el PC y en la Ally X;
- VS de 2 jugadores y mando J2;
- F11;
- guardar y cargar;
- Ally X con cargador.
- Además: resultado de GitHub Actions (navegador sin sesión).

**Siguiente acción exacta:** esperar los resultados físicos del usuario. **No publicar la versión definitiva, no hacer públicos los repositorios y no iniciar F9 sin autorización expresa.**

---

## Entrada anterior — 2026-12-07 (Claude 1, F8 «Estreno de Acero») — PAUSA CONTROLADA, F8 EN CURSO

**Tarea:** F8, candidata v0.1.0. El usuario pidió una pausa controlada para probar el ZIP provisional en la Ally X. **Mañana se retoma desde aquí sin repetir lo ya superado.** No publicar la versión definitiva ni hacer públicos los repositorios. No iniciar F9.

**ZIP provisional entregado (PRIVADO, no distribuir: el motor contiene código traducido):**
- Ruta: `build/package/Tekken4NativeRecomp-v0.1.0-rc1-win64-PRIVADO.zip`, 7 408 723 B, SHA-256 `11836a91e05c8339a800dbb9ca2054128e0418ccf89106335ab0b31b48c633e3`.
- Generado por `tools/make_package.py` desde `295266b`. `Tekken4Launcher.exe` `a570dcdb…`, `engine/t4native.exe` `0afa8101…`; licencias, LEEME/README y `manifest.json`.
- La carpeta sin comprimir está junto al ZIP.

**Commits publicados en `origin/main` (repositorio privado):**
- `3810f1d`: código F8 (arranque progresivo, parche 0014 de idioma, teclas y mandos, icono y manifiesto, `launcher/`, `make_icon`, `build_launcher`, `make_package`, `repo_audit`, CI, `kits/rc/`, NOTICE, override `T4_DIAG_ENGINE` en `run_diag`).
- `295266b`: `recovery_test` ejecuta además `repo_audit` y el autotest del launcher con la ISO.
- Sin commitear: `docs/DECISIONES_TECNICAS.md` (§16, D-F8-1…6) y `docs/HOJA_DE_RUTA.md` (fila F8; F9 sin definir ni autorizar). Faltan `ESTADO_PROYECTO.md` y este relevo.

**Superado [V] (no repetir):**
- Arranque progresivo determinista (D-F8-2): fotograma 56, `SetGsCrt` 0x50. PAL60/PAL50 solo para diagnóstico.
- 5 idiomas del disco certificados visualmente (menús, ayudas, subtítulos de Story); JP/NL/PT con caída a EN/ES (D-F8-1).
- Launcher (D-F8-3):
  - `--self-test` PASS sin y con ISO; SHA-256 completo 3,7–4,0 s; recuperación del ELF 21–24 ms;
  - prueba de interfaz (UIA + PrintWindow) en los 5 idiomas: preparación, mandos (DualSense detectado), JUGAR, cierre con código 0, persistencia;
  - paquete extraído en `build/f8/pkg [rc] ñ espacio`: autotest con ISO PASS; sin motor muestra `err_engine` con la ruta.
  - Rutas con espacios, corchetes, ñ y CJK («utf 名前 ü») OK.
- Arcade en vivo en 480p con audio (0 subdesbordamientos); Story en los 5 idiomas.
- Guardar y cargar: Options → Memory Card → Save Data → formatear → «Save complete»; al reiniciar se leen los datos; Load Data → «Load complete».
- Referencias F7 con `PS2_VU_CHECK=1`: 5 software y 7 Vulkan, 12/12 MATCH (`build/f8/cert_summary.txt`). VU1: 34,63 M llamadas comprobadas, 0 discrepancias, 0 escapes; 0 subdesbordamientos.
- A/B de rendimiento F7.9 (kit `build/kit_ally/t4native.exe` `60ee2810…`) frente a F8, ruta 480p, combate, sin límite: F7 72,82/73,88 fps, F8 73,54/73,91 fps (neutro). `build/diag/f8_perf_*`.
- `repo_audit.py` OK (126 ficheros, 14 parches). Autotest del launcher sin ISO PASS (el paso de CI, en local).

**En curso al pausar (procesos en segundo plano; terminan solos en ≈10 min):**
- `build/f8/nc.sh`, rehecho con `--frame-every 100`; resultado en `build/f8/nc_summary.txt`. La primera pasada usó 50 por error y no vale.
  - NC1: 480p con `--osd-language 3` → debe dar MISMATCH frente a `mode_480p.lock.json`.
  - NC2: `PS2_VU_CHECK_INJECT=vf:3000` → debe dar ≥ 1 discrepancia; la primera pasada dio 1.
- Después, `build/f8/paced2.sh` (resultado en `build/f8/paced2_summary.txt`): 2 parejas más, alternadas, con ventana a 60 Hz.
  - Motivo: la primera pareja dio en combate F7 59,96 frente a F8 58,64 fps, con un pico de GPU del 97 % en la pasada F8. En menús, 60,00 frente a 59,99. Sin concluir: **no afirmar «sin pérdida a 60 Hz» hasta ver las parejas 2 y 3.**

**Pendiente (mañana):**
1. Leer `nc_summary.txt` y `paced2_summary.txt`. Si F8 sigue por debajo a 60 Hz, investigar antes del informe.
2. Consumo de CPU del launcher en reposo durante la partida, y prueba de ventana ↔ pantalla completa (F11) con el launcher.
3. `recovery_test.py --iso …` desde un clon de GitHub de `295266b` o posterior (incluye launcher y `repo_audit`).
4. CI de GitHub Actions: no se pudo ver el resultado; el navegador integrado no tiene sesión y el repositorio privado da 404. Pedir al usuario que lo mire o que inicie sesión.
5. Pruebas físicas del usuario, con el ZIP: Ally X, VS de 2 jugadores, mando J2, teclado y tarjeta en su equipo. Integrar sus resultados.
6. Actualizar `ESTADO_PROYECTO.md`, completar el relevo y escribir `reports/INFORME_OPERACION_ESTRENO_DE_ACERO_F8.md` (GO/NO-GO por requisito). Commit y push de la documentación.
7. Limpiar los temporales propios: `build/f8/` (scripts, salidas, láminas PNG, `pkg [rc] ñ espacio`, `err`, carpetas `l_*`, `x_*`, `ui_*`, `mc*`, «utf 名前 ü»), `build/diag/f8_*` y `build/launcher/selftest data [ñ] (x)`. Sin `rm` con comodines (una comprobación de seguridad lo bloquea): borrar por ruta literal o pedírselo al usuario. Conservar `build/kit_ally*` y los ZIP del usuario.

**Limitaciones conocidas:**
- Ally X con batería por debajo de 60 (13 W ≈52 fps, dato de F7.7B).
- PAL solo para diagnóstico. Imagen 4:3 x1.
- Textos FR/DE/IT del launcher sin revisión nativa.
- VS 2P solo físico: el guion solo controla el puerto 1.

---

## Entrada anterior — 2026-12-07 (Claude 1, cierre de F7: certificación física de F7.9) — F7 CERRADA

**Tarea:** certificación física de F7.9 y cierre de F7. **HECHO.** Informe: `reports/INFORME_CERTIFICACION_FISICA_Y_CIERRE_F7.md` (D-F7-19).

**Procesos activos:** ninguno. **Temporales:** ninguno. Borrados `build/f7_*`, `build/diag/f7_*`, `build/f7g`, `build/f7h`, `build/f7h2` y `build/f7c`. Se conservan el kit F7.9 (`build/kit_ally.zip`) y los ZIP del usuario, sin modificar.

**Hecho [V]:**
- Ally X, kit F7.9: Turbo con batería (3 rondas) y 17 W con cargador (1 ronda). 20/20 MATCH, 0 subdesbordamientos.
- Sin limitador mejora (Turbo con batería 59,5 → 61,4 fps). A 60 Hz con cargador mejora (P99 17,3 → 16,0 ms, CPU 81 → 69 %). A 60 Hz con batería es neutro (≈57 fps): el hilo GS está saturado (IronGS 15,5 ms y presentación) y la presentación baja el reloj un 11 %.
- G1+E1: GO definitivo. **F7 CERRADA para v0.1.0**, con la limitación «480p/60 estable solo con cargador».
- Incidencia: `f79_audit.py --json <zip>` sobrescribió el ZIP de 13 W con batería de F7.9; no se recuperó (la copia de ChatGPT era el `manual13` de F7.7).
  - La herramienta ya rechaza salidas `.zip` o que coincidan con una entrada.
  - **Escribir siempre las salidas de auditoría en ficheros nuevos y comprobar antes los argumentos.**
- ZIP del usuario en `Tekken 4 [NTSC-PAL] [Es,Fr,De,En,It]\text 3` (SHA-256 en el informe, sección 1), intactos.

**Siguiente acción exacta:** ninguna sin autorización del usuario. **No iniciar la fase siguiente.** Las líneas futuras (trabajo de IronGS en el hilo GS, registros de la VU1 AOT, VIF, SPU2) están en el informe, sección 7.

---

## Entrada anterior — 2026-12-06 (Claude 1, F7.9 «Eficiencia energética»: trabajo de banco CERRADO, pendiente la campaña física)

**Tarea:** F7.9 (mandato del usuario: 60 fps estables en la Ally X con batería a 13 W). Informe: `reports/INFORME_F7_9_EFICIENCIA_ENERGETICA.md`.

**Procesos activos:** ninguno. **Temporales:** `build/f79/` y `build/diag/f79_*` borrados (proyecto 4,9 GB); quedan `build/kit_ally.zip` y `build/kit_ally/` (kit F7.9).

**Hecho [V]:**
- Auditoría de 4 de los 5 ZIP (`tools/f79_audit.py`). **Falta `results_turbo_ac(1).zip`** (17 W con cargador).
  - Con cargador, 13 W y Turbo rinden igual.
  - Con batería a 13 W: 52,3 fps, trabajo 19,13 ms. Suben de forma desigual el resto EE+VIF+DMA (+41 %) y el hilo GS (+65 %), mientras el reloj solo baja un 5,6 %. [H] Penaliza el tráfico de memoria.
- G1 (parche 0012, D-F7-17): el hilo GS no recorre los datos GIF con IronGS. Hilo GS −12 %.
- E1 (parche 0013, D-F7-18): avance exacto de los bucles de sondeo de `T*_COUNT` (traductor + `hw::spin_wait_timer` + `tests/timer_spin_test.cpp`). Trabajo −7 %.
- Certificados juntos: 5 software + 7 Vulkan MATCH, 0 divergencias VU1 (34,6 M llamadas), regeneración idéntica.
- Kit F7.9 (`build/kit_ally.zip`, SHA-256 `b94a447d…`): `t4native.exe` `60ee2810…` y `t4native_base.exe` = F7.7B `606e69ae…`, alternados en la misma sesión. En el banco: `480p_max` 66,4 → 73,5 fps, trabajo 15,06 → 13,60 ms.
- Afinidad: 2C4T +6,8 %, 4C4T +8,0 % frente a F7.7B.
- Commits publicados: `b877ba6` (G1+E1), `a018c03` (kit), recovery_test por serie de parches, y la documentación y el informe.
- Diagnóstico nuevo: `T4_SAMPLE_GS` (muestreo del hilo GS), columna `gs_idle_ms` y `gs_thread_idle_ms_total`. Las pruebas del runtime se compilan con `-DPS2_BUILD_TESTS=ON` (necesita `CMAKE_RC_COMPILER=llvm-rc`).

**Siguiente acción exacta:** esperar los ZIP de la campaña del kit F7.9:
1. `w13_bateria -Rondas 3`;
2. `turbo_bateria -Rondas 3`;
3. `w17_ac -Rondas 1`.

Analizarlos con `python tools/f79_audit.py <zips>` y `tools/kit_report.py`, comparando cada ruta con su `_base`. Después, decidir el cierre de F7 (informe, sección 10). No abrir más optimización sin datos físicos.

**Líneas abiertas o agotadas:**
- VU1 AOT: 44 % del hilo de emulación; lo siguiente sería asignar registros por programa en `vurecomp`, una fase propia.
- Macros VU0: cerradas (D-F7-9).
- `hw`: agotada.
- VIF `run`: 4 %. SPU2: 4 %.

---

## Entrada anterior — 2026-12-06 (Claude, F7 «Vértigo de Acero»: F7.4 candidato B integrado)

**Tarea actual:** F7, rendimiento. **EN CURSO.** F7.1–F7.3 hechas; en F7.4 el candidato B está certificado e integrado (D-F7-6, D-F7-7). F8 y F9 no iniciadas.

**Procesos activos:** ninguno. **Temporales:** `build/diag/f7_*`, `build/f7_*` (salidas de campañas, muestras) y `build/f7h`, `build/f7h2`; se borran al cerrar F7.

**Hecho [V]:**
- Candidato A (`__restrict`): neutro, rechazado.
- Muestreador `T4_SAMPLE`/`T4_SAMPLE_FROM` (`native/sampler.cpp`) más `tools/sample_report.py`, que usa el mapa `build/runtime/t4native.map`.
- Parche 0007 (`vu::vflags`): exacto, 0 divergencias en 34,6 M llamadas, 12 referencias MATCH y un control negativo propio detectado.
  - PAL50: 44,6 fps.
  - 480p: 34,4 fps (trabajo 29 ms).
- `fetch_deps.apply_patches` verifica la serie entera, así que los parches pueden apilarse sobre un mismo fichero.

**Siguiente acción exacta** (actualizada en F7.5, D-F7-8):
1. Hilo GS hecho y certificado; activo por defecto desde F7.6 (D-F7-11; `gs_thread = 0` o `T4_GS_THREAD=0` lo desactiva).
2. Siguiente, en 480p con el hilo GS:
   - HECHO, rechazado (D-F7-9): macros VU0 vectorizadas. Exactas (130 M comparaciones, 7 controles negativos) pero neutras en el juego (2 rondas de A/B 3+3). Revertido; el parche está en el scratchpad de la sesión (`rejected0009`).
   - HECHO (D-F7-10, parche 0009): flags perezosos en la VU1 AOT, exactos.
     - 480p con hilo GS: 60,6–61,0 fps (P50 16,2 ms, P99 ≈25,5 ms). PAL50: 77–78 fps.
     - Certificación: 12 referencias MATCH, 44,6 M llamadas comprobadas, 0 divergencias, control negativo detectado.
   - Siguiente candidato VU1: las escrituras de `r.vf` (memoria) que acompañan a cada copia local `nX`. `mem` es `uint8_t*`, así que Clang no las elimina. Propuesta: guardar los VF en locales y escribirlos en `r` solo en las salidas, XGKICK y llamadas. El perfil por instrucción (`annot.py` del scratchpad: mapa + `llvm-objdump`) no las señala como dominantes.
   - HECHO (D-F7-12, parche 0010): escrituras parciales de registros VU1 como mezclas de 16 bytes. Elimina los bloqueos de reenvío de escrituras; exacto. 480p sin limitador: 62,6 → 64,4 fps.
   - HECHO (D-F7-13, parche 0011): `vfix` con `MINPS` en lugar del mínimo entero emulado. Exacto (2^32 entradas). Trabajo −0,4 ms en 480p y −0,5 ms en PAL50.
   - F7.7 (D-F7-15): proxies de núcleos hechos. Kit `build/kit_ally.zip` (se reconstruye con `tools/make_ally_kit.py`); resultados con `tools/kit_report.py [--json out] results_*.zip`.
   - F7.7B (D-F7-16): analizados los 3 ZIP de la Ally X (con batería). Kit F7.7B con `480p_max`, `480p_hilo` (A/B del hilo de presentación), `-Rondas`, telemetría PDH y `T4_INPUT=0`.
     - **Esperando al usuario:** el kit enchufado, con `-Rondas 3`, en 13 W, 17 W y Turbo. Decidir `COREGS_HW_PRESENT_THREAD` con esos datos: activarlo solo si `480p_hilo` gana en la Ally y no pierde en el banco.
     - Para 13 W hace falta bajar el trabajo del hilo de emulación ≈3 ms (VU1 ≈8 ms). Candidatos medidos: escrituras de `r.vf` en la VU1, macros VU0 con flags perezosos. Antes, confirmar con `480p_max` del kit.
   - HECHO, F7.8 (D-F7-14): audio con hilo GS, control dinámico de velocidad (0 subdesbordamientos) y audio activo por defecto. Falta la escucha física del usuario.
   - HECHO, F7.6 (D-F7-11): métricas de estabilidad, `latency_ms`, `T4_DELAY_TEST` y pruebas del pacer (0 ráfagas).
     - 480p con pacer: 59,1 fps, trabajo P50 16,8 ms; todavía no son 60 estables.
     - PAL50: tiempo real.
4. Siguiente: F7.7 (hardware modesto, afinidad, pruebas físicas en Ally X; pedirlas al usuario), certificación final, recuperación desde un clon limpio e informe. Si se busca más margen en 480p: macros VU0 con flags perezosos, escrituras de `r.vf` en la VU1 o IN-512 para CT16.
3. Candidato sin hacer: IN-512 para objetivos CT16 en IronGS (≈1,2 ms de espera en el hilo GS).

**No repetir:**
- `__restrict` en las funciones generadas: neutro.
- Generar un parche nuevo de `deps/` con `git diff` directo: incluye toda la serie. Hay que hacer el diff contra el pin más los parches previos, aplicados en un directorio temporal.
- Correr `combat_full` con GS por software; usar `--gs irongs --expect-vk`.
- Lanzar `t4native` a mano sin `--memcard`.

---

## Entrada anterior — 2026-12-06 (Claude, F7 «Vértigo de Acero»: F7.1–F7.3 hechas, F7.4 empieza)

**Tarea actual:** F7, rendimiento. **EN CURSO.** AOT de VU1 certificado y activo por defecto; resultados registrados (D-F7-1 a D-F7-5) antes de optimizar. F8 y F9 no iniciadas.

**Procesos activos:** ninguno. **Temporales:** `build/diag/f7_*`, `build/f7_*` (salidas de las campañas) y `build/f7h`, `build/f7h2`; se borran al cerrar F7.

**Hecho [V]:**
- **F7.1:** `tools/vu_aot.py` reconstruye la imagen de VU1 desde `.vudata` (sin ejecutar el juego), escribe las 17 entradas del lock y ejecuta `vurecomp` (43 programas, determinista). `native/vu1_aot.cpp` + biblioteca `t4vu1`; AOT por defecto, `T4_VU1_AOT=0` = intérprete.
- **F7.2 (parche 0006):** `PS2_VU_CHECK=<n>` compara cada n llamadas con el intérprete (registros, 16 KiB, cada XGKICK; cadena compilada incluida); `PS2_VU_CHECK_INJECT` (controles negativos); `PS2_VU_PROFILE=1` (tiempo exclusivo por entrada y XGKICK aparte). Fallo de flags de `vurecomp` encontrado y corregido (`fon`). 0 divergencias en 34,6 M llamadas.
- **F7.3:** combate PAL50 16,4 → 40,5 fps (VU1 49,4 → 13,2 ms); 480p 11,8 → 30,9 fps (VU1 71,5 → 19,4 ms). El 45 % del tiempo VU1 es XGKICK (GIF y GS síncronos).

**Siguiente acción exacta:**
1. F7.4, candidato A: `Vu0Regs &__restrict r` en las funciones generadas (copia preparada en el scratchpad de la sesión; si no está, editar la línea `std::string o = std::format("void {}(Vu0Regs &r, ...` de `vurecomp.cpp`). Medir A/B (3+3, `perf_baseline.py`, y `--route 480p`) y certificar con `PS2_VU_CHECK=1` en las 5 referencias.
2. Candidato B: flags vectorizados y sin `fl.set_mac` en programas sin lectores de flags.
3. Después, F7.5 (IronGS, PATH1).

**No repetir:**
- Dar por buena la traducción de F4: no era equivalente (flags).
- Correr `combat_full` con GS por software (más de 30 min); usar `--gs irongs --expect-vk`.
- Medir con `T4_VU1_AOT` sin fijar: ahora el AOT es el valor por defecto; el intérprete es `T4_VU1_AOT=0`.
- Lanzar `t4native` a mano sin `--memcard`: el guion de 480p cae en PAL50.
- Regenerar el parche 0006 con `git diff` en `deps/`: incluiría 0001–0005. Hay que hacer el diff contra copias previas a 0006.

---

## Entrada anterior — 2026-12-06 (Claude, cierre de F6 «Sincronía de Acero»)

**Tarea actual:** F6, capa audiovisual. **CERRADA, GO para F7.** Informe: `reports/INFORME_OPERACION_SINCRONIA_DE_ACERO_F6.md`. F7, F8 y F9 no iniciadas (necesitan autorización).

**Últimos commits:** IronGS `f3c0d5a` (IN-543); proyecto `a76293d` (código, parches 0004/0005, referencias) y el de documentación de cierre. Todo publicado en `main`.

**Procesos activos:** ninguno. **Temporales:** borrados (`build/f6`, `build/diag/f6_*`, PNG, WAV). Queda `build/jugar.cmd` (no versionado) para las pruebas físicas.

**Hecho [V]:**
- **Prueba física de F5:** teclado, mando (DualSense) e imagen/F11 correctos.
- **Escucha física del audio con reverberación** (PAL50, `jugar.cmd audio`, 2026-12-06): suena bien según el usuario. La sesión tuvo 292 subdesbordamientos y 28,9 s de retraso acumulado en los tramos de combate por debajo de tiempo real (VU1, F7); 0 lotes descartados.
- **Progresivo por defecto (D-F6-1):** el host responde al selector del propio juego y confirma el SetGsCrt del juego. `video_mode = progressive|pal60|pal50|selector`.
- **SPU2 (D-F6-2), parche 0004:**
  - Tekken 4 usa reverberación SPACE en los dos núcleos, y antes sonaba seca;
  - se añaden la reverberación, MMIX/VMIX y el núcleo 0 → núcleo 1;
  - versión de estado 8.
- **Audio del host (D-F6-3):** cebado de 40 ms. 0 cortes a tiempo real. Desactivado por defecto hasta F7.
- **Ritmo (D-F6-4):** sin ráfagas de recuperación. `t4native.ini` (D-F6-5).
- **Instrumentación (D-F6-6):** IN-543 y parche 0005. Combate: VU1 48,8 de 60,1 ms por fotograma.
- **Referencias:**
  - `mode_480p` y `mode_pal60` nuevas, en software y Vulkan;
  - `vulkan/combat_full` renovada con evidencia frente al software.
  - 211/211. Recuperación: OK desde GitHub en 13,2 min (`a76293d`, 211/211, 6 software + 2 Vulkan MATCH).

**Comandos nuevos (Git Bash, raíz):**
- Partida con ventana: `build/jugar.cmd [audio]`. La configuración va en `build/runtime/t4native.ini`, que se crea al primer arranque.
- Tiempos por subsistema: `T4_STATS=build/x.json T4_FRAMETIMES=build/x.csv`. Las columnas son `iop_ms, spu2_ms, vu0_micro_ms, vu1_micro_ms`; los totales, `time_*_ms_total` e `irongs_gpu_*`.
- Diagnóstico del SPU2: `PS2_TRACE_SPU2=1` (registros, incluidos los maestros), `PS2_SPU2_LEVELS=1` (niveles, reverberación, recortes) y `PS2_DUMP_AUDIO=f.wav`.

**Siguiente acción exacta:**
1. Usuario: revisar en la web el CI de Actions de IronGS `f3c0d5a` (Windows y Linux). La escucha del audio ya está hecha (suena bien).
2. F7 (rendimiento) cuando se autorice. La prioridad es la VU1 interpretada (81 % del combate, entradas `14A8` y `32A0`, D-F4-8).

**No repetir:**
- Llamar «JIT» a la VU1 nativa: es el intérprete (D-F6-6).
- Juzgar el audio sin mirar `audio_underruns`, `audio_underrun_frames` y `pace_drift_ms`: con el control desactivado (`T4_AUDIO_DRC=0`), los cortes siguen a la deriva del pacer (D-F7-14).
- Encadenar un parche nuevo del runtime con contexto compartido con otro en el mismo fichero: `fetch_deps` verifica cada parche por separado (`apply --reverse --check`).
- Dejar una campaña auxiliar pasar de 30 min: el software de `combat_full` necesita ≈45 min y se cortó a los 30 con los fotogramas ya escritos.

---

## Entrada anterior — 2026-12-06 (Claude, cierre de F5.1 «Espejo de Acero»)

**Tarea actual:** F5.1, anomalías de IronGS. **CERRADA, GO.** Informe: `reports/INFORME_OPERACION_ESPEJO_DE_ACERO_F51.md`. F6 y F7 no iniciadas (necesitan autorización). F5 sigue con su condición: prueba física del usuario.

**Últimos commits:** IronGS `b096d2e` (IN-541, IN-542); proyecto `fe0c99a` (submódulo, diagnósticos, referencias Vulkan) y el de documentación de cierre. Todo publicado en `main`.

**Procesos activos:** ninguno. **Temporales:** borrados (`build/f51`, `build/diag/f51_*`, scratchpad).

**Hecho [V]:**
- (a) No repetibilidad del suelo = WAR dentro de una pasada (mapa de sombras muestreado y luego reescrito; el interlock no ordena lecturas de textura) → IN-541, barrera selectiva.
- (b) Franja negra del 1600 = vértice en x = 2 360 px envuelto a −1 736 px por guardarse XY en int16 → Z falsa abajo → IN-542, sesgo por lote.
- 0/2 400 divergentes por SHA-256 (imagen y memoria GS): PAL50 ×3, FIFO ×2, Mailbox ×2, PAL60 ×2, 480p ×2. CTest 210/210. Software 4/4 MATCH. Vulkan `combat`/`combat_paul` renovadas con evidencia. Rendimiento sin cambio. Recuperación desde GitHub OK (13 min).

**Comandos nuevos (Git Bash, raíz):**
- Hash exacto por fotograma: `T4_HASHES="$(pwd -W)/build/x.txt" T4_HASH_RANGE=1-2400 T4_HASH_VRAM=1 T4_GS=irongs T4_HEADLESS=1 build/runtime/t4native.exe cache/tekken4/SCES_508.78 --disc "$ISO" --frames 2400 --window <--press …>`; comparar con `python tools/hash_diverge.py a.txt b.txt c.txt`.
- A/B de IronGS: `COREGS_CORE2_SAMPLED_WAR=0`; contadores `sampled_war_barriers`, `vertex_biased`, `vertex_overflow` en la línea `[core2]`.

**Siguiente acción exacta:**
1. Usuario: prueba física (ventana, teclado, mando) y revisar en la web el CI de Actions de IronGS `b096d2e` (Windows y Linux).
2. Repetir `vulkan/combat_full` (11 500 fotogramas, >30 min: pedir autorización); si se sale por la franja, renovarla como `combat`.
3. F6 cuando se autorice.

**No repetir:**
- Pensar que IronGS no es repetible: desde `b096d2e` lo es bit a bit (D-F5.1-1).
- Comparar la imagen con ventana con la de sin ventana (escalada a 1 280×960); comparar la memoria GS.
- Generar ediciones de C++ con `\n` dentro de heredocs de Bash (se rompen los literales); usar la herramienta de edición.

---

## Entrada anterior — 2026-12-05 (Claude 2, cierre de F5)

**Tarea actual:** F5 «Integración de IronGS Vulkan». **CERRADA, GO CONDICIONADO para F6.** La condición es la prueba física del usuario (ventana, teclado, mando). F6 no está iniciada y necesita autorización. Informe: `reports/INFORME_OPERACION_PUNO_DE_ACERO_F5.md`.

**Último commit:** el de cierre sobre `42c274c` (`main`, publicado). IronGS sigue en `5aac648`.

**Procesos activos:** ninguno. **Pruebas pendientes:** solo la física del usuario.

**Hecho (todo [V]):**
- **Integración:**
  - Parche 0003 (observador GS).
  - `native/` (`t4native` = `host/main.cpp` del runtime + SDL3 + IronGS).
  - SDL3 fijado.
  - `build_runtime.py` construye un solo árbol.
- **Simulación con IronGS idéntica** en las 5 referencias. Partida completa con IronGS ×3.
- **Referencias de software:** las 4 dan MATCH con el `ps2run` nuevo.
- **Referencias Vulkan:** 5, con su réplica.
- **Modos:** PAL50, PAL60 y 480p llegan al combate.
- **Ventana:** mailbox, ritmo exacto.
- **Entrada:** ruta en vivo certificada.
- **Audio:** experimental.
- **Rendimiento:** línea base medida.
- **Recuperación desde GitHub:** OK en 14,5 min.
- **Almacenamiento:** 4,98 GB.

**Comandos (Git Bash, raíz; `ISO` como en la entrada de F4):**
- **Jugar:**
  ```
  T4_GS=irongs build/runtime/t4native.exe cache/tekken4/SCES_508.78 --disc "$ISO" --window
  ```
  - Opciones: `--fullscreen`, `T4_AUDIO=0` (el audio está activo por defecto desde F7.8).
  - Teclado: flechas, Z = ×, X = ○, A = □, S = △, Enter = Start, Q/W = L1/R1, 1/2 = L2/R2, F11 = pantalla completa, Esc = salir.
  - Comprobar el nombre exacto del ELF en `cache/tekken4/`.
- **Referencia IronGS:**
  ```
  python tools/run_diag.py --iso "$ISO" --label x --gs irongs --script <guion> --frames 2400 --frame-every 100 --expect-vk games/tekken4/vulkan/<lock> --expect-sim games/tekken4/<lock>
  ```
- **Rendimiento:**
  ```
  python tools/perf_baseline.py --iso "$ISO" --window
  ```
  Necesita la máquina libre.
  - F7.7B: `--fullscreen`, `--route 480p --paced`.
  - `run_diag` pone `T4_INPUT=0` (sin mando en vivo) salvo que se pida otra cosa.
  - En `frametimes.csv`, `lag_ms`, `gs_wait_ms` y `gpu_ms` son de hilos concurrentes: no se suman.

**Siguiente acción exacta:**
1. Que el usuario haga la prueba física: ventana, modos, combate con teclado y con mando, F11, cierre.
2. Si sale bien: el veredicto pasa a GO.
3. Para F6 (cuando se autorice): audio, J2/VS, revisión de campos. Los pendientes de IronGS (repetibilidad, franja del 1600, contadores) van a su repositorio.

**No repetir:**
- Usar `SDL_setenv_unsafe` para opciones de IronGS (no llegan a `getenv`).
- Versionar miniaturas de fotogramas.
- Esperar hashes exactos de IronGS entre ejecuciones.
- Lanzar `perf_baseline` con otras ejecuciones en marcha (comprueba que no las haya).

---

## Entrada anterior — 2026-12-05 (Claude 2, cierre de F4)

**Tarea actual:** F4 «Primer combate nativo». **CERRADA, GO para F5.** F5 NO iniciada: necesita autorización del usuario. Vulkan no activado; IronGS (`5aac648`) e IronRender intactos.

**Hecho en esta sesión (continuación de Claude 1):**
- **Paul con entrada activa [V]:** `combat_paul.lock.json` MATCH en cp2, cp3, cpI (intérprete EE) y cpV (VU1 interpretado). Control negativo (mismo guion sin los golpes): fotogramas idénticos hasta 1900, distintos desde 2000; en 2400 Marduk ≈60 % de vida con entrada, 100 % sin ella.
- **Combate completo y vuelta al menú [V]:** ronda 1 TIME UP (≈5550) → YOU LOSE → ronda 2 (≈5850) → la CPU gana (≈9450) → CONTINUE? 9…1 → GAME OVER (≈10900) → récords Time Attack/Best Survivors → Start (11250) → **Mode Select** (≈11300) → Start → Choose Your Fighter. Primero por cadena de estados (`endF`, `endH`), después desde el arranque: guion `games/tekken4/inputs/arcade_kazuya_full.txt`, lock `combat_full.lock.json` (11 500 fotogramas, cada 250): MATCH en dos ejecuciones recompiladas simultáneas (fullA escribe el lock, fullB es la réplica; 11 500 fotogramas, 67 829 810 324 ciclos, 46 hashes, 0 fallos, 0 fallos de traducción).
- **Segundo escenario [V]:** Practice (Mode Select → 4×abajo; VS Battle se salta) → Kazuya → Paul (3×derecha) → escenario de calle → «Command List» se cierra con **Start** → J1 camina y golpea (contador DAMAGE). Guion `practice_kazuya_paul.txt`, lock `practice.lock.json`: MATCH en pc2, pc3, pcI, pcV.
- **IPU IDEC [V] (D-F4-6):** las 124 IDEC = vistas previas 240×176 de Mode Select (165 macrobloques). El flujo termina con MBAI `1` + ceros + `0x000001B0`; el runtime solo buscaba el código de inicio antes del MBAI → BadCode en el MB 166 → ECD y sin interrupción INTC 8. Salida ya completa (1 309 440 qwords idénticos) y fotogramas idénticos. Parche `patches/ps2-web-recomp/0002-ipu-idec-start-code-after-mbai.patch` (sha256 `3eb82171…`) en `deps.lock.json`. Clase de fallo nueva `ipu_bad_code` (D-F4-7; una clase nueva cuenta como 0 en locks antiguos).
- **Referencias repetidas tras 0002 [V]:** `diag.lock.json`, `combat.lock.json`, `combat_paul.lock.json`: MATCH (mismos ciclos y hashes) → **ningún lock regenerado**. Solo se añadió el metadato `script` a los locks de combate.
- **Recuperación desde GitHub [V]:** `recovery_test.py` (ahora verifica cada parche aplicado por `fetch_deps` y reproduce `combat`, `combat_paul` y `practice` en paralelo) sobre `3286525`: OK en 10 min, 208/208, traducción MATCH, SPIR-V idéntico, 4 locks MATCH, 0 rutas locales, 261 MB, borrado. Log `logs/recovery_test-20261205-183743.log`.
- **VU1 F7 (D-F4-8):** `14A8` (paquete 0x307218, 125 instr., 61,5 %) y `32A0` (0x308C68, 300 instr., 20 %). Sin optimizar.
- `t4lib.start`: log exclusivo por ejecución (antes, ejecuciones paralelas del mismo segundo compartían log).
- **Limpieza:** borrados `build/ipulab` (compilación de laboratorio con volcado IPU, 153 MB), 30+ directorios de `build/diag`, `build/after_logo.state`, salidas `.out`, scripts de certificación y 4 logs de trazas exploratorias (22 MB). Al cierre se borró también todo `build/diag`. Total del proyecto: 4 830 216 842 B.

**Ficheros para continuar (en `build/`, ignorado por Git; memoria del juego: NO versionar):** `build/skip.state` (fotograma 820, pantalla de dificultad) y `build/vs.state` (≈1240, VS de Arcade). Desde `skip.state` los fotogramas son relativos (+820 = absolutos del guion).

**Comandos (Git Bash, raíz):**
- `ISO="$(pwd -W)/Tekken 4 [NTSC-PAL] [Es,Fr,De,En,It]/Tekken 4.iso"`
- Referencia: `python tools/run_diag.py --iso "$ISO" --label x --script games/tekken4/inputs/<guion>.txt --frames 2400 --frame-every 100 --expect games/tekken4/<lock>.json` (`combat_full`: `--frames 11500 --frame-every 250`, ≈25 min).
- Recuperación: `python tools/recovery_test.py --iso "$ISO"` (≈10 min; `--no-combat` omite el combate).
- Laboratorio del runtime sin tocar el árbol fijado: `cmake -S deps/ps2-web-recomp -B build/<lab> -G Ninja …` con las opciones de `build_runtime.py`; restaurar con `git -C deps/ps2-web-recomp checkout <fichero>` (nunca el `dmac.cpp`/`ipu.cpp` parcheados sin reaplicar: `python tools/fetch_deps.py`).

**Siguiente acción (si el usuario autoriza F5):** sonido y vídeo (SPU2, controlador de sonido real, pacer). Pendientes no bloqueantes: paquete VU 435443, Stage 2+ (ganar con guion), VS 2J (el runtime solo inyecta mando 1), 480p con IronGS.

**No repetir:** el diagnóstico IDEC (cerrado, D-F4-6); buscar fallos en EE/JIT de VU; ejecutar certificaciones mientras siga viva otra con la misma etiqueta (comprobar `tasklist` / procesos `ps2run` huérfanos de un relevo anterior); borrar `build/*.out` con ejecuciones en marcha (la salida de consola se pierde; el log de `logs/` sí queda).

---

## Entrada anterior — 2026-12-05 (Claude, F4 EN CURSO — relevo por cuota)

**Tarea actual:** F4 «Primer combate nativo» (AUTORIZADA). **EN CURSO, no cerrada.** No hay GO. Informe F4 aún no escrito (`reports/INFORME_OPERACION_PUNO_DE_ACERO_F4.md`; el mandato llegó cortado en el criterio 8).

**Hecho en F4:**
- `tools/run_diag.py` ampliado (commit f49993e): `--press` / `--axis` repetibles, `--script` (líneas `--press SPEC`), `--save-state FRAME:FICHERO` (relativo a `build/diag/<label>/`), `--load-state`, `--png` (copias PNG para inspección), `--trace=--flag-de-ps2run`. El resumen añade `inputs`.
- **F4.1 modos de vídeo [V]:** selector en fotograma 100; cursor por defecto PAL50.
  - PAL50: `--press 150:cross --press 300:cross` (el aviso «Starting game under normal display mode» espera un botón). SetGsCrt (1, 3, 1). 5 898 248 ciclos/fotograma = 49,9999 Hz.
  - PAL60: `--press 150:down --press 170:cross --press 260:left --press 280:cross`. Aparece el diálogo «Display mode changed… Start game? Yes / No» con el cursor en **No** y sin tiempo límite; hay que pulsar left + cross. SetGsCrt (1, 2, 1). 4 915 284 ciclos = 59,999 Hz.
  - Progresivo: `--press 150:down --press 165:down --press 185:cross --press 260:left --press 280:cross`. SetGsCrt (0, 0x50, 1) = 480p, **59,999 Hz** (el runtime modela 60 Hz exactos: `hw.cpp` pone PAL solo si mode == 3; el hardware NTSC/480p real es 59,94 Hz [H]). Actividad de IPU y DMA idéntica a PAL60: el juego avanza. El volcado de diagnóstico muestra 640×199 de un solo color = **limitación del GS de diagnóstico** (decodificación DISPLAY en 480p), no del juego.
  - Arranque directo en progresivo (sin implementar): macro de entrada en el selector (fotogramas 150–280). Alternativa futura: `--patches` del runtime sobre la variable del selector (sin investigar).
- **F4.2 recorrido [V]:** namco (≈400) → vídeo de introducción (≈700–6700, IPU activa sin fallos; en el volcado sale **gris**: el vídeo se sube como tiras 16×448 PSMCT32 a DBP 0 y se dibuja con sprites sobre el framebuffer PSMCT16 de FBP 0xD2; el rasterizador de software no lo muestra [H: limitación del GS de diagnóstico, verificar con IronGS]) → título «PRESS P1 START BUTTON» (≈7000) → demo de atracción (Paul vs King, se queda en la pantalla VS).
  - Con Start en el vídeo (fotograma 800): pantalla «Set game difficulty» (primer arranque) → cross → **Mode Select** (Story Battle, Arcade/Time Attack, VS, Team, Survival, Practice, Training, Tekken Force, Options) → down + cross = **Arcade** → Choose Your Fighter (Kazuya por defecto) → cross → **VS «Stage 1» Kazuya vs Marduk** → **BLOQUEO** en la carga del escenario (pantalla VS desvanecida en blanco indefinidamente). La demo de atracción se bloquea igual.
- **Causa raíz del bloqueo [V]:** DMA **ch9 (toSPR) en modo cadena con TTE=1** (CHCR 0x145). En hardware, con TTE el tag de 128 bits se escribe en el scratchpad delante de los datos. El runtime (`deps/ps2-web-recomp/runtime/src/dmac.cpp`, `run_chain`) solo transfiere el tag para ch0/ch1 (VIF). El juego (código guest 0x257678–0x2576AC) copia una entrada de lista (0x01D453F0, pasos de 80 B) a SPR con ch9, lee `ld16(SPR)` = QWC del tag como número de qwords y lanza ch8 (fromSPR, helper 0x2338B0) desde SPR+16 hacia el anillo MFIFO (RBOR 0x100000, RBSR 0x7FFF0). Sin el tag, lee el QWC del primer qword de datos (un tag REF de 1636 qw → 0x00B71AF0 DIRECTHL) y copia 1636 qw (26 KB, más que el SPR) → basura en el anillo → VIF1 decodifica `unknown command 0x44000000` y `0x886081D0` (bit de interrupción → VIF1 parado) → el juego espera en 0x233210 un flag que borra el manejador DMAC de ch1/ch2 → cuelgue.
  - Descartado [V]: traducción del EE (idéntico con `PS2_INTERP_RANGE=180000,2b0000`) y JIT de VU (idéntico con `PS2_VU_INTERPRET=1`).
  - Descartado: hipótesis «SPR usado como tubería ch9/ch8 concurrente» (registro de flujo en dmac.cpp). Implementada, no se activó; **eliminada** con `git checkout`.
- **Corrección aplicada** (en `deps/ps2-web-recomp` sin commit; copia versionada en `patches/ps2-web-recomp/0001-dmac-tospr-chain-tte-writes-tag.patch`, aún NO aplicada automáticamente por las herramientas; aplicar con `git -C deps/ps2-web-recomp apply ../../patches/ps2-web-recomp/0001-*.patch`): en `run_chain`, tras el bloque de TTE de VIF: si `tte && ch == 9`, copiar los 16 B del tag a `g_spr[sadr]` y avanzar `g_ch[9].sadr` 16 B. Es el único cambio en ese árbol (`git -C deps/ps2-web-recomp diff`). **Resultado [V]:** desde `vs.state`, 900 fotogramas (hasta el 2140): exit 0, 0 fallos, 0 fallos de traducción, **0 `unknown command`**. El escenario carga, intros de Kazuya y Marduk, «READY?», «FIGHT!» (≈1860), **combate en marcha** (reloj 60→55, sin entrada del jugador: la CPU ataca). 10,7 fps de pared.
  - **Efecto secundario [V]:** la referencia F3 (`diag.lock.json`, 600 fotogramas desde el ELF) da **MISMATCH solo en `frame_sha256`** (los 6 fotogramas); ciclos, fallos y fallos de traducción idénticos. El juego ya usa ch9+TTE antes del selector. En curso: comparar fotogramas con y sin el parche (`build/diag/f3old` y `f3new`, `--keep-frames --png`) para decidir si la referencia se regenera (D-F4-5, pendiente).
- Clasificación de los 82 avisos (F4.5) [V]: 80 `-Wdeprecated-declarations` del CRT de MSVC (getenv 46, strncpy 18, fopen 9, sscanf 4, gmtime 2, fscanf 1), 1 `-Wunused-parameter` y 1 `-Wunused-function` en `gs.cpp`; 0 en el código generado. Gravedad baja; revisar `strncpy` de `state.hpp:40` (terminador nulo).

**Ficheros para continuar (en `build/`, ignorado por Git; contienen memoria del juego: NO versionar ni publicar):**
- `build/after_logo.state` (fotograma 600 PAL50, tras el logo); `build/skip.state` (fotograma 820: vídeo saltado, pantalla de dificultad); `build/vs.state` (≈fotograma 1240 = skip.state + 420: pantalla VS de Arcade, **justo antes del bloqueo**).
- Desde `skip.state`, los fotogramas son relativos: `--press 60:cross --press 150:down --press 180:cross --press 260:cross --press 360:cross --press 460:cross` lleva a la VS de Arcade (Kazuya).

**Comandos exactos (Git Bash, raíz del repo):**
- Compilar: `python tools/build_runtime.py` (NO poner LLVM en PATH: cambia el compilador de CMake y rompe la caché; si pasa, borrar `build/runtime/CMakeCache.txt` y `build/runtime/CMakeFiles`).
- ISO: `ISO="$(pwd -W)/Tekken 4 [NTSC-PAL] [Es,Fr,De,En,It]/Tekken 4.iso"`.
- Reproducir: `python tools/run_diag.py --iso "$ISO" --label vsF --load-state build/vs.state --frames 900 --frame-every 30 --keep-frames --png` y contar `unknown command` en el log; trazas útiles `PS2_TRACE_DMA=1 PS2_TRACE_DMA1=1` (tags de ch1).
- Referencia F3 (debe seguir MATCH): `python tools/run_diag.py --iso "$ISO" --label f3ref --expect games/tekken4/diag.lock.json`.
- Hoja de contactos: script del scratchpad (se pierde); basta con PIL sobre `build/diag/<label>/frames/*.png`.

**Siguiente acción concreta:**
1. HECHO: la corrección TTE desbloquea el combate. HECHO: MISMATCH de la referencia F3 explicado (velo gris de basura sin el parche) y lock regenerado (D-F4-5): MATCH recompilado ×2 + intérprete. HECHO: parche formalizado (D-F4-1, opción a): `deps.lock.json` → `patches`, `fetch_deps.apply_patches` (hash, idempotente, rechaza otros cambios; probado con árbol limpio, parcheado y sucio), `build_runtime` lo exige. `run_diag` cuenta `vif_unknown_command` como fallo.
   - HECHO F4.4 (captura) [V]: `vuF` (vs.state +1200 fotogramas, `--vu-record`, `PS2_VU_COUNT=1`): **16 grabaciones = una sola imagen VU1 de 16 KiB (sha256 ad6526bd…) con 16 puntos de entrada** (0000, 0158, 0298, 0328, 08C8, 0A00, 1300, 14A8, 1890, 18C0, 1BE8, 1DC8, 1F68, 22B0, 2C68, 32A0). `vu_overlays.py match`: los 18 paquetes VU1 presentes; **435443 sigue sin cargarse en combate** (ni los 4 de VU0 en VU1, como es lógico). Frecuencia (2,275 M llamadas): 14A8 1,40 M, 32A0 455 k, 0298/0158 74 k, 1DC8 58 k, 0000 47 k, 2C68 47 k, 0328 44 k, 1BE8 30 k, 18C0 21 k, 1F68 19 k, 22B0 5 k, 1890 3 k. **AOT 0 / JIT-intérprete 100 %** (no hay AOT enlazado; `PS2_VU_CHECK` solo actúa sobre AOT → no aplicable). `vu_overlays.py translate` de las 16 entradas: 4 ficheros, árbol 7148e47c…, IDÉNTICO ×2.
   - HECHO F4.3 (en curso la certificación): guion `games/tekken4/inputs/arcade_kazuya_stage1.txt` (desde el arranque, PAL50 → Mode Select → Arcade → Kazuya → VS → combate; el combate empieza ≈1860). Lock `games/tekken4/combat.lock.json` (2400 fotogramas, cada 100) escrito desde `cb1`. **Certificación [V]: MATCH** en cb2 y cb3 (recompilado, junto con cb1 = 3 ejecuciones), cbI (intérprete EE `180000,2b0000`) y cbV (`PS2_VU_INTERPRET=1`, VU1 interpretado frente al JIT): 2400 fotogramas, 14 155 789 385 ciclos, 24 hashes de fotograma, 0 fallos. Cobertura: un personaje (Kazuya vs Marduk), un escenario, PAL50, ≈540 fotogramas de combate sin entrada del jugador. Pendiente para la certificación de varios personajes/escenarios: más guiones (`games/tekken4/inputs/`) y entrada del jugador durante el combate. Script de certificación en paralelo: `build/cert.sh` (ignorado; trivial de rehacer).
   - **Hallazgo:** con el parche TTE el vídeo de introducción **sí se ve** (volcán, fotogramas 700–800): el «gris» era el velo de basura, no una limitación del GS de diagnóstico (corrige D-F4-4 para el FMV; el 480p sigue pendiente).
   - **F4.5 contadores del combate (`cb1`, arranque → 2400) [V]:** DMA ch0 961, ch1 7 045, ch2 4 792, ch3 (IPU→) 73 778, ch4 (→IPU) 583, ch5–7 (SIF) 0 (SIF por HLE), ch8 646 692, ch9 283 068; **GIF PATH1 6,55 M tags packed** (XGKICK de VU1 en combate; 0 en el arranque), PATH2 429 k packed / 35 k reglist / 193 k image, PATH3 12 k; GS 8,98 M primitivas; VIF0 962 MPG/MSCAL (VU0 activo en combate); VIF1 1,48 M MSCAL·… (ver summary). 0 syscalls sin manejar, 0 accesos no mapeados, 0 fallos IOP, 0 `vif_unknown_command`, 0 fallos de traducción.
   - **PROBLEMA ABIERTO (real, sin diagnosticar) — IPU IDEC:** `[ipu] commands 1:124` y **124 × `[ipu] bad code in command 0x10010000`**: **todas** las IDEC (decodificación intra, cmd 1) lanzan BadCode → ECD (`deps/ps2-web-recomp/runtime/src/ipu/ipu.cpp:555`). Las de vídeo (BDEC/VDEC/FDEC) van bien. [H] imágenes fijas comprimidas (fondos/texturas de menú) que no se decodifican, o fin de flujo legítimo; comprobar qué pinta el juego con esos datos y revisar la implementación de IDEC (tablas, `MBAI`, `DTD/SGN/QSC` de 0x10010000). No es un `FAULTS` aún: añadirlo como clase cuando se aclare.
   - **Fin de ronda [V]** (`fightL`, sin entrada): ronda 1 → reloj a 00 (≈5550) → «TIME UP» → «YOU LOSE» (≈5700) → **ronda 2 «FIGHT!» (≈5850)** → combate sigue a 6900 sin fallos. Falta ver fin de combate, «Continue?» y vuelta al menú (seguir `fightL` o cargar `build/diag/fightL/mid.state` = vs.state+4000).
   - EN CURSO al agotar la cuota: `build/certp.sh` (cp2, cp3, cpI, cpV contra `games/tekken4/combat_paul.lock.json`, guion `inputs/arcade_paul_attack.txt`, Paul vs Marduk con J1 atacando; cp1 = la ejecución de referencia). Resultado: `grep compared build/cp?.out`. Informe F4 borrador: `reports/INFORME_OPERACION_PUNO_DE_ACERO_F4.md` (sin GO).
   - **Siguiente acción concreta (Claude 2):** (1) leer `build/cp*.out` y anotar MATCH/MISMATCH; (2) llegar al fin de combate / vuelta al menú (`--load-state build/diag/fightL/mid.state --frames 6000 --frame-every 150 --keep-frames --png`); (3) diagnosticar IPU IDEC; (4) otro escenario (rival distinto: ganar ronda o modo VS/Practice); (5) F4.7: recuperación desde GitHub con `combat*.lock.json`, limpieza de `build/diag/*` y estados, almacenamiento < 15 GB.
   - (histórico) `build/diag/fightL` = 9000 fotogramas sin entrada desde `vs.state` (guarda `build/diag/fightL/mid.state` en +4000) para ver fin de ronda / combate / continuar.
2. Si pasa: decidir cómo versionar el cambio del runtime (D-F4-1: parche en `patches/ps2-web-recomp/` aplicado por `fetch_deps`/`build_runtime` con hash, o fork con historial según D-F2-2; **la creación de un repositorio nuevo requiere permiso del usuario**).
3. Continuar F4.2: combate completo (entrada del jugador por guion), fin de ronda, fin de combate, vuelta al menú; luego F4.3–F4.7.

**No repetir:** buscar el fallo en el EE o en el JIT de VU; la hipótesis de tubería SPR; poner LLVM en PATH para `build_runtime.py`; `cat > /dev/null` en comandos (se queda esperando stdin).

---

## Entrada anterior — 2026-12-05 (Claude, cierre de F3.0)

**Tarea actual:** cierre de F3.0. **F3 CERRADA, GO definitivo.** La F4 no se ha iniciado y necesita autorización.

**Hecho:**
- Causa (log real aportado por el usuario): el runner usaba Clang 20 y la MSVC STL 14.52.37025 exige Clang 22+ (STL1000).
- IronGS `5aac648`: solo `.github/workflows/build.yml`. LLVM 23.1.4 (MSI oficial, SHA-256 fijado, `msiexec /a` en `RUNNER_TEMP`), `-DCMAKE_CXX_COMPILER` explícito, comprobación de versión en CMake y paso «Compiler report».
- Actions run `47535488322`: Windows OK (208/208; 66 fixtures de GPU omitidos por falta de driver, como siempre) y Linux OK (137/137, GCC 15.2.0).
- Principal `d6a11f0`: submódulo → `5aac648`. Recuperación desde GitHub OK (`logs/recovery_test-20261205-161923.log`): 208/208, árbol MATCH, SPIR-V idéntico, `diag.lock.json` MATCH.
- Almacenamiento 4 742 845 922 B; temporales borrados.

**Siguiente acción exacta (si el usuario autoriza la F4):** selección de modo con `--press` en el selector, trazas de menús y combate, captura de VU1 y sumidero de GS hacia IronGS (informe F3 §9). Antes de trabajar: `git pull --recurse-submodules`.

**Notas:** para ver Actions de los repositorios privados, el usuario inicia sesión en GitHub en el panel del navegador; el log crudo de un job se obtiene en la página con `fetch('/<owner>/<repo>/commit/<sha>/checks/<job>/logs')`. Nunca usar el token de GCM fuera de Git. Aviso pendiente: Node.js 20 en `actions/checkout@v4` y `ilammy/msvc-dev-cmd@v1` (riesgo R7).

---

## Entrada anterior — 2026-12-05 (Claude, F3)

**Tarea actual:** F3, «Activación del runtime nativo». COMPLETADA salvo F3.0 (cerrada después, ver la entrada de arriba).

**Hecho:**
- `tools/build_runtime.py`: compila el runtime fijado + 75 unidades → `build/runtime/ps2run.exe`. 0 errores y sin modificar nada.
- `tools/run_diag.py`: desde la entrada del ELF hasta el selector de modo de vídeo del juego. 600 fotogramas, 50,0000 Hz exactos, 0 fallos. Determinista e idéntico al intérprete. Lock en `games/tekken4/diag.lock.json`.
- `tools/vu_overlays.py`: 23 paquetes MPG (18 VU1, 4 VU0, 1 sin cargar); vurecomp determinista.
- Subsistemas auditados con actividad medida (informe F3 §4). MFIFO en uso.
- Recuperación desde GitHub (`09cdd0e`): OK, con runtime y ejecución de referencia MATCH.

**Bloqueo (lo resuelve el usuario):** F3.0, log del job de Windows de GitHub Actions de `Isaaki87/IronGS`. Basta con iniciar sesión en GitHub en el panel del navegador de Claude o pegar el log. El upstream `7b9a763c` pasaba; la reproducción local pasa.

**Siguiente acción exacta:**
1. Leer el log del job fallido.
2. Corregir lo mínimo en IronGS.
3. Hacer push de IronGS y actualizar el submódulo en el principal.
4. Ejecutar `recovery_test.py`.
5. Actualizar el informe F3 §2 y §10.

**No repetir:** la reproducción local del CI (pasa); la auditoría de overlays por secciones DVP (la autoridad es `.vudata`); `cmake --build -k` (usar `-- -k 0`).

---

## Entrada anterior — 2026-12-05 (Claude, cierre definitivo F2)

**Tarea actual:** cierre de la F2. **COMPLETADA. Veredicto: GO para F3.** La F3 no se ha iniciado y necesita autorización.

**Hecho en el cierre:**
- Autenticación: Git Credential Manager ya tenía acceso a la cuenta; no hizo falta intervención.
- Publicados (privados; la API anónima responde 404): `Isaaki87/IronGS` (`main` `737b4d8a…`, etiqueta `coregs-base-7b9a763c`, historial completo de CoreGS) y `Isaaki87/Tekken4NativeRecomp` (`main`, submódulo `irongs` fijado en `737b4d8a…`). `git ls-remote` coincide con lo local.
- Escaneo de todo el historial publicado (3 + 16 commits): ni ISO, ELF, DATA, IRX, estados, capturas ni credenciales; ningún blob > 500 KB en el principal.
- `recovery_test.py` desde GitHub, directorio limpio, sin `insteadOf`: OK en 4 min. 208/208 en serie (179 s), árbol generado MATCH/IDENTICAL (77 ficheros), SPIR-V 38/38 idéntico, 0 rutas locales, 204 MB, directorio borrado.
- Temporales eliminados (scratchpad de la sesión). Se conservan `build/` y `generated/` como estado de trabajo regenerable (`tools/clean.py` los borra).

**Siguiente acción exacta (si el usuario autoriza):** F2b (análisis PAL sin ejecutar) o F3 según decida el usuario. Antes de trabajar: `git pull --recurse-submodules`.

**No repetir:** la auditoría F2.1, la publicación, la prueba de recuperación de F2; CTest con `-j` > 1; rutas con comas o corchetes sin `pwd -W`; Python con barras invertidas en heredocs de Bash.

---

## Entrada anterior — 2026-12-05 (Claude, sesión F2)

**Tarea actual:** F2, «Fundación tecnológica de Tekken 4 Native Recomp e IronGS».
- **EJECUTADA, NO CERRADA.** Falta publicar los dos repositorios en GitHub (privados) y pasar la prueba de recuperación desde GitHub. Sin eso la F2 no se cierra (mandato).
- No iniciar la F3.

**Hecho:**
- F2.1: auditoría de procedencia y similitud (L1↔L2, rc15↔L2 inicial, cabeceras, PCSX2 v2.8.2 y paraLLEl-GS). Sin riesgo material. `audit/f2/`, informe F2 §1, `DECISIONES_TECNICAS.md` §9.
- F2.2: repositorio principal local (`main`, commits `5f15b53` y siguientes) con `irongs/` como submódulo (`737b4d8`). Escaneo: sin ISO, ELF, DATA, código generado ni credenciales.
- F2.3: IronGS con Khronos Vulkan-Headers, cargador dinámico, ruta escalar ARM64, perfil GT4 opcional, NOTICE/IRONGS.md. CTest 208/208 en serie.
- F2.4: `tools/disc.py` (verify / extract-elf), `games/tekken4/*`, `tools/build_recomp.py`, `tools/gen_recomp.py` (determinista, árbol `2d115344…`).
- F2.5: `tools/clean.py`, `tools/recovery_test.py`; validada con un clon local (sustituyendo la URL del submódulo); OK.

**Bloqueo (lo resuelve el usuario):**
- Crear en GitHub dos repositorios **privados y vacíos** (sin README, sin licencia): `Isaaki87/Tekken4NativeRecomp` e `Isaaki87/IronGS`, y autenticar Git en este equipo (Git Credential Manager abre el navegador en el primer push; `gh` no está instalado). Si se usan otros nombres, cambiar `.gitmodules`, `git remote set-url origin …` en ambos repositorios y hacer commit.

**Siguiente acción exacta tras el desbloqueo:**
1. `git -C irongs push -u origin main --tags` y `git push -u origin main`; comprobar con `git ls-remote` que `main` apunta a los mismos commits.
2. `python tools/recovery_test.py --iso "<ruta de la ISO>"` (sin `--url`: usa `origin`). Pruebas completas de GPU: unos 5 minutos más.
3. Rellenar en el informe F2 §5 las URL, los commits remotos y el resultado; actualizar el veredicto y `ESTADO_PROYECTO.md`.

**No repetir:**
- La auditoría F2.1 (el checkout de PCSX2 ya está borrado; los resultados están en `audit/f2/`).
- Ejecutar CTest de IronGS con `-j` mayor que 1: los fixtures de GPU compiten por el dispositivo.
- Pasar rutas con comas o corchetes desde Git Bash sin `pwd -W`.
- Escribir Python con barras invertidas dentro de heredocs de Bash: la herramienta convierte las barras dobles en simples (y `\0` en un byte NUL). Usar Write/Edit.

---

## Entrada anterior — 2026-12-05 (Claude, sesión F1)

**Tarea actual:** F1, «Certificación de los cimientos tecnológicos».
- **COMPLETADA**, con veredicto **GO CONDICIONADO**.
- La F2 no se ha iniciado y necesita la autorización del usuario y las decisiones D-F1-1 a D-F1-4.

**Trabajo completado en F1:**
- **F1.1, licencias.**
  - Se han identificado dos linajes de CoreGS:
    - L1 (MIT): GT4Recomp @ `b0008e8a`.
    - L2 (Apache-2.0): `moesuito/coregs` @ `7b9a763c`.
  - Hay una tabla de componentes con licencias y atribuciones. El análisis de GPL y LGPL y la valoración de la sala limpia, incluido el problema de Q-GSDX-COMPARISON, están en `DECISIONES_TECNICAS.md` §2.
- **F1.2, arquitectura de IronGS.**
  - Separación en módulos, tareas del fork, aislamiento de GT4 y evaluación del interlock: el interlock es la ruta principal y tiene respaldos validados por un oráculo. Ver §4.
- **F1.3, procedimiento PAL.** Análisis estático del ELF y procedimiento de recompilación en 8 pasos. Ver §5.
  - Overlays en `.vudata`.
  - SetGsCrt en `0x280BE0`, con el modo de vídeo decidido en tiempo de ejecución.
  - No hay IRX incrustados.
  - Unos 145 syscalls.
- **F1.4 y F1.5, recuperación y almacenamiento.**
  - Qué se versiona y qué se regenera, versiones fijadas, reconstrucción en 6 pasos y prueba obligatoria. Ver §6.
  - Almacenamiento actual: 4,2 GiB (es la ISO); quedan 303 GB libres en C:.
- Informe `reports/INFORME_OPERACION_PUNO_DE_ACERO_F1.md`.

**Resultados verificados:**
- Todas las versiones y los SHA de §6.2.
- clang 23.1.4 instalado en `C:\Program Files\LLVM`.
- MSVC 14.44.35207 y Windows SDK 10.0.26100.0.
- CMake 4.4.4 y Ninja 1.13.2.
- **No hay Vulkan SDK instalado**: falta en `C:\VulkanSDK`.

**Hipótesis pendientes:**
- Si RADV (Steam Deck) expone el interlock.
- Si ROAA sirve en Android.
- Si L2 contiene las correcciones de `hw_gs` hasta `cb1704b`.
- Si el grupo de overlays 1 es VU1 y el 2 es VU0.
- Si hay selector de 60 Hz.
- Dónde están los IRX de sonido, pad y tarjeta.
- Si DATA.BIN está comprimido o cifrado.
- Si `1cd38872` es la corrección del salto en la última instrucción de una unidad.
- La revisión de la ISO en Redump.

**Bloqueos:**
- Decisiones D-F1-1 (base y licencia de IronGS), D-F1-2 (riesgo de sala limpia), D-F1-3 (auditoría de similitud contra PCSX2) y D-F1-4 (SDL3).
- Autorización de la F2.
- Instalar el Vulkan SDK 1.4.363.1, una descarga grande que también necesita autorización.

**Siguiente acción exacta, si el usuario autoriza la F2:**
1. Crear el repositorio privado en GitHub.
   - `gh` no está instalado. Hay que preguntar cómo crearlo: instalar gh o usar la web.
   - Los commits se hacen con `-c user.name=Isaac -c user.email=<del usuario>` en cada orden, como en TTT.
2. Escribir `deps.lock.json` y `toolchain.lock.json` con los valores de §6.2.
3. Traer L2 @ `7b9a763c` (≈1,3 MB) y hacer el diff contra L1 por la API.
4. Ejecutar la auditoría de procedencia (§4b.3) **antes** de modificar IronGS.

**Archivos relevantes:**
- `docs/DECISIONES_TECNICAS.md` §2, §4, §5 y §6.
- `reports/INFORME_OPERACION_PUNO_DE_ACERO_F1.md`.
- Script de análisis del ELF usado en F1: estaba en el scratchpad de la sesión, que no se conserva. Se rehará como `tools/elf_analyze` en la F2b.

**No repetir:**
- El hash de la ISO.
- La investigación web de linajes y licencias de CoreGS (los SHA están en §2.1).
- La lectura de Q-GSDX-COMPARISON. Además, el agente que escriba código de IronGS **no** debe leerlo: queda en cuarentena.
- La búsqueda de la llamada a SetGsCrt (`0x280BE0`, llamadas desde `0x28AAC8` y `0x28AB40`).
- Clonar GT4Recomp entero. No es necesario.
- Abrir el `.url` que acompaña a la ISO.
