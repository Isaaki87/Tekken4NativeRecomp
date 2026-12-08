# Informe — Preparación de la v0.1.0 privada

Fecha: 2026-12-08. Autor: Claude 1. Mandato del usuario: «Prepara la v0.1.0 Private». La v0.1.0 es la RC2 más las mejoras certificadas de F9–F11; el 16:9 sale como experimental; ACERO HD queda para la v0.1.1.

**No publicada, no fusionada con `main`, sin `recovery_test`**: todo ello espera la autorización expresa del usuario. `main` = RC2 (`d798824`) y `build/runtime` (motor de la RC2) quedan intactos como referencia de seguridad.

## Veredicto

**Paquete privado v0.1.0: GO técnico de laboratorio, con un defecto conocido abierto** (§5). La validación física en la Ally X sigue pendiente (kits `kit_compas`, `kit_nucleo`, `kit_panoramico50`).

## 1. Paquete

- **Ruta:** `C:\Users\isaac\Documents\Codex\2026-12-05\Tekken4NativeRecomp\build\package\Tekken4NativeRecomp-v0.1.0-win64-PRIVADO.zip`
- **Tamaño:** 7 433 851 B. **SHA-256:** `82898e640e1596ec8cc36959c6914170c0330535952a71b0e6f39cd389d77039` (regenerado con la corrección del 16:9; sustituye a `0183e541…`).
- **Contenido** (12 ficheros): launcher `Tekken4Launcher.exe` 0.1.0 (`0c4f514d…`); motor `engine/t4native.exe` (`346d398ba386b88ac87ae89a7231a04b403c23b09c70bdea5f7f9594c908056c`); `LEEME.txt` y `README.txt` (`kits/v010`); licencias (Apache-2.0 del proyecto e IronGS, MIT y BSD-2 de ps2-web-recomp, Zlib de SDL3); `manifest.json` con la revisión `ce1985f`.
- **Sin datos del juego**: `make_package.py` rechaza ISO, ELF, tarjetas, estados y capturas, y vuelve a comprobar el ZIP. El motor lleva código traducido del juego, así que el paquete es privado y no se distribuye. `repo_audit.py`: 141 ficheros versionados, 18 parches fijados, OK.

## 2. Qué entra respecto a la RC2

| Mejora | Origen | En la v0.1.0 |
|---|---|---|
| VU1 en su propio hilo | F9.2 Tridente (parche 0016) | Activo con ≥4 núcleos físicos |
| Despertar del GS por eventos, pacer de una espera, mando tardío, aviso VU | F9.3 Compás (parche 0017) | Activo con ≥4 núcleos físicos |
| Memorias exactas de paleta | F10 Núcleo (IronGS IN-546, IN-547) | Activo siempre |
| 50 Hz progresivo | F11 (IronGS IN-548) | Opción del launcher (por defecto 60 Hz) |
| 16:9 Hor+ | F11 (parche 0018, sondas) | Opción del launcher, **experimental** (por defecto 4:3) |
| Ventana 16:9 a 1280×720 | F11 (`2c1b201`) | Sí |
| Presentación 16:9 por imagen; Hor+ solo en la cámara del escenario | v0.1.0 (`ce1985f`) | Sí: menús, FMV, selección y VS sin deformar; ver el informe de F11 §2.4 |

- **Perfil automático:** `profile = auto | compas | secuencial` (ini) o `T4_PROFILE`. En `auto`, Compás si el proceso puede usar ≥4 núcleos físicos (contados sobre su máscara de afinidad) y, si no, los hilos secuenciales de la RC2, porque con 2 núcleos Compás midió peor (D-F9-3). Cada variable `T4_*` sigue mandando sobre su valor por defecto; `COREGS_CLUT_DECODE_MEMO=0` y `COREGS_CORE2_PALETTE_KEY_MEMO=0` apagan Núcleo.
- **Cambio en IronGS (`3cd71b5`):** el interruptor `COREGS_CLUT_DECODE_MEMO` se leía en la inicialización estática, antes de `main`, así que el anfitrión no podía activarlo. Ahora se lee en el primer uso. Sin cambio de comportamiento con el mismo valor.

## 3. Certificación del motor v0.1.0 (sin variables de entorno: valores por defecto)

- **7/7 referencias MATCH** (`diag`, `combat`, `combat_paul`, `practice`, `mode_480p`, `mode_pal60`, `combat_full`): simulación exacta y rejilla de color 4×4 con diferencia máxima 0; Compás activo (VU1 en hilo, pacer hr, GS por eventos, aviso VU).
- **144/144 imágenes completas idénticas** (SHA-256) a las del motor F11 sin Núcleo: Núcleo es exacto.
- **Perfil secuencial forzado** (`T4_PROFILE=secuencial`): `combat` y `mode_480p` MATCH, hilos de la RC2.
- **Control negativo** (`COREGS_CLUT_DECODE_MEMO=neg`): detectado en `combat` (diferencia 105) y `mode_480p` (113). Demuestra que la memoria de paleta está activa por defecto con la lectura diferida.
- **Perfil por topología** (máscara de afinidad): 16t → Compás (8 núcleos); 4C/4T → Compás (4); 2C/4T → secuencial (2); 2C/2T → secuencial (2).
- **Launcher 0.1.0:** autoprueba con la ISO **RESULT PASS**.
- **Modos F11** (motor F11, mismas rutas de código): 50p 4:3 GO, 16:9 experimental; ver `reports/INFORME_OPERACION_ACERO_PANORAMICO_50_F11.md`.

- **Tras la corrección del 16:9 (`ce1985f`):** la ruta 4:3 no cambia (24/24 imágenes de `combat` idénticas, MATCH en `combat`, `combat_full` y `mode_480p`), así que la certificación anterior sigue valiendo.

## 4. Rendimiento

Sin campaña nueva: Compás (F9.3, F11), Núcleo (F10) y los modos F11 ya están medidos en 16t, 4C/4T, 2C/4T y 2C/2T. Una sesión de comprobación acompasada del motor final en 4C/4T (480p, ventana, audio) dio P99 16,75 ms en el combate y 0 cortes de audio, pero con un parón de 511 ms (§5).

## 5. Defecto conocido abierto: parones aislados de ≈0,5 s

- **Qué:** una imagen tarda ≈0,5 s; la emulación espera al hilo GS (`lag_ms` 503) mientras todos los hilos están casi parados (VU ocioso 466 ms, CPU del GS normal). No hay corte de audio; el juego se detiene ≈0,5 s y continúa, sin cambiar la simulación.
- **Historial:** F10 (2 en 118 sesiones, 482 y 517 ms), F11 (máximos de 88 ms en 4C/4T y 872 ms en 2C/2T), v0.1.0 (1 en la sesión de comprobación, en mitad del combate). Frecuencia aproximada: 1 cada 20–40 minutos de juego. Solo se ha observado con Compás y Núcleo activos; con la RC2 secuencial no hay datos comparables recientes.
- **Causa:** desconocida [H]. Por instrucción del usuario («no abras nuevas investigaciones») no se ha investigado.
- **Opciones para la publicación (decisión del usuario):**
  1. Publicar con Compás por defecto (como está) y el parón documentado como limitación conocida.
  2. Publicar con el perfil secuencial por defecto (cambio de una línea en el valor por defecto del perfil y nueva compilación) y Compás como opción. Se pierde la mejora de ritmo de F9.3 hasta encontrar la causa.
  3. Investigar la causa antes de publicar (operación propia).

## 6. Pendiente para publicar (todo con autorización expresa)

1. Decidir sobre el §5.
2. Validación física (Ally X: `kit_panoramico50`, y si se quiere `kit_compas`/`kit_nucleo`).
3. Fusionar `v010-privada` (principal `3cd897b`, IronGS `3cd71b5`) con `main`.
4. `recovery_test`.
5. Bloqueos legales previos señalados en el cierre de la RC2 (decisión del usuario).
6. Publicación.

## 7. Commits y compilación

- Principal `v010-privada`: `3cd897b` (desde `f11-panoramico50` `8bbe0a5`), `0d0ff06` (informe), `ce1985f` (corrección 16:9), más el commit de documentación.
- IronGS `v010-privada`: `3cd71b5` (desde `caf161d`).
- Dependencias: ps2-web-recomp `d8a0a452` + parches 0001–0018 (`deps.lock.json`); checkout de `deps/ps2-web-recomp` en pin + 0001–0018.
- Compilar: `python tools/build_runtime.py --build-dir build/v010/bin --target t4native`; `python tools/build_launcher.py --out build/v010/launcher --self-test <iso>`; `python tools/make_package.py --version 0.1.0 --engine build/v010/bin/t4native.exe --launcher build/v010/launcher/Tekken4Launcher.exe --texts kits/v010`.
- Tamaño: proyecto 5,9 GB (límite 15 GB); `build/v010` 123 MB; paquete 7,4 MB.
