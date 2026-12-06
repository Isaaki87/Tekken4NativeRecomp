# Informe — Certificación física de F7.9 y cierre de F7 («Vértigo de Acero»)

Operación Puño de Acero, Tekken 4 Native Recomp. Fecha: 2026-12-07. Autor: Claude 1.

**Marcas:**
- [V]: demostrado con los datos medidos.
- [H]: hipótesis compatible con los datos, no demostrada.

## 0. Veredicto

- **G1+E1 (parches 0012 y 0013): GO definitivo.** Quedan integrados y activos por defecto.
  - En la Ally X son exactos: simulación MATCH en 20/20 pasadas y 0 subdesbordamientos de audio.
  - Sin limitador mejoran o igualan a F7.7B.
  - A 60 Hz con cargador bajan el trabajo y la CPU.
  - A 60 Hz con batería y Turbo son neutros en fps: 57,03 frente a 57,35, dentro de la dispersión entre rondas de F7.7B (55,6–59,1).
- **Cierre de F7: GO.** F7 queda cerrada para v0.1.0 con las limitaciones energéticas de la sección 6.
  - 60 fps estables en la pelea 480p: con cargador (17 W, Turbo; 13 W por los datos de F7.7B).
  - PAL50 a tiempo real también con batería.
  - Con batería, 480p a 60 Hz no es estable (Turbo ≈57 fps; 13 W ≈52 fps, medido con F7.7B).
  - El mandato confirma que 60 fps a 13 W con batería no es requisito de v0.1.0.
- No se abre ninguna operación de optimización nueva. Tampoco se ha modificado el runtime, Tekken Tag ni IronRender.

## 1. Datos recibidos e incidencia de la auditoría

Carpeta: `Tekken 4 [NTSC-PAL] [Es,Fr,De,En,It]\text 3`.

| fichero | bytes | SHA-256 | contenido |
|---|---:|---|---|
| `results_turbo_bateria.zip` | 1 467 753 | `6c4ad305…3424b52` | Kit F7.9 (`t4native` `60ee2810…`, `t4native_base` = F7.7B `606e69ae…`), esquema Turbo, con batería (85 %), 3 rondas, 15 pasadas |
| `results_w17_ac.zip` | 472 028 | `d8b80b5d…281f70` | Kit F7.9, esquema Performance, con cargador, 1 ronda, 5 pasadas |
| `results_w13_bateria(1).zip` | 169 496 | `0cba500e…556472d4` | **No es la campaña F7.9.** Etiqueta `manual13`, 2026-12-06 19:40, kit F7.7 (pasadas `480p_libre`, `480p_ritmo`, `pal50_ritmo`). Ya se analizó en F7.7B (D-F7-16). |

- Comprobación: `testzip` correcto en los tres.
- Los tres siguen intactos al terminar. Sus SHA-256 coinciden antes y después, verificado con `sha256sum -c`.

### Incidencia: se perdió el ZIP de 13 W con batería de F7.9

Al empezar la auditoría, Claude ejecutó `tools/f79_audit.py --json <ZIP de 13 W> …`. `--json` esperaba un fichero de salida, así que el informe JSON **sobrescribió** el `results_w13_bateria.zip` original de F7.9 (1 490 414 bytes).

- No había otra copia en el equipo ni instantáneas de volumen.
- La copia que guardaba ChatGPT resultó ser el ZIP anterior `manual13`.
- El usuario decidió cerrar F7 sin la medición de 13 W de F7.9.

**Corrección:** `f79_audit.py` ahora rechaza una salida `--json`/`--csv` que sea un `.zip` o coincida con una entrada. Todas las salidas de esta auditoría se han escrito en ficheros aparte.

**Consecuencia:** en este informe no hay ninguna cifra de 13 W con batería medida con F7.9. Para 13 W rige la medición de F7.7B: `results_w13_bateria.zip` de `test\`, 52,28 fps `480p_max` y 52,38 fps `480p_ritmo`.

## 2. Equivalencia, audio y estabilidad [V]

- **Simulación:** MATCH en las 20 pasadas, 15 con Turbo y batería y 5 a 17 W con cargador. `kit_report` compara fotogramas y ciclos del EE con los locks Vulkan, tanto con F7.9 como con F7.7B.
- **Audio:** 0 subdesbordamientos en las 20.
  - Relación de velocidad del control dinámico: 0,9965–0,9994 con batería y 0,9990–0,9992 con cargador.
  - `pal50_ritmo`: 49,99–50,00 fps en todas.
- **Salida:** `exit 0` en todas. No hay fotogramas perdidos: el juego avanza fotograma a fotograma, y los fotogramas lentos se presentan tarde, no se saltan.

## 3. F7.7B frente a F7.9 por perfil (pelea 480p, fotogramas 1900–2400)

Ambos ejecutables se alternaron en la misma sesión, invirtiendo el orden de cada pareja en cada ronda.

### 3.1 Turbo con batería (3 rondas)

| pasada | build | fps (rondas) | trabajo medio | trabajo P50 / P95 / P99 / P99.9 / peor (ms) | >16,67 ms (de 501) | VU1 | resto EE+VIF+DMA | IronGS (hilo GS) | espera de presentación | reloj efectivo | descarga |
|---|---|---|---:|---|---:|---:|---:|---:|---:|---:|---:|
| `480p_max` | F7.7B | 59,47 (59,78 / 59,25 / 59,38) | 16,82 | 17,13 / 18,82 / 20,31 / 22,34 / 23,04 | 359 | 7,43 | 7,96 | 13,90 | 0 | 2317 MHz | 10,3 W |
| `480p_max` | **F7.9** | **61,36** (61,95 / 61,76 / 60,37) | **16,30** | 16,67 / 18,45 / 19,83 / 23,74 / 28,05 | 251 | 7,46 | **7,41** | 13,95 | 0 | 2310 MHz | 9,5 W |
| `480p_ritmo` | F7.7B | 57,35 (59,05 / 55,61 / 57,39) | 16,60 | 15,86 / 19,72 / 22,36 / 60,29 / 119,72 | 138 | 7,58 | 7,69 | 14,94 | 2,91 | 2185 MHz | 11,3 W |
| `480p_ritmo` | **F7.9** | 57,03 (57,20 / 57,18 / 56,71) | 17,04 | 17,21 / 19,53 / 20,82 / 27,98 / 32,66 | 299 | 7,81 | 7,82 | 15,59 | 1,92 | 2202 MHz | 11,2 W |
| `pal50_ritmo` | F7.9 | 49,99 | 14,52 | 14,68 / 16,41 / 17,23 / 18,74 / 20,35 | 23 | 5,60 | 7,09 | 15,52 | 1,23 | 2092 MHz | 9,9 W |

### 3.2 17 W con cargador (1 ronda)

| pasada | build | fps | trabajo medio | trabajo P50 / P95 / P99 / P99.9 / peor (ms) | >16,67 ms | resto EE+VIF+DMA | IronGS | proceso (CPU) | llegadas tarde del pacer |
|---|---|---:|---:|---|---:|---:|---:|---:|---:|
| `480p_max` | F7.7B | 68,76 | 14,54 | 14,66 / 16,13 / 18,16 / 18,90 / 18,90 | 13 | 6,32 | 8,53 | 117,5 % | — |
| `480p_max` | **F7.9** | 69,25 | 14,44 | 14,44 / 17,09 / 18,08 / 29,22 / 29,22 | 44 | 6,05 | 8,53 | 119,4 % | — |
| `480p_ritmo` | F7.7B | 59,94 | 14,92 | 15,11 / 16,16 / 17,26 / 18,59 / 18,59 | 11 | 6,54 | 9,46 | 81,1 % | 27 |
| `480p_ritmo` | **F7.9** | 59,87 | **14,16** | 14,32 / 15,23 / **15,96** / 32,26 / 32,26 | **3** | **5,81** | 9,65 | **69,4 %** | **6** |
| `pal50_ritmo` | F7.9 | 49,99 | 11,48 | 11,46 / 13,11 / 14,17 / 15,49 / 17,15 | 1 | 5,12 | 11,81 | — | 3 |

Con una sola ronda, las diferencias de `480p_max` a 17 W (±0,5 fps) están dentro del ruido. El peor fotograma de 29–32 ms de F7.9 es un único fotograma por pasada; P99.9 = peor con 501 fotogramas.

### 3.3 Lectura [V]

**Sin limitador:**
- Con Turbo y batería, F7.9 gana un 3,2 % de fps y un 3,1 % de trabajo. La ganancia sale del resto EE+VIF+DMA (−0,55 ms), donde actúa E1.
- En el banco la ganancia era del 9,7 %. En la Ally con batería es menor porque allí pesa más la parte limitada por memoria, que E1 no toca.

**A 60 Hz con cargador (17 W):**
- F7.9 es claramente mejor:
  - trabajo −5 %, P99 de 17,26 a 15,96 ms;
  - 3 fotogramas por encima del presupuesto en lugar de 11;
  - 6 llegadas tarde del pacer en lugar de 27;
  - CPU del proceso del 81 % al 69 %, la mejora de eficiencia que buscaba F7.9.

**A 60 Hz con batería (Turbo), resultado mixto:**
- fps iguales dentro del ruido: 57,03 frente a 57,35.
- La cola mejora:
  - P99.9 / peor: 28 / 33 ms frente a 60 / 120 ms;
  - espera de presentación: 1,9 frente a 2,9 ms.
- La mediana empeora y es consistente en las 3 rondas: trabajo P50 17,2 frente a 15,9 ms.

## 4. Por qué mejora sin limitador con batería y no con el limitador

### Demostrado [V]

1. **La presentación a pantalla completa baja el reloj de CPU con batería, en los dos ejecutables.** Con Turbo y batería, el reloj efectivo pasa de 2310–2317 MHz en `480p_max` (sin ventana ni presentación) a 2185–2202 MHz en `480p_ritmo`. Por ronda, en `kit_report`, va de 2158–2189 a 1927–1962 MHz, un −11 %. Mientras, la GPU 3D sube del 38–45 % al 44–45 %. Con cargador el reloj no cambia (3271–3275 MHz en todas las pasadas).
2. **Con batería y limitador, el hilo GS está saturado.** Lo mide la métrica nueva de F7.9 (`gs_idle_ms`, solo en el ejecutable nuevo):

   | caso | hilo GS ocupado | P99 | IronGS | espera de presentación |
   |---|---:|---:|---:|---:|
   | Turbo, batería, 60 Hz | 16,0–16,25 ms de 16,67 | 20,5–21,3 ms | 15,5–15,7 ms | 1,9 ms |
   | Turbo, batería, sin presentación | 14,2–14,8 ms | | | |
   | 17 W, cargador, 60 Hz | 10,1 ms | 13,0 ms | | |

   Con batería y limitador, el hilo GS no tiene margen. El tiempo de IronGS sube de ≈8,5–9,7 ms con cargador a 13,9–15,9 ms con batería, en los dos ejecutables y en las dos campañas (F7.7B y F7.9).
3. **G1 no reduce el trabajo de IronGS.** G1 quita del hilo GS el recorrido del GS por software del runtime. Las llamadas de IronGS (13,6–15,9 ms con batería) no cambian, porque los mandatos no permitían tocarlas. Con batería, F7.9 sigue limitado a 60 Hz por el hilo GS (IronGS + presentación), además del de emulación.
4. **Sin limitador, en `480p_max`, no hay presentación.** El hilo GS no espera (0 ms), el reloj es más alto y el límite es el hilo de emulación. Ahí es donde actúa E1, de ahí la mejora.

### Hipótesis [H], no demostrables con la telemetría disponible

- **Mediana peor a 60 Hz con Turbo y batería** (trabajo P50 17,2 frente a 15,9 ms, consistente en 3 rondas con el orden alternado).
  - [H] F7.9 deja más tiempo libre a la CPU (proceso 89 % frente a 97 %).
  - Con el esquema de batería, el núcleo del hilo de emulación podría entrar más a menudo en estados de reposo o de reloj bajo entre ráfagas, o la plataforma podría repartir más potencia a la iGPU (GPU 7,2 frente a 6,6 ms; 3D 44–45 % frente a 43,5–43,9 %).
  - El contador de reloj de Windows promedia todos los núcleos y no permite ver el núcleo concreto ni los C-states, así que esto no se puede confirmar.
  - No afecta a la exactitud. Los fps no cambian dentro del ruido.
- **Origen del aumento de IronGS y del resto del EE con batería** (+41–65 %, frente a −5…−11 % de reloj).
  - [H] Estados de energía de memoria y fabric más bajos con batería (D-F7-17/18, informe F7.9).
  - No hay contador de reloj de memoria en Windows.

### Consumo y temperatura

- La descarga de la batería es la de **toda la consola**, muestreada cada 5 s:
  - `480p_ritmo`: 11,2 W (F7.9) frente a 11,3 W (F7.7B);
  - `480p_max`: 9,5 frente a 10,3 W.
- Las diferencias quedan dentro de la resolución del muestreo: no se afirma un ahorro energético medido.
- La potencia del APU y el límite efectivo del perfil no están disponibles en Windows.
- Temperatura de la zona térmica de Windows: 39,9–49,1 °C en todas las pasadas (media por pasada 39,9–45,0 °C). No hay estrangulamiento térmico.

## 5. Certificación consolidada de G1+E1

- **Banco** (informe F7.9):
  - 5 referencias por software y 7 Vulkan MATCH;
  - 0 divergencias en 34,6 M llamadas VU1;
  - prueba diferencial `timer_spin_test`: 400 000 casos, 0 fallos, control negativo 21 820/21 820;
  - regeneración idéntica;
  - recuperación desde GitHub OK (`8813a63`).
- **Ally X:** 20/20 pasadas MATCH y 0 subdesbordamientos, con los ejecutables del kit F7.9 (`60ee2810…` y `606e69ae…`).
- **Veredicto:** GO definitivo (D-F7-19).

## 6. Limitaciones energéticas conocidas de v0.1.0

| Ally X | pelea 480p a 60 Hz (`480p_ritmo`) | PAL50 | fuente |
|---|---|---|---|
| 17 W, cargador | 59,9 fps, P99 de trabajo 16,0 ms, **estable** | 50,0 | F7.9 [V] |
| Turbo, cargador | 59,9 fps, estable | 50,0 | F7.7B [V] |
| 13 W, cargador | 59,9 fps, estable | 50,0 | F7.7B [V] |
| Turbo, batería | ≈57 fps, P99 ≈21 ms, **no estable** | 50,0 | F7.9 [V] |
| 13 W, batería | ≈52 fps, P99 ≈29 ms, **no estable** | ≈49,7 | F7.7B [V]; sin medición F7.9 |

- **Recomendación para v0.1.0:** jugar a 480p/60 Hz con el cargador conectado.
  - Con batería: PAL50 (tiempo real), o aceptar ≈52–57 fps en 480p.
  - El audio no se corta en ningún caso.
- **Causa con batería:**
  - [V] El hilo GS (IronGS + presentación) y el de emulación se saturan a la vez.
  - [H] Penalización de memoria y fabric.
- **Reloj de 60 Hz:** el runtime modela 60,000 Hz frente a 59,94 del hardware, como ya estaba documentado.

## 7. Líneas abiertas para después de v0.1.0

Requieren autorización; no se inician.
- Reducir el trabajo de las llamadas de IronGS en el hilo GS: es el límite a 60 Hz con batería.
- Asignación de registros por programa en la VU1 AOT: 44 % del hilo de emulación.
- Intérprete VIF `run` y mezcla SPU2: 4 % cada uno.

## 8. Commits, publicación y limpieza

- Cambios de este cierre:
  - `tools/f79_audit.py`: protección de las salidas;
  - D-F7-19 y estado de F7 en ESTADO, DECISIONES, HOJA y RELEVO;
  - este informe.
- Publicados en `main` de `https://github.com/Isaaki87/Tekken4NativeRecomp` (privado). El hash queda en RELEVO y en el commit.
- Sin cambios en el runtime, IronGS, Tekken Tag ni IronRender.
- No se publican ZIP, ejecutables, ISO ni código generado.
- Limpieza al cerrar F7:
  - temporales de campañas de F7 (`build/f7_*`, `build/diag/f7_*`, `build/f7g`, `build/f7h`, `build/f7h2`);
  - salidas de esta auditoría (`build/f7c`).
- Se conservan el kit F7.9 (`build/kit_ally.zip`) y los ZIP del usuario.
