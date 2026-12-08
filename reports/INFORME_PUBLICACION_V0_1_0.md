# Informe — «Estreno de Acero»: publicación de la v0.1.0

Fecha: 2026-12-08. Autor: Claude 1. Mandato: «OPERACIÓN ESTRENO DE ACERO — AUTORIZACIÓN DE PUBLICACIÓN v0.1.0».

## 1. Resultado

| Elemento | Estado |
|---|---|
| Etiqueta `v0.1.0` (repositorio principal) | **Publicada** → commit `348c1a8` (objeto de etiqueta `44b9e187`) |
| `main` (repositorio principal) | **Publicada**, avance rápido `12ca6e0..348c1a8`; incluye tu README `12ca6e0` |
| Etiqueta `v0.1.0` y `main` de IronGS | **Publicadas** → `3cd71b5` (objeto de etiqueta `b4d9edf8`), avance rápido `c7f7e58..3cd71b5` |
| Puntero del submódulo `irongs` en `v0.1.0` | `3cd71b5`, presente en el remoto de IronGS |
| GitHub Release | **No creada**: el navegador no tiene sesión en GitHub y `gh` no está instalado. Notas preparadas (§6) |
| Visibilidad | Los dos repositorios siguen **privados** (§5) |
| Binarios | **Ninguno publicado**, por decisión: solo código fuente |
| `recovery_test` | **No ejecutado** |

Comprobación del remoto (`git ls-remote`): `refs/heads/main` y `refs/tags/v0.1.0^{}` apuntan a `348c1a8` en el principal y a `3cd71b5` en IronGS.

## 2. Bloqueos reales de publicación

1. **Repositorios privados.** La etiqueta y la Release solo las ves tú mientras los dos repositorios sean privados. Hacerlos públicos es una decisión tuya y la haces tú (Settings → General → Danger Zone → Change visibility). Debe hacerse **en los dos**: el repositorio principal clona IronGS como submódulo y `git clone --recurse-submodules` fallará si IronGS sigue privado.
2. **GitHub Release pendiente de ti.** No puedo iniciar sesión por ti. Los pasos y el texto están en §6; no hay que adjuntar ningún archivo.

Ninguno de los dos afecta al código: la v0.1.0 está congelada y etiquetada.

## 3. Política de distribución: solo código fuente

- `t4native.exe` contiene código traducido del ejecutable del juego. Por eso no se publica, igual que `generated/`, `cache/` y el paquete `build/package/…-PRIVADO.zip`.
- Cada usuario compila el motor con su propia ISO, siguiendo `docs/BUILDING.md`.
- El repositorio no contiene la ISO, recursos del juego ni código generado (§4).
- Limitación declarada en `docs/BUILDING.md`: la compilación completa desde un clon limpio en otra máquina **no está verificada** para esta versión. Verificarla sería `recovery_test` o una prueba equivalente, y para eso necesito tu autorización.

## 4. Auditoría final

| Comprobación | Resultado |
|---|---|
| `tools/repo_audit.py` | OK: 144 archivos versionados, 18 parches fijados (hash y SPDX) |
| Historial completo del principal (64 commits, 421 blobs): archivos protegidos (`iso/bin/elf/irx/chd/…`, `SCES_*`, `generated/`, `cache/`, `build*/`, `deps/`, `.env`, claves) | 0 |
| Historial completo de IronGS (23 commits, 449 blobs) | 0 (las 9 coincidencias son el código fuente `src/cache/hw_cache*`, falsos positivos) |
| Código traducido en el historial (`kUnits`, `entries_NNNN`, `unit_NNNN(`) en todas las revisiones de los dos repositorios | 0 |
| Patrones de secretos (tokens de GitHub, AWS, Slack, OpenAI y Google, claves privadas, `password/token/api_key = "…"`) | 0 en los dos |
| Blobs mayores de 2 MB | 0 en los dos |
| Dependencias | Todas fijadas en `deps.lock.json` (commit o SHA-256): ps2-web-recomp `d8a0a452` (MIT; tablas IPU BSD-2-Clause de Play!), SDL3 `4efb4a0d` (Zlib), Vulkan-Headers 1.4.363.0 (Apache-2.0/MIT), glslang 16.7.0 (BSD/MIT/Apache-2.0, solo herramienta). IronGS: Apache-2.0 con el aviso MIT de su linaje CoreGS/GT4Recomp. Todas coinciden con `NOTICE` |
| Código GPL | Ninguno. PCSX2 solo se usa como referencia visual externa |
| CI (`.github/workflows/ci.yml`) | Sin cambios: auditoría, dependencias fijadas y launcher sin ISO, sin el submódulo |

**Datos personales visibles si haces públicos los repositorios.** No son bloqueos, pero conviene que lo sepas:
- Todos tus commits llevan como autor tu correo personal. GitHub permite usar una dirección `noreply` en adelante, pero no cambia los commits ya publicados.
- Algunos informes y documentos (`reports/`, `docs/ESTADO_PROYECTO.md`, `docs/RELEVO.md`, `audit/f2/auditoria_f2.log`) contienen rutas locales con tu nombre de usuario de Windows (`C:\Users\<usuario>\…`).

## 5. Documentación de publicación

| Archivo | Contenido |
|---|---|
| `README.md` | En inglés. Parte de tu README `12ca6e0`, con el mismo tono y estructura, y añade lo que se indica abajo |
| `CHANGELOG.md` | v0.1.0: base RC2, lo añadido (50p, 16:9 experimental, perfil), lo cambiado (Tridente, Compás, Núcleo) y las limitaciones |
| `docs/BUILDING.md` | Requisitos (ISO con tamaño y SHA-256, herramientas fijadas, espacio medido), los 11 pasos de compilación, juego, controles, datos y registros, perfil avanzado |
| `NOTICE`, `LICENSE`, `irongs/NOTICE` | Sin cambios: verificados frente a `deps.lock.json` |
| `kits/v010/README.txt` y `LEEME.txt` | Añadido el parón de ≈0,5 s a las limitaciones |
| `tools/make_package.py` | Valores por defecto: versión `0.1.0`, textos `kits/v010` |

Lo que añade el README:
- Aviso de publicación solo de código fuente.
- Tabla de hardware contrastado.
- Limitaciones completas.
- Licencia y créditos con nombre: Samir Nuri y ps2-web-recomp, Play!, João Alano y CoreGS/GT4Recomp, SDL3, Khronos, PCSX2 solo como referencia.

Lo que corrige el README:
- «Reduced GPU workload»: no está certificado como afirmación general.
- «Low input latency»: queda como «late input polling».
- «Handheld gaming PCs»: se presenta como objetivo de diseño, no como resultado.

**Hardware contrastado (como figura en el README):**
- Banco 5700X3D + RTX 4080 SUPER con 4 núcleos: los cuatro modos a 60,00/50,00 fps, P99 de 16,8/20,1 ms.
- Con 2 núcleos: 50 Hz se mantiene; 60 Hz no (≈57 fps).
- ROG Ally X: solo medida con el motor anterior (≈57 fps en Turbo y ≈52 fps a 13 W con batería, a 60 Hz). La v0.1.0 está **sin medir** en ella.

**Limitaciones del 16:9 documentadas:**
- El HUD, los rankings y otros elementos 2D sobre 3D se ven estirados.
- Pueden faltar objetos en los bordes, porque el culling no se ha cambiado.
- Menús, selección y vídeos se muestran en 4:3 con bandas.
- Se recomienda 4:3 para la máxima fidelidad.

## 6. GitHub Release: pasos y texto

1. Inicia sesión en GitHub.
2. Abre https://github.com/Isaaki87/Tekken4NativeRecomp/releases/new?tag=v0.1.0
3. Título: `v0.1.0 — First Strike (source-only)`.
4. Descripción: copia la sección `## [0.1.0]` de `CHANGELOG.md` y añade al principio esta línea: `Source-only release: no binaries, no game data. Build the engine from your own Tekken 4 PAL disc image (SCES-50878, v1.00) following docs/BUILDING.md.`
5. **No adjuntes ningún archivo.** GitHub añade solo los ZIP de código fuente, que no contienen datos del juego.
6. Marca *Set as a pre-release* si quieres reflejar el estado «Early Release». No lo he decidido por ti.

Opcional en IronGS: una Release de la etiqueta `v0.1.0` en https://github.com/Isaaki87/IronGS/releases/new?tag=v0.1.0, sin archivos.

## 7. Lo que no está certificado (no se anuncia)

- Validación física de la v0.1.0 (PC del usuario y Ally X): pendiente.
- Parones aislados de ≈0,5 s con el perfil de 4 núcleos (≈1 cada 20–40 min): causa sin determinar. Documentados en el README, el CHANGELOG y los textos del paquete.
- Compilación desde un clon limpio (`recovery_test`): no ejecutada, porque requiere tu autorización.

Durante esta operación no se han hecho optimizaciones, campañas de pruebas, ni cambios en el motor, IronRender, el culling o la simulación.

## 8. Enlaces

- Repositorio: https://github.com/Isaaki87/Tekken4NativeRecomp (privado)
- Etiqueta: https://github.com/Isaaki87/Tekken4NativeRecomp/releases/tag/v0.1.0
- Código en la etiqueta: https://github.com/Isaaki87/Tekken4NativeRecomp/tree/v0.1.0
- Crear la Release: https://github.com/Isaaki87/Tekken4NativeRecomp/releases/new?tag=v0.1.0
- IronGS: https://github.com/Isaaki87/IronGS/tree/v0.1.0 (privado)
