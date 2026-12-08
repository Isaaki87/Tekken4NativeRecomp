# Estado del proyecto — Tekken 4 Native Recomp

Última actualización: 2026-12-08 (v0.1.0 «First Strike» publicada como código fuente: `main` y etiqueta `v0.1.0`, sin binarios, repositorios privados hasta que el usuario cambie su visibilidad; `README.md`, `CHANGELOG.md`, `docs/BUILDING.md`; informe `reports/INFORME_PUBLICACION_V0_1_0.md`. Antes: v0.1.0 privada preparada en la rama `v010-privada`, paquete `build/package/Tekken4NativeRecomp-v0.1.0-win64-PRIVADO.zip` (`82898e64…`, con la corrección de la presentación 16:9 `ce1985f`), sin publicar ni fusionar; defecto conocido abierto: parones aislados de ≈0,5 s; informe `reports/INFORME_PREPARACION_V0_1_0_PRIVADA.md`. F11 «Acero Panorámico 50»: 50p 4:3 GO de laboratorio, 16:9 GO PARCIAL experimental (HUD sobre 3D estirado), launcher GO, prueba física pendiente (`build/kit_panoramico50.zip`), rama `f11-panoramico50`, informe `reports/INFORME_OPERACION_ACERO_PANORAMICO_50_F11.md`. Decisión del usuario: v0.1.0 = RC2 + mejoras certificadas de F9–F11, 16:9 experimental; ACERO HD en la v0.1.1; sin publicar, fusionar ni `recovery_test` sin autorización expresa. F10 «Núcleo de Acero»: memorias exactas de paleta en IronGS (IN-546, IN-547), experimental en la rama `f10-nucleo`, GO PARCIAL de laboratorio, pendiente la prueba física (`build/kit_nucleo.zip`), informe `reports/INFORME_OPERACION_NUCLEO_DE_ACERO_F10.md`; F9.3 «Compás de Acero»: despertar del hilo GS por eventos, pacer de una espera, mando tardío y aviso en cada envío al anillo VU sobre Tridente, experimental en la rama `f93-compas`, GO de laboratorio condicionado a la prueba física con ≥4 núcleos (`build/kit_compas.zip`); F9.2 «Tridente de Acero»: VU1 en su propio hilo, experimental en la rama `f92-tridente`, GO de laboratorio condicionado a la prueba física en la Ally X con batería (`build/kit_tridente.zip`); F9.1 «Pulso de Acero» cerrada. La RC2 sigue intacta y sin publicar; pendiente su validación física. Informes `reports/INFORME_OPERACION_PULSO_DE_ACERO_F9_1.md` y `reports/INFORME_OPERACION_TRIDENTE_DE_ACERO_F9_2.md`).

## Fase actual

- **F0** (investigación): COMPLETADA. Informe: `reports/INFORME_OPERACION_PUNO_DE_ACERO_F0.md`.
- **F1** (certificación de los cimientos): COMPLETADA, GO CONDICIONADO. Informe: `reports/INFORME_OPERACION_PUNO_DE_ACERO_F1.md`. Las decisiones D-F1-1 a D-F1-4 quedaron resueltas en el mandato de la F2.
- **F2** (fundación): **COMPLETADA, GO para F3**. Informe: `reports/INFORME_OPERACION_PUNO_DE_ACERO_F2.md`.
  - F2.1 auditoría de procedencia: sin riesgo material. Evidencia en `audit/f2/`.
  - F2.2 publicados (privados): `https://github.com/Isaaki87/Tekken4NativeRecomp` (`main` = `f10fc46` verificado en la prueba; los commits de documentación posteriores también publicados) e `https://github.com/Isaaki87/IronGS` (`main` = `737b4d8`, etiqueta `coregs-base-7b9a763c`), verificados con `git ls-remote`.
  - F2.3 IronGS: clang 23.1.4, cabeceras de Khronos, glslang 16.7.0; CTest 208/208 en serie; ruta escalar y comprobaciones ARM64 y Linux superadas.
  - F2.4 recompilación PAL: ISO verificada, solo el ELF extraído, traducción determinista (77 ficheros, árbol `2d115344…`).
  - F2.5 recuperación desde GitHub en directorio limpio, sin sustituciones: OK (208/208, 77 ficheros MATCH, 38 SPIR-V idénticos). Log `logs/recovery_test-20261205-154758.log` (local, no versionado).
- **F3** (runtime nativo): **CERRADA, GO definitivo** para F4. Informe: `reports/INFORME_OPERACION_PUNO_DE_ACERO_F3.md`.
  - `tools/build_runtime.py`: runtime ps2-web-recomp `d8a0a452` (sin modificar) + 75 unidades → `build/runtime/ps2run.exe`. Sin WebGPU ni SDL; GS por software solo para diagnóstico.
  - `tools/run_diag.py`: ejecución controlada desde la entrada del ELF. 600 fotogramas, 3 538 947 437 ciclos, 50,0000 Hz, 0 fallos, 0 misses. Llega al **selector de modo de vídeo del juego** (PAL50 / PAL60 / Progressive). Determinista e idéntica al intérprete (`PS2_INTERP_RANGE` sobre todo el `.text`). Referencia en `games/tekken4/diag.lock.json`.
  - `tools/vu_overlays.py`: el microcódigo está en 23 paquetes VIF MPG de `.vudata`. 18 van a VU1 (cadena VIF1 desde 0x305E50), 4 a VU0 (cadena VIF0 desde 0x3095A0) y 1 no se carga en el arranque. vurecomp es determinista.
  - MFIFO en uso (ch8 → anillo 0x100000, VIF1 encadena desde el anillo); el runtime lo soporta.
  - Recuperación desde GitHub (`09cdd0e`) con runtime y ejecución de referencia: OK.
  - **F3.0 cerrada:** el runner usaba Clang 20 y la MSVC STL 14.52.37025 exige Clang 22+ (STL1000). IronGS `5aac648` fija LLVM 23.1.4 en el workflow (MSI oficial verificado por SHA-256, extraído con `msiexec /a`, CMake obligado a usar ese clang-cl y a identificar 23.1.4). Actions run `47535488322`: Windows 208/208 (66 fixtures de GPU omitidos por falta de driver) y Linux 137/137 (GCC 15.2.0). Submódulo actualizado en `d6a11f0`; recuperación desde GitHub: 208/208, árbol MATCH, SPIR-V idéntico, `diag.lock.json` MATCH.
- **F4** (primer combate nativo): **CERRADA, GO para F5**. Informe: `reports/INFORME_OPERACION_PUNO_DE_ACERO_F4.md`.
  - F4.1 modos de vídeo: PAL50 49,9999 Hz (SetGsCrt 1/3/1), PAL60 59,999 Hz (1/2/1), Progresivo 480p 59,999 Hz (0/0x50/1), elegidos en el selector del juego.
  - F4.2: combate completo desde el arranque: Arcade Kazuya vs Marduk → 2 rondas → CONTINUE? → GAME OVER (≈10900) → récords → Start → Mode Select (≈11300). Practice Kazuya vs Paul (escenario de calle).
  - Runtime ps2-web-recomp `d8a0a452` + dos parches propios fijados por SHA-256 y aplicados por `fetch_deps`: 0001 (ch9 toSPR + TTE escribe el tag; desbloquea la carga de escenario) y 0002 (IPU IDEC termina con el código de inicio tras el MBAI; 124 `bad code` → 0, sin cambio visible).
  - F4.3 referencias (desde el arranque, sin estados): `diag.lock.json` (F3), `combat.lock.json`, `combat_paul.lock.json` (J1 ataca; control sin entrada diverge desde el fotograma 2000), `practice.lock.json`, `combat_full.lock.json` (11 500 fotogramas). MATCH en réplicas recompiladas, intérprete del EE y VU1 interpretado (las de 2400) y tras el parche 0002 sin regenerar ninguna.
  - F4.4 VU1: una imagen de 16 KiB, 16 entradas; `14A8` (61,5 %) y `32A0` (20 %) = candidatas de F7 (sin optimizar). Paquete 435443 sin localizar.
  - F4.5: clases de fallo de `run_diag` ampliadas con `vif_unknown_command` e `ipu_bad_code`; 0 en todas las referencias.
  - F4.7: recuperación desde GitHub (`3286525`): parches aplicados automáticamente y verificados, IronGS 208/208, traducción MATCH, SPIR-V idéntico, F3 + 3 referencias de combate MATCH, 0 rutas locales, 261 MB.
  - Limitaciones: sin audio (SPU2 en F5), volcado 480p del GS de diagnóstico, solo mando 1, Practice con maniquí, Stage 2+ sin alcanzar.
- **F5** (integración de IronGS Vulkan): **CERRADA, GO CONDICIONADO para F6** (condición: prueba física de ventana, teclado y mando por el usuario). Informe: `reports/INFORME_OPERACION_PUNO_DE_ACERO_F5.md`.
  - **Integración:**
    - Parche 0003 del runtime: observador GS genérico.
    - `native/`: host `t4native` con SDL3 `release-3.4.22` fijado.
    - Backends `T4_GS=irongs|both|software`.
    - IronGS `5aac648` sin cambios.
    - `build_runtime.py` genera `ps2run` y `t4native` en un solo árbol.
  - **Simulación con IronGS idéntica** en `diag`, `combat`, `combat_paul`, `practice` y `combat_full` (partida completa hasta Mode Select, ×3).
  - **Referencias:** las 4 de software dan MATCH con el `ps2run` nuevo. Hay 5 referencias Vulkan en `games/tekken4/vulkan/` (simulación exacta + color 4×4, D-F5-5).
  - **Ventana:** 6 900 presentaciones Vulkan (mailbox) y ritmo exacto a 50,00/60,00 fps con un monitor de 59 Hz.
  - **Modos:** PAL50, PAL60 y 480p llegan a un combate.
  - **Entrada:** la ruta de teclado en vivo está certificada (MATCH con Paul); dispositivo físico pendiente.
  - **Rendimiento (sin límite):**

| Fase | fps |
|---|---|
| Menús y vídeo | 120–190 |
| Carga y VS | 26 |
| Combate | 16,5 |

    En combate pesa la VU1 interpretada, unos 51 ms por fotograma (F7).
  - **Audio** (activo por defecto desde F7.8, D-F7-14; `audio = 0` o `T4_AUDIO=0` lo desactiva): sigue al reloj del guest, con control dinámico de velocidad de ±0,5 %. 0 subdesbordamientos en 480p, PAL60, PAL50 y `combat_full` con el hilo GS.
  - **Recuperación desde GitHub** (`42c274c`): OK en 14,5 min, con SDL3, IronGS, `t4native` y prueba Vulkan. 403 MB.
  - **Almacenamiento:** 4 978 855 240 B.
- **F5.1** («Espejo de Acero», anomalías de IronGS): **CERRADA, GO**. Informe: `reports/INFORME_OPERACION_ESPEJO_DE_ACERO_F51.md`.
  - **IronGS `b096d2e`** (submódulo; proyecto `fe0c99a`):
    - IN-541: barrera ante escritura tras lectura de un objetivo muestreado en la misma pasada (la no repetibilidad del suelo: mapas de sombra).
    - IN-542: sesgo de vértice por lote cuando XY de ventana sale de int16 (la franja negra del 1600: un abanico en x = 2 360 px se envolvía).
  - **Determinismo por SHA-256 exacto** de imagen y memoria GS: PAL50 ×3, ventana FIFO ×2 y Mailbox ×2, PAL60 ×2, 480p ×2 → 0/2 400 divergentes (antes 361/2 400).
  - CTest 210/210 (+2 pruebas de regresión). Software 4/4 MATCH. Vulkan `combat` y `combat_paul` renovadas (las antiguas tenían la franja; las nuevas, a ≤ 4 del software).
  - Rendimiento sin cambio medible (combate 17,0 fps, GS 9,3 ms). Diagnósticos `T4_HASHES`/`T4_HASH_VRAM`/`T4_RAW_FRAMES` y `tools/hash_diverge.py`.
  - Pendientes: CI de Actions de `b096d2e` sin revisar (sin acceso), `combat_full` Vulkan sin repetir (>30 min).
- **Prueba física (condición de F5), 2026-12-06 [V]:** el usuario probó con `build/jugar.cmd`. Teclado: todo correcto. Mando: todo correcto (DualSense en el puerto 1). Imagen y F11: todo correcto.
- **Escucha física del audio con reverberación, 2026-12-06 [V]:** PAL50 con `jugar.cmd audio`; suena bien según el usuario. En 216,6 s hubo 292 subdesbordamientos (43,5 fps de media, 28,9 s perdidos en combate por debajo de tiempo real) y 0 lotes descartados.
- **F6** («Sincronía de Acero», capa audiovisual): **CERRADA, GO para F7**. Informe: `reports/INFORME_OPERACION_SINCRONIA_DE_ACERO_F6.md`.
  - **Vídeo:** progresivo 480p por defecto, elegido en el selector del propio juego (SetGsCrt del juego, confirmado; D-F6-1). PAL60, PAL50 y selector como opciones. Guest a 59,9996 / 60,000 / 50,000 Hz.
  - **Audio:**
    - parche 0004: reverberación SPU2 (Tekken 4 usa el preajuste SPACE), VMIX/MMIX, núcleo 0 → núcleo 1, ADPCM 13–15;
    - host con cola cebada de 40 ms: 0 cortes a tiempo real (PAL50).
    - En 60 Hz hay cortes por rendimiento (F7), así que el audio sigue desactivado por defecto.
  - **Ritmo:** plazo por fotograma sin ráfagas de recuperación. PAL50 P99 20,08 ms, deriva 38 ms en 140 s.
  - **Configuración:** `t4native.ini` junto al ejecutable (`video_mode`, `fullscreen`, `vsync`, `audio`, `volume`, `gamepad`).
  - **Instrumentación:**
    - IronGS `f3c0d5a` (IN-543, tiempo de GPU de core 2);
    - parche 0005 (tiempos de IOP, SPU2, VU0 y VU1).
    - En combate la VU1 interpretada ocupa 48,8 de 60,1 ms. No había JIT de VU nativo en F4: era el intérprete.
  - **Referencias:**
    - nuevas, exactas: `mode_480p` y `mode_pal60`, software y Vulkan;
    - `vulkan/combat_full` renovada (la antigua tenía la franja: hasta 105 del software; la nueva ≤ 5).
    - CTest 211/211. Combate 16,74 fps (−1,8 %, coste del SPU2).
- **F7** («Vértigo de Acero», rendimiento): **CERRADA, GO para v0.1.0** (D-F7-19, `reports/INFORME_CERTIFICACION_FISICA_Y_CIERRE_F7.md`). Decisiones D-F7-1 a D-F7-8.
  - **F7.1 AOT de VU1:** el `vurecomp` del runtime, nunca enlazado hasta ahora. La imagen de VU1 se reconstruye desde `.vudata` sin ejecutar el juego (`tools/vu_aot.py`, lock `vu1_aot.lock.json`): 17 entradas, 43 programas. Enlazado en `t4native` y `ps2run` y activo por defecto (`T4_VU1_AOT=0` = intérprete).
  - **F7.2 certificación diferencial (parche 0006):** compara cada llamada con el intérprete (registros, memoria, XGKICK). Encontró y se corrigió un fallo de flags MAC/STATUS en la traducción de F4. Resultado: 0 divergencias en 34,6 M llamadas (5 referencias y `combat_full`), 9 controles negativos y una mutación real detectados.
  - **Referencias con el AOT:** software 5 MATCH, Vulkan 7 MATCH (con `combat_full`), hash exacto de imagen y memoria GS idéntico al intérprete en 480p.
  - **F7.3 rendimiento (combate, sin limitador):**
    - PAL50: 16,4 → 40,5 fps; VU1 49,4 → 13,2 ms; trabajo 61 → 24,7 ms.
    - 480p: 11,8 → 30,9 fps; VU1 71,5 → 19,4 ms; trabajo 84,6 → 32,3 ms.
    - El 45 % del tiempo «VU1» es XGKICK (GIF/GS síncrono).
  - **F7.4:**
    - Candidato A (`__restrict`) neutro, rechazado.
    - Muestreador de CPU (`T4_SAMPLE`, `tools/sample_report.py`): en la pelea, VU1 27 %, IronGS 21 %, EE 14 %.
    - Candidato B (flags vectorizados, parche 0007) certificado e integrado:
      - PAL50: 40,5 → 44,6 fps, VU1 13,2 → 11,5 ms.
      - 480p: 30,9 → 34,4 fps, VU1 19,4 → 16,7 ms.
  - **F7.5:**
    - Auditoría de IronGS: hay una espera de GPU por VBlank, la de un objetivo CT16 sobrescrito. IN-539 resulta peor y se rechaza; IronGS no se toca.
    - GS en su propio hilo (parche 0008): exacto, con hash por fotograma y 7 referencias Vulkan MATCH. Activo por defecto desde F7.6 (D-F7-11): `gs_thread = 0` en `t4native.ini` o `T4_GS_THREAD=0` lo desactiva.
    - Escrituras de carriles de la VU1 AOT como mezclas de 16 bytes (parche 0010, D-F7-12): exactas (12 referencias, 0 divergencias). Pelea 480p sin limitador: 62,6 → 64,4 fps; VU1 −7 a −9 %.
    - `vfix` con comparación de coma flotante (parche 0011, D-F7-13): exacto (prueba exhaustiva de 2^32 entradas y 12 referencias). Trabajo −0,4 a −0,5 ms por fotograma.
    - F7.7 (D-F7-15): el proceso usa ≈1,45 núcleos. Con 2 núcleos la media se mantiene y el P99 sube a ≈26 ms. Kit de pruebas físicas (`kits/ally`, `build/kit_ally.zip`) probado de extremo a extremo.
    - F7.7B (D-F7-16, informe `reports/INFORME_F7_7B_OPTIMIZACION_ALLY_X.md`): primeros datos de la Ally X, con batería.
      - 480p con pacer: Turbo 59,75 fps, «17 W» 58,9 fps, «13 W» 51,75 fps.
      - En la pelea manda el hilo de emulación: Ally 15,7 / 16,0 / 19,0 ms; banco ≈15,4 ms.
      - El ≈60 sin limitador de la Ally es la presentación: Immediate con 2 imágenes bajo el compositor.
      - Las divergencias venían del mando en vivo; corregido con `T4_INPUT=0` en las medidas.
      - Nuevo: desglose de esperas de presentación (IronGS IN-544) y `COREGS_HW_PRESENT_THREAD` (A/B, desactivado: neutro en el banco).
      - Kit F7.7B con telemetría y A/B físico. Falta la medición física del usuario.
    - F7.8 (D-F7-14): audio con hilo GS y control dinámico de velocidad. 0 subdesbordamientos en 7 ejecuciones con ventana (antes 13), simulación MATCH. Audio activo por defecto.
    - F7.6, con pacer: pelea 480p a 59,1 fps (trabajo P50 16,8 ms, todavía no estable); PAL50 a tiempo real (49,9 fps). Las pruebas del pacer con 20, 50 y 100 ms no producen ráfagas.
      - PAL50: 44 → 76 fps.
      - 480p: 35 → 58 fps.
    - F7.9 (D-F7-17, D-F7-18; informe `reports/INFORME_F7_9_EFICIENCIA_ENERGETICA.md`): eficiencia energética para la Ally X a 13 W con batería.
      - Auditoría de 4 ZIP (falta `results_turbo_ac(1).zip`, 17 W). Con cargador, 13 W y Turbo rinden igual (67,7 fps `480p_max`). Con batería, a 13 W: 52,3 fps y 19,13 ms de trabajo, con subidas desiguales (resto EE+VIF+DMA +41 %, hilo GS +65 %) para un reloj efectivo solo −5,6 %. [H] Penaliza el tráfico de memoria.
      - G1 (parche 0012): el hilo GS no recorre los datos GIF con IronGS. Hilo GS ocupado −12 %.
      - E1 (parche 0013): avance exacto, en forma cerrada, de los bucles de sondeo de `T0_COUNT` (70 000 lecturas por fotograma). Trabajo −7 %.
      - Certificados juntos: 5 software + 7 Vulkan MATCH, 0 divergencias VU1, regeneración idéntica, prueba diferencial `timer_spin_test` 400 000 casos.
      - Kit F7.9 en el banco frente a F7.7B: `480p_max` 66,4 → 73,5 fps; trabajo 15,06 → 13,60 ms; `480p_ritmo` P99 19,3 → 16,0 ms; CPU del proceso a 60 Hz −20 a −40 %.
      - Campaña física (D-F7-19): 20/20 MATCH y 0 subdesbordamientos.
        - 17 W con cargador a 60 Hz: P99 de trabajo 17,26 → 15,96 ms, CPU 81 → 69 %.
        - Turbo con batería: sin limitador 59,5 → 61,4 fps; a 60 Hz neutro (≈57 fps), con el hilo GS saturado (IronGS 15,5 ms y presentación).
        - El ZIP de 13 W de F7.9 se perdió (auditoría con `--json`; herramienta ya protegida). 13 W con batería = 52 fps (F7.7B).
      - **Limitación de v0.1.0:** 480p a 60 Hz estable solo con cargador. Con batería, PAL50 a tiempo real o 480p a ≈52–57 fps.
  - **Sin cambios todavía en** VU0 (macros: D-F7-9 rechazado), SPU2 y el ritmo. EE: E1 (F7.9). Audio activo por defecto desde F7.8.

Resultados clave de F1 [V]:
- CoreGS tiene dos linajes:
  - L1 (MIT): GT4Recomp `native/hw_gs` @ `b0008e8a`.
  - L2 (Apache-2.0): `moesuito/coregs` @ `7b9a763c`, extraído de rc15.
- No se ha encontrado código GPL ni LGPL enlazado en CoreGS. Aun así, la sala limpia es imperfecta: `Q-GSDX-COMPARISON.md` contiene identificadores y rutas de PCSX2.
- En CoreGS, las cabeceras Vulkan no están vendorizadas, así que se pueden sustituir por las de Khronos (`vulkan-sdk-1.4.363.0`).
- CoreGS ya usa interlock (`VK_EXT_fragment_shader_interlock`) con storage images `r32ui`. Sin la extensión, recurre a una barrera por primitiva.
- El microcódigo VU va incrustado en `.vudata`: 23 entradas en `.DVP.ovlytab`.
- El modo de vídeo se elige en tiempo de ejecución: SetGsCrt en `0x280BE0` recibe sus argumentos por registro.
- No hay IRX incrustados en el ELF.
- El ejecutable usa unos 145 números de syscall.

Leyenda: **[V]** comprobado en esta sesión · **[H]** hipótesis · **[P]** decisión pendiente del usuario.

- **F8** («Estreno de Acero», candidata v0.1.0): **RC2 GO técnico en laboratorio, pendiente de la validación física del usuario**. Informe: `reports/INFORME_OPERACION_ESTRENO_DE_ACERO_F8.md`; decisiones D-F8-1 a D-F8-7.
  - Arranque progresivo 480p/60 determinista por el selector del propio juego (D-F8-2); 5 idiomas del disco (parche 0014, D-F8-1).
  - Launcher propio `launcher/` (C# 5/WPF, sin dependencias, 0 ms de CPU durante la partida); icono propio; paquete privado `make_package.py`; `repo_audit.py`; CI de GitHub Actions (resultado sin verificar: navegador sin sesión).
  - **Audio (D-F8-7, parche 0015):** la RC1 cortaba golpes y efectos. El runtime silenciaba las muestras sin repetición al decodificar por adelantado su último bloque, así que ENDX nunca se ponía y el driver del IOP perdía voces. Era un defecto anterior (desde F6, igual con F7.9). Cortes en combate: 26,5 % → 0,5 %; en Practice, 58 % → 3 %. Música sin cambios.
  - Referencias renovadas: imagen idéntica en PAL50 y 480p; `ee_cycles` +298…+7 010; PAL60 (diagnóstico) cambia el azar de la CPU. Réplica 12/12 MATCH, VU1 34,62 M llamadas, 0 discrepancias.
  - Paquete PRIVADO `build/package/Tekken4NativeRecomp-v0.1.0-rc2-win64-PRIVADO.zip` (7 409 647 B, SHA-256 `9d7c23d0…1a35`).
  - Pendiente del usuario: escucha de golpes y efectos, VS de 2 jugadores, mando J2, F11, Ally X con cargador.
- **F9.1** («Pulso de Acero», diagnóstico de las bajadas de FPS en la Ally X): **CERRADA**. Informe `reports/INFORME_OPERACION_PULSO_DE_ACERO_F9_1.md`; decisión D-F9-1.
  - Causa: falta de margen de CPU, no un defecto. Con batería en Turbo la CPU va a ≈2,67 GHz: `work_ms` > 16,67 en el 31 % del combate (0,4 % con cargador). 430 de los 466 desbordes caen fuera del pico de contenido 1967–1984.
  - Coste: VU1 ≈7 ms/fotograma (35 %), macros VU0 ≈15 %, hilo GS 14,5 ms con batería (9,5 con cargador), espera de `Gpu::Reduce` ≈0,9 ms. Audio y DRC se quedan (sin DRC: 22 cortes con batería).
  - Datos físicos de la RC2 (8 de diciembre) extraídos por el usuario: `results_turbo_bat.zip` (`804892d2…`), `results_turbo_ac(2).zip` (`d8c71016…`). Kit `build/kit_pulso.zip` (`1a0e0412…`).
- **F9.2** («Tridente de Acero», VU1 en su propio hilo): **GO de laboratorio CONDICIONADO a la prueba física**. Informe `reports/INFORME_OPERACION_TRIDENTE_DE_ACERO_F9_2.md`; decisión D-F9-2. **No integrado** (rama `f92-tridente`, `main` = RC2).
  - Parche 0016 (anillo SPSC «pronto» en Windows, barrera en accesos del EE a VU1, `g_vu_side` sembrado al arrancar y al cargar estado, parada limpia, contador PATH1) y `T4_VU_THREAD=1` en el anfitrión, **desactivado por defecto**.
  - Equivalencia: 7 referencias MATCH apagado/encendido, ciclos EE idénticos, audio idéntico bit a bit, estados cruzados idénticos, estrés de temporización MATCH, controles negativos detectados (4/4).
  - Banco 8C/16T: trabajo del hilo EE 13,89 → 6,88 ms (−50 %), P99 16,36 → 10,81; sin límite 73 → 106 fps; latencia y audio sin cambios. Con 2 núcleos físicos empeora (latencia ×3): NO-GO por debajo de 4 núcleos.
  - Nueva ruta crítica: hilo GS (≈9,5 ms en el banco, 14,5 ms en la Ally con batería). Motor experimental `0fafa0dd…`; kit `build/kit_tridente.zip` (`b0983f64…`), primera prueba: Turbo con batería.
  - Checkout de `deps/ps2-web-recomp` en pin + 0001–0016: para compilar `main` hay que dejarlo en pin + 0001–0015.
- **F9.3** («Compás de Acero», sincronía, ritmo, latencia y eficiencia): **GO de laboratorio CONDICIONADO a la prueba física, solo con ≥4 núcleos físicos**. Informe `reports/INFORME_OPERACION_COMPAS_DE_ACERO_F9_3.md`; decisión D-F9-3. **No integrado** (rama `f93-compas` desde `f92-tridente`; `main` = RC2).
  - Causa de la diferencia entre sin límite y acompasado: no es potencia. El hilo GS solo despertaba por su espera de 4 ms (edad media del trabajo pendiente 2,8 ms, en la ruta crítica de cada fotograma) y `SDL_DelayPrecise` duerme en rebanadas de 1 ms. Despertar perdido en el anillo de render con el protocolo de bandera [H], sin causa raíz; esquivado.
  - **Defecto previo de F9.2 encontrado:** el anillo VU pierde 1–3 despertares cada 2 400 fotogramas (paradas de 35–50 ms; 14 de 18 sesiones de Tridente, casi siempre fuera de la ventana de combate). `T4_VU_WAKE=1` lo elimina (0 en 18 sesiones).
  - Compás = Tridente + `T4_GS_WAKE=2` (notificación incondicional solo en eventos) + `T4_PACER=hr` (una espera de alta resolución y giro adaptativo) + `T4_POLL_LATE=1` (mando justo antes de liberar) + `T4_VU_WAKE=1`. Todo desactivado por defecto. Parche 0017 (`73b94673…`): estadísticas, máscara y aviso incondicional de los anillos.
  - Banco 16t frente a Tridente: latencia de presentación 3,15 → 0,65 ms, mando → presentación 29,3 → 17,3 ms (secuencial 22,4), sesión completa 7 → 0 fotogramas >33 ms (máximo 82,7 → 24,2 ms), cambios de contexto −19 %; +1,0 ms de CPU por fotograma (+4 %). 4C/4T igual. 2 núcleos físicos: NO-GO (secuencial es mejor).
  - Equivalencia: 7 referencias × {secuencial, Tridente, Compás, Compás final} MATCH (diferencia 0), audio idéntico a F9.2, controles negativos detectados, 0 cortes. Motor `1da6ad5d…`; kit `build/kit_compas.zip` (`6a0c15f5…`), prueba: 17 W y 13 W con batería.
  - Checkout de `deps/ps2-web-recomp` en pin + 0001–0017.
- **F10** («Núcleo de Acero», techo y coste de IronGS): **GO PARCIAL de laboratorio**, pendiente la prueba física a 17 W y 13 W con batería. Informe `reports/INFORME_OPERACION_NUCLEO_DE_ACERO_F10.md`; decisión D-F10-1. **No integrado** (rama `f10-nucleo` `0f810fc` desde `f93-compas`; IronGS `f10-nucleo` `f38e201`; `main` = RC2).
  - Radiografía (banco, Compás): CORE2 8,3–8,6 ms/VBlank; parseo GIF 2,35, *readback* de la sombra 1,1–1,3 (0,78 de espera, un *drain* por fotograma), traducción 1,27, *swizzle* 1,14, dibujo 0,9; 463 *flushes* por CLUT por VBlank; GPU no saturada.
  - Núcleo = Compás + `COREGS_CLUT_DECODE_MEMO=1` (IN-546, paletas decodificadas recordadas con clave completa, `memcmp`) + `COREGS_CORE2_PALETTE_KEY_MEMO=1` (IN-547, hash de paleta recordado). Apagado por defecto. CPU del hilo GS −0,3 a −0,9 ms/f (−4 % a −10 %); mejor cadencia en 16t/4c4t/2c2t, mixta en 2c4t (menor CPU GS en 9/9 rondas, tardíos 5/9).
  - Fidelidad: 7 referencias MATCH, 216/216 fotogramas completos idénticos (SHA-256), audio idéntico, control negativo detectado, 0 cortes, 0 despertares perdidos.
  - Descartado: almacenado parcial por GPU (IN-545, `COREGS_CORE2_PARTIAL_BLOCK_WRITES`, CORE2 8,40 → 10,01 ms); hilo de presentación de IronGS sobre Núcleo (anula *acquire*, inestable a 2 núcleos). Línea de redundancias de IronGS cerrada.
  - Motor `c9ab57c8…`; kit `build/kit_nucleo.zip` (`adc3b28a…`, `medir.ps1 -Nucleo`).
- **F11** («Acero Panorámico 50», cuatro modos 60/50 Hz progresivos × 4:3/16:9): informe `reports/INFORME_OPERACION_ACERO_PANORAMICO_50_F11.md`; decisiones D-F11-1 a D-F11-3. **No integrado** (rama `f11-panoramico50` `45ccac3` + `2c1b201` desde `f10-nucleo`; IronGS `f11-panoramico50` `caf161d`; `main` = RC2, referencia de seguridad).
  - **50p 4:3: GO de laboratorio.** IronGS IN-548 `COREGS_CORE2_PROGRESSIVE_CAPTURE=1` repite la copia del juego (escena 640×448 → campo CT16) con todas las filas: oráculo 0/860 160 diferencias, control negativo 393 416; 7/7 MATCH; audio idéntico a PAL50; 0 caídas en toda la cobertura. Anfitrión `refresh = 50` / `T4_REFRESH`.
  - **16:9: GO PARCIAL experimental.** Parche 0018 (sondas) + `probes.txt` + `native/panoramico.cpp`: proyección Hor+ (f13 × 0,75), audio idéntico a 4:3; *culling* ampliado NO-GO (el combate diverge); HUD y 2D sobre 3D siguen estirados. Ventana 1280×720 en 16:9. Sondas inertes en 4:3 (172/172 imágenes idénticas).
  - **Launcher: GO** (selectores de frecuencia y formato, 5 idiomas, autoprueba PASS).
  - Rendimiento 4C/4T: los cuatro modos a 50,00/60,00 fps, P99 20,1/16,8 ms, 0 cortes. 2 núcleos: 50 Hz se sostiene, 60 Hz no.
  - Kit `build/kit_panoramico50.zip` (`9d559b67…`, motor v0.1.0 con la corrección 16:9, `medir.ps1 -Panoramico`), 17 W y 13 W con batería. Checkout de `deps/ps2-web-recomp` en pin + 0001–0018.

## Entrada del juego (ISO) [V]

| Campo | Valor |
|---|---|
| Ruta local | `Tekken 4 [NTSC-PAL] [Es,Fr,De,En,It]\Tekken 4.iso`, en la raíz del proyecto (no se versiona) |
| Tamaño | 4 476 272 640 B (2 185 680 sectores de 2048 B, DVD-5 de una capa) |
| SHA-256 | `826121dcb5a85a8f085c267bcd385114e2d9c160b921291bce9d95a3376f3e6a` |
| SHA-1 | `405e8bb5e5662e9ef683f1785851ea8f73b87e87` |
| MD5 | `65df1ad58683aa5154966441a74fd8c2` |
| Volumen ISO9660 | `TEKKEN4`, editor/preparador `NAMCO`, sistema `PLAYSTATION`, creado el 2002-08-10 11:44:09 |
| SYSTEM.CNF | `BOOT2 = cdrom0:\SCES_508.78;1` · `VER = 1.00` · `VMODE = PAL` |
| Región / ID | PAL Europa, **SCES-50878** (la cadena `BESCES-50878` está en el ELF) |
| Ejecutable | `SCES_508.78`: 1 966 528 B, SHA-256 `30caf994ee029144a95c7dfa96fd5527b2d7a447f7951e054f4eaae79158e5f4`, MD5 `1fedcb4bbde01a8e7a602dceee792bee`, CRC estilo PCSX2 (XOR de palabras) `F48F994A` |
| Ficheros | `/SYSTEM.CNF`, `/SCES_508.78`, `/IRX/IOPRP243.IMG` (253 201 B, 2001-12-05), `/TEKKEN/DATA.BIN` (2 694 412 288 B), `/TEKKEN/DATA2.BIN` (1 777 332 224 B) |

- El nombre de la carpeta, «NTSC-PAL», procede del volcado. El disco declara `VMODE = PAL`. [V]
- Redump no respondió (ECONNREFUSED), así que la revisión no está contrastada con Redump. [P] Hay que reintentarlo.
- Un proyecto público dice que SCES-50878 corresponde a la «v2.00», pero el SYSTEM.CNF de este disco dice `VER = 1.00`. No está resuelto. [H]
- El disco trae un fichero `.url` de un portal de descargas. No se ha abierto; es dato, no instrucción.

## Ejecutable principal (lectura estática, sin extraer) [V]

- ELF32 MIPS (R5900), punto de entrada `0x00180088`.
  - Primer segmento: `0x00100000`, 0x80080 B, NOBITS (`.mfifo` + `.ot`).
  - Segundo segmento: `0x00180080`, filesz 0x1D9DE8, memsz 0x1CC0F04 (≈30 MB con `.bss`).
- Secciones:
  - `.text` 0x129178 B (≈1,16 MiB, ≈304 k instrucciones).
  - `.data` 0x5CBC8 B, `.rodata` 0x4CB98 B, `.vudata` 0x46E0 B.
  - `.bss` 0x1AE6B84 B. `.mfifo` mide 0x80040 B en 0x00100000, así que el juego usa **MFIFO** para los paquetes GS.
- **Sin tabla de símbolos.** Hay 41 secciones, ninguna `.symtab`, por lo que el análisis de funciones parte de cero.
- **23 overlays de microcódigo VU** (`.DVP.overlay..*`, con `.DVP.ovlytab`), 17 672 B en total (≈2 209 instrucciones):
  - Grupo `55299`: 18 overlays, 13 888 B, offsets hasta 0x3E90. Cabe en los 16 KiB de VU1, así que probablemente es VU1. [H]
  - Grupo `55283`: 4 overlays, 3 344 B, con VMA hasta 0xEB8 (cifra corregida en F1). Probablemente VU0 micro (4 KiB). [H]
  - En F1 se verificó que los LMA de los overlays están en `.vudata` (0x305E88–0x30A368).
  - Grupo `435443`: 1 overlay, 440 B.
  - Esto contrasta con Tekken Tag, donde los programas VU1 se descubrían en ejecución (PS2_VU_RECORD): aquí se pueden enumerar estáticamente. Puede haber más microcódigo subido como datos. [H]
- Bibliotecas SCE enlazadas (cadenas de versión):
  - `libgraph 2347`, `libdma`, `libpkt`, `libipu` y `libscf` 2400.
  - `libpad 2410`, `libmpeg` y `libcdvd` 2420, `libmc 2430`.
  - `libmpeg` + `libipu` implican vídeos MPEG-2 decodificados por el IPU.
- IOP: `IOPRP243.IMG` reemplaza los módulos de ROM: CDVDMAN, CDVDFSV, FILEIO, LOADFILE, MODLOAD, THREADMAN, SIFCMD, SIFMAN, IOMAN, TIMEMANI, EESYNC, ROMDRV y otros.
  - Los módulos de sonido, pad y tarjeta (padman, mcman/mcserv, controlador de sonido) **no** están en claro en el ELF ni en el IOPRP.
  - Se cargan con `rom0:` o desde DATA.BIN. [H]
- `DATA.BIN` y `DATA2.BIN` empiezan con bytes de alta entropía, sin cabecera ni TOC legible. Probablemente el índice está en el ELF y el contenido va comprimido o cifrado. [H] Hay que investigarlo en F1 sin extraer.

## Modos de vídeo

- El disco declara `VMODE = PAL` y usa `sceGsDefDispEnv` («Not support displaymode»). [V]
- **El juego ofrece un selector nativo** al arrancar: PAL50/50 Hz (por defecto), PAL60/60 Hz y Progressive Scan. Está en pantalla desde el fotograma 100. [V] (F3)
- Al arrancar programa `SetGsCrt(interlace=1, mode=3 PAL, field=1)`; la salida de diagnóstico es de 640×512. El reloj del guest da 50,0000 Hz exactos. [V]
- Pendiente: medir PAL60 y Progressive eligiéndolos con entrada emulada (F4), nunca forzando el vblank.

## Ecosistema y referencias (2026-12-05)

- **Tekken Tag Native Recomp** (lectura): está en `C:\Users\isaac\Documents\Codex\2026-11-05\operaci-n-pu-o-de-hierro`. Se basa en ps2-web-recomp (MIT); su motor actual va en GPU con wgpu (Vulkan/D3D12). El conocimiento reutilizable está en `DECISIONES_TECNICAS.md` §3.
- **CoreGS 2.0** (moesuito/gt4-staticrecomp, `native/hw_gs/core2`, MIT, sala limpia, Vulkan 1.2):
  - Commit HEAD `b0008e8a93b05ff0556cb3347204699c225d85bc` (2026-11-11), release beta `v1.3.0-rc16`.
  - Detalle en `DECISIONES_TECNICAS.md` §4.
- **Ya existen proyectos públicos de Tekken 4:**
  1. `PS2recomp-swiss-team/tekken4-recomp` (GPL-3.0, PS2Recomp, objetivo PAL SCES-50878): arranca y el bucle principal va a ≈47 fps, pero aún no muestra texturas ni texto y el sonido es un sustituto mudo.
  2. `TheWishin/Tekken4Recomp` (USA SLUS-20328, «public beta», netcode rollback): su fuente es la rama `us-iso` del anterior.
  - No se ha leído su código. Usarlos o no es una decisión pendiente [P] (D-P2).

## Repositorio y herramientas (F2) [V]

| Elemento | Valor |
|---|---|
| Repositorio principal | `Tekken4NativeRecomp` (git, `main`), `origin` = `https://github.com/Isaaki87/Tekken4NativeRecomp.git` (privado, publicado) |
| IronGS | submódulo `irongs/` @ `5aac648ea39aa544bb1396ad1884462e0927ccb0` (CI con LLVM 23.1.4 fijado), base `coregs-base-7b9a763c`, remotos `origin` = `https://github.com/Isaaki87/IronGS.git` y `upstream` = moesuito/coregs |
| Dependencias | `deps.lock.json`: ps2-web-recomp `d8a0a452`, Vulkan-Headers `vulkan-sdk-1.4.363.0`, glslang 16.7.0 (SHA del zip y de `glslang.exe`) |
| Herramientas | `tools/`: `bootstrap`, `fetch_deps`, `disc` (verify / extract-elf), `build_irongs`, `build_recomp`, `gen_recomp`, `clean`, `recovery_test`, `audit/provenance`; todas escriben `logs/<herramienta>-<fecha>.log` |
| Juego | `games/tekken4/`: `iso.lock.json`, `recomp.json`, `entries.txt` (vacío), `generated.lock.json` |
| Traducción | eerecomp: 301 029 instrucciones, 3 823 funciones, 33 582 entradas, 0 semillas rechazadas; 77 ficheros C++, 20 889 514 B, árbol SHA-256 `2d11534453d4a18abe9453c461c4d7862eee4e13ce3b12b95cfb360ffb0bebae` |

## Almacenamiento

| Medición | Valor |
|---|---|
| Línea base previa a F2 (ISO y documentación) | 4 476 342 811 B |
| Cierre de F2 | 4 681 897 587 B |
| Cierre de F3 (salvo F3.0) | 4 742 265 561 B |
| Cierre de F3.0 | 4 742 845 922 B |
| Cierre de F5 | 4 978 855 240 B |
| Cierre de F6 | 4 999 825 459 B |
| F8, RC2 certificada en laboratorio (2026-12-08) | **5 248 272 174 B** (≈4,89 GiB; objetivo < 15 GB); temporales de F8 borrados |
| `deps/` | Vulkan-Headers 46,6 MB, glslang Windows 63,1 MB, ps2-web-recomp 24,2 MB |
| `build/` | runtime 56,6 MB, irongs 35,7 MB, recomp 4,9 MB |
| `generated/` + `cache/` | 20,9 MB + 2,0 MB |

Temporales de F3 eliminados (reproducción de CI, fotogramas, grabaciones VU, glslang de Linux y build de WSL).
