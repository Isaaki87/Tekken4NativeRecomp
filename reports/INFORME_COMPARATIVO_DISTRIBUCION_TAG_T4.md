# Informe — Auditoría comparativa de distribución: Tekken Tag vs Tekken 4

Fecha: 2026-12-08. Autor: Claude 1. Solo lectura: no se ha modificado, recompilado, ejecutado ni publicado nada.
Herramientas: scripts temporales de lectura sobre los binarios, borrados al terminar. Ningún byte ni texto del juego se reproduce aquí.

## 0. Respuesta corta

**No hay una diferencia técnica que justifique tratar los dos ejecutables de forma distinta.** Los dos se construyen con el mismo recompilador (linaje ps2-web-recomp). Los dos contienen código EE traducido estáticamente desde el ELF del disco y microprogramas VU1 recompilados. Los dos dependen en tiempo de ejecución del ELF y de la ISO del usuario.

La recomendación de no distribuir `t4native.exe` es un **criterio de precaución distinto**: la recomendación inicial de este proyecto (F0, D-P5: «solo fuentes y compilación local») y mi lectura de tu instrucción «no distribuyas … código generado a partir del juego». No responde a una propiedad técnica del binario de Tekken 4 que el de Tekken Tag no tenga.

Si acaso, el binario de Tekken Tag lleva **más** material problemático que el de Tekken 4 (§3).

Me equivoqué al presentar D-P5 como «resuelta por el usuario». Según `docs/DECISIONES_TECNICAS.md:376` y el informe F1, D-P5 **sigue abierta**. La v0.1.0 se publicó sin binario por mi interpretación, no por una decisión tuya explícita sobre D-P5.

## 1. Material examinado

| | Tekken Tag Native Recomp | Tekken 4 Native Recomp |
|---|---|---|
| Binario | `outputs/cierre_final/paquete/TekkenTagNativeRecomp-v0.2.0-win64/bin/TekkenTag.exe`, SHA-256 `1eae89cb…`, 8 426 496 B | `build/package/Tekken4NativeRecomp-v0.1.0-win64-PRIVATE/engine/t4native.exe`, SHA-256 `63ed0b61…`, 19 710 976 B |
| ¿Es lo distribuido? | Sí. La Release pública v0.2.0 de GitHub (consultada sin sesión el 2026-12-08) publica `TekkenTagNativeRecomp-v0.2.0-win64.zip` con SHA-256 `e193ccd8…`, idéntico al paquete local que contiene este exe. También hay Releases públicas v0.1.0 y v0.2.1 con motor precompilado | Paquete privado; no publicado |
| Receta y fuentes | `TekkenTagNativeRecomp-v0.2.0-source.zip` → `fuentes/MANIFIESTO_FUENTES.json`; `paquete/…/PROVENANCE.md`; launcher `outputs/cierre_final/paquete_src/launcher/Core.cs` | `tools/gen_recomp.py`, `tools/vu_aot.py`, `native/CMakeLists.txt`, `native/vu1_aot.cpp`, `launcher/Core.cs`, `deps/ps2-web-recomp/runtime/src/system.cpp` |
| ELF del juego (solo lectura, para medir) | `SLUS_200.01` (SHA-256 `8057ac6f…` = `ElfHash` del launcher) | `cache/tekken4/SCES_508.78` |

## 2. Hechos técnicos comprobados

### 2.1 Los dos ejecutables contienen código EE traducido desde el juego

- **Generación:**
  - El manifiesto de fuentes de Tekken Tag clasifica como `generado_del_juego` **122 archivos (36 MB de C++)** usados para enlazar el motor. Entre ellos hay **108 `unit_*.cpp`** en `work/phase4-source/generated/tekkentag` y `work/tekken-phase62b-alpha/generated/tekkentag`, además de `table.cpp`, `units.hpp`, tablas VU1 (`vu1*`, 3 archivos) y el pipeline VU0 generado.
  - En Tekken 4, `generated/tekken4` tiene 77 archivos (21 MB) y `generated/vu1` 4 archivos.
  - El formato es **el mismo**. Las dos `table.cpp` declaran `const ps2::UnitInfo kUnits[] = {{guest, 16384u, &unit_NNNN, entries_NNNN}, …}`. Tekken Tag empieza en `0x00340000` y Tekken 4 en `0x00180000`.
- **Presencia en el binario:** un escáner de solo lectura busca la tabla `{u32 dirección, u32 0x4000, puntero a .text, puntero}` en las secciones de datos del PE.

| | Tekken Tag | Tekken 4 |
|---|---|---|
| Tabla de unidades en `.rdata` | **54 unidades**, guest `0x00340000…0x00414000` | **75 unidades**, guest `0x00180000…0x002A8000` |
| Cada entrada apunta a | una función nativa de `.text` | ídem |
| Coincide con `table.cpp` | sí (54 entradas) | sí (75 entradas) |
| Tamaño de `.text` | 7 516 966 B | 16 621 046 B |

  Las direcciones cubren el segmento ejecutable del ELF de cada juego: Tekken Tag `PT_LOAD RWX` en `0x00340000` y Tekken 4 en `0x00180080`.
- **VU:**
  - El `PROVENANCE.md` de Tekken Tag declara «recompiled VU1 programs» y un pipeline VU0 generado.
  - Tekken 4 enlaza `t4vu1.lib` con los programas VU1 traducidos por adelantado (`native/CMakeLists.txt:42–49`), activos por defecto (`T4_VU1_AOT=0` vuelve al intérprete).
- **Lo que declara la documentación de Tekken Tag:** `PROVENANCE.md` dice que el motor «contains game code translated automatically from the original program and recompiled VU microprograms. That code has no free license and belongs to its rights holders». La nota de la Release pública v0.1.0 dice lo mismo («The prebuilt engine contains game code translated from…»).

### 2.2 Qué datos del juego van incrustados tal cual

Medido con bloques de 32 B alineados del ELF (sin contar relleno uniforme) y cadenas imprimibles de 12 o más caracteres, buscados literalmente en el exe:

| | Tekken Tag | Tekken 4 |
|---|---|---|
| Bloques de 32 B del ELF presentes literalmente | 263 de 73 298 (0,36 %) | 8 de 55 256 (0,01 %) |
| De qué sección del ELF salen | **261 de `.vudata` (≈8,4 KB de microcódigo VU original)**, 1 de `.indata`, 1 de `.rodata` | 6 de `.rodata`, 2 de `.data` (≈256 B) |
| Cadenas del ELF presentes | 1 de 1 625 | 2 de 451 |

Ninguno de los dos exe lleva una copia de los datos del juego (`.data`, `.rodata`, recursos). Lo que llevan es **código traducido**: la lógica del programa original expresada como x86-64, con sus constantes inmediatas y direcciones. Además, Tekken Tag lleva ≈8 KB del microcódigo VU original sin traducir.

### 2.3 Qué se obtiene de la ISO durante la ejecución (igual en los dos)

- **Tekken Tag:**
  - El launcher verifica la ISO (tamaño y SHA-256, serie SLUS-20001 v2.00; `Core.cs:78`).
  - Extrae solo el ELF a `resources/game.elf` y comprueba su SHA-256 (`Core.cs:79`, `:104`).
  - Arranca `TekkenTag.exe <game.elf> --disc <ISO> …` (`Core.cs:109–110`).
- **Tekken 4:**
  - El launcher verifica la ISO y extrae `SCES_508.78`.
  - Arranca `t4native.exe <ELF> --disc <ISO> --memcard … --window` (`launcher/Core.cs:430`).
- **Runtime común:**
  - `load_elf` (`deps/ps2-web-recomp/runtime/src/system.cpp:375–405`) copia cada `PT_LOAD` del ELF a la RAM emulada.
  - De ahí salen las secciones de datos (en Tekken 4, `.data` 380 KB, `.rodata` 314 KB y `.vudata`, más el resto del segmento).
  - Todos los recursos (modelos, texturas, audio, vídeo, módulos IOP) se leen de la ISO.
- **Sin ISO ninguno de los dos funciona.** El exe aporta la ejecución del código; el disco aporta los datos.

### 2.4 ¿Cambia algo técnicamente exigir la ISO?

- **Hecho:** exigir la ISO (y verificar su hash) hace que el exe no sea un juego autónomo. Sin el ELF y la ISO del usuario no arranca, y no contiene los recursos.
- **Hecho:** exigir la ISO **no elimina** el código traducido del exe. Ese código está en el binario que se distribuye, tenga o no el receptor el disco.
- **Hecho:** los dos proyectos exigen la ISO exactamente igual (volcado único verificado por SHA-256, ELF extraído localmente). No es una diferencia entre ellos.

## 3. Diferencias reales entre los dos modelos

| Aspecto | Tekken Tag (publicado) | Tekken 4 (actual) |
|---|---|---|
| Código EE y VU traducido en el exe | Sí | Sí |
| Microcódigo VU original literal en el exe | ≈8,4 KB | No (≈256 B de constantes) |
| Componente GPL en el exe | **Sí**: ayudante microVU de PCSX2 (GPL-3.0-or-later) junto al código del juego. El propio `PROVENANCE.md` reconoce que la *Corresponding Source* GPLv3 no se puede ofrecer (cuestión abierta 2) | **No**: Apache-2.0, MIT, BSD-2/3 y Zlib; sin GPL (`NOTICE`) |
| Fuentes publicadas | Fuentes propias sin el código generado ni el perfil PGO; no es la *Corresponding Source* completa; no había compilación pública desde la ISO para v0.2.0 | Repositorio completo con la cadena reproducible desde la ISO del usuario (`gen_recomp.py --check-determinism`, hashes del código generado fijados) |
| Binario distribuido | Sí, en Releases públicas | No (decisión de precaución, §0) |
| Runtime de VC++ | En el paquete | En el paquete privado (§ informe de binarios) |

Lo único que distingue de verdad los dos modelos es **la decisión de distribuir o no el binario**. El binario de Tekken 4 es, en lo técnico, *menos* problemático que el de Tekken Tag: no tiene GPL mezclada con código del juego y no lleva microcódigo literal.

## 4. Riesgos jurídicos (separados de los hechos)

No soy abogado. Esta sección enumera preguntas que los hechos anteriores plantean; no las resuelve.

1. **Código traducido como obra derivada.** El exe contiene una traducción automática del programa del juego. Es razonable suponer que eso cuenta como reproducción o transformación de un programa protegido, pero que lo sea o no es una cuestión jurídica, y el proyecto **no** tiene licencia del titular. Esto vale **igual** para los dos proyectos.
2. **Exigir la ISO no es, por sí mismo, una autorización.** Es una medida técnica que reduce el uso sin disco, pero no da derecho a redistribuir el código traducido. Si una excepción de interoperabilidad, de copia privada o de *fair use* cubre algo depende de la jurisdicción y de los hechos. Esas excepciones suelen limitar el uso a quien posee la copia y excluir la redistribución, pero eso hay que confirmarlo con asesoría.
3. **Que otros proyectos lo hagan no lo hace legal.** Que otras recompilaciones públiquen binarios o solo fuentes no prueba nada sobre la licitud. No he verificado cómo distribuyen las dos recompilaciones de Tekken 4 citadas en F0.
4. **GPL (solo Tekken Tag).** Distribuir un binario GPL-3.0 sin poder ofrecer su *Corresponding Source* es un incumplimiento de licencia, independiente de los derechos del juego. Tekken 4 no tiene este riesgo.
5. **Coherencia.** Publicar el binario de Tekken Tag y no el de Tekken 4 no reduce el riesgo del primero, y el criterio no es coherente. Los mismos argumentos sirven para publicar los dos o para ninguno.

## 5. Conclusión

- **Técnicamente**, Tekken Tag y Tekken 4 distribuirían el mismo tipo de artefacto:
  - código EE y VU1 traducido estáticamente desde el ELF del disco;
  - el runtime de ps2-web-recomp, con los datos y recursos leídos en ejecución del ELF y la ISO del usuario;
  - la misma exigencia de ISO verificada.
- **La recomendación de no distribuir `t4native.exe` es un criterio de precaución**, no una diferencia técnica. Además, me equivoqué al registrarla como decisión tuya: D-P5 sigue abierta.
- Si decides publicar el binario de Tekken 4, el riesgo técnico-jurídico es el mismo que ya asumiste con Tekken Tag sobre el código del juego, **sin** el problema añadido de la GPL. Si decides no publicarlo, el mismo razonamiento obliga a revisar los binarios publicados de Tekken Tag.
- **La decisión es tuya.** Si es posible, conviene tomarla con asesoría jurídica y aplicarla igual a los dos proyectos.

En cualquier caso, si publicas el binario de Tekken 4, conviene hacerlo con:
- un `PROVENANCE.md` equivalente al de Tekken Tag, que declare que contiene código traducido sin licencia libre;
- las mismas licencias y avisos que ya lleva el paquete PRIVATE;
- la ISO exigida y verificada como hasta ahora.

## 6. Qué no se ha hecho

No se ha modificado ningún archivo de los dos proyectos (salvo crear este informe). No he recompilado, no he ejecutado los motores, `recovery_test` ni campañas, y no he publicado nada. La consulta a GitHub fue una lectura anónima de la página pública de Releases de Tekken Tag; no he descargado nada.
