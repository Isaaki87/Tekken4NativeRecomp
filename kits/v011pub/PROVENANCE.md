# Provenance / Procedencia — Tekken 4 Native Recomp v0.1.1

Source tag / Etiqueta de las fuentes: `v0.1.1`, IronGS `v0.1.0` (`3cd71b5`).
v0.1.1 changes only the launcher and the package; the engine is the v0.1.0 one (tag `v0.1.0`, `348c1a8`), unchanged. /
La v0.1.1 solo cambia el launcher y el paquete; el motor es el de la v0.1.0, sin cambios.

## Engine / Motor — `engine/t4native.exe`

- SHA-256 `63ed0b61a4e6e52aa2ebbf12ff060dd694a0370563afc166b2ce53b2fc9a8bdb`, 19,710,976 bytes.
- Contents / Contenido:
  - ps2-web-recomp runtime (MIT, Samir Nuri, `d8a0a452`) with the 18 project patches in `patches/`; its IPU VLC
    tables come from Play! (BSD-2-Clause);
  - **game code translated automatically** from the boot executable of Tekken 4 PAL (SCES-50878 v1.00): 75 EE
    code units (guest `0x00180000`–`0x002ABFFF`) and the VU1 microprograms, translated ahead of time;
  - IronGS Vulkan renderer (Apache-2.0, fork of CoreGS with the MIT notice of its GT4Recomp lineage);
  - SDL3 (Zlib, `4efb4a0d`), linked statically; Vulkan-Headers (Apache-2.0 / MIT); project host code (Apache-2.0).
- **It contains game code translated automatically from the original program and recompiled VU microprograms. That
  code has no free license and belongs to its rights holders.** / **Contiene código del juego traducido
  automáticamente y microprogramas VU recompilados; ese código no tiene licencia libre y pertenece a sus titulares.**
- It does not contain the game's data or assets: the data sections of the executable and every asset (models,
  textures, sound, video, IOP modules) are read at run time from your own ELF and disc image. / No contiene los datos
  ni los recursos del juego: se leen en ejecución de tu ELF y tu imagen de disco.
- No GPL code. / Sin código GPL.
- Built with clang 23.1.4 (x86_64-pc-windows-msvc, `-O3`, no `-march` flags: baseline x86-64), MSVC 14.44.35207
  libraries, Windows SDK 10.0.26100.0.

## Runtime DLLs (`engine/`)

| File | Origin | SHA-256 |
|---|---|---|
| msvcp140.dll | Microsoft Visual C++ 2022 runtime (redist 14.44.35112, files 14.44.35211) | `0f885b509a685d2bbfa652fed26b5fb31d88fbdab0a978c641d1c7b8aa460aa9` |
| msvcp140_atomic_wait.dll | same / ídem | `640b2aefced484d0368eea5bdd06addd0658a3a70a49256e560d6923b404a479` |
| vcruntime140.dll | same / ídem | `d5e4d9a3e835fa679450145d6a7d94e36573a509317111904d9b3712c30d9066` |
| vcruntime140_1.dll | same / ídem | `1f2d41c4aa5db0bc33ebf7b66d72943a817d7ce6cbe880502a9403823633093f` |

Vulkan is provided by your graphics driver (`vulkan-1.dll`); it is not included. / Vulkan lo aporta el controlador.

## Launcher — `Tekken4Launcher.exe`

- SHA-256 `2cd3026729edc6472266f2cae2f918b7deef658cd6b0bf6f786afdc7d8a6d067`, 194,048 bytes, version 0.1.1.
  Project code (C#, .NET Framework 4.8), Apache-2.0. No game data; the icon is drawn from geometric shapes.
  No network access, no updater, no telemetry.
- Explicit x64 (PE32+, IL only). Built with Roslyn `csc` 4.14.0-3.26424.7 (Visual Studio 2022 Build Tools) against
  the .NET Framework 4.8 reference assemblies, deterministic: the same sources, compiler, engine and runtime DLLs
  give the same bytes (`docs/BUILDING.md`, *Reproducible launcher build*).
- It carries the SHA-256 of `engine/t4native.exe` and of the four runtime DLLs above and refuses to start the
  engine if any of them differs, is missing, or if an unlisted DLL is in `engine/`. / Lleva el SHA-256 del motor y
  de las cuatro DLL y no arranca el motor si alguno difiere, falta o hay una DLL no listada en `engine/`.

## Not included / No incluido

Disc image, BIOS, the original ELF, music, video, textures, models, IOP modules, memory cards, saves, save states,
compilers and personal data. The launcher extracts only the boot ELF from your verified image, on your machine.

## Sources / Fuentes — `Tekken4NativeRecomp-v0.1.1-source.zip`

- The complete sources of the `v0.1.1` tag, IronGS at its pinned revision, the patch series, the pinned dependency
  list, the toolchain pins and the build tools. Code generated from the game is **not** included: `tools/gen_recomp.py`
  and `tools/vu_aot.py` regenerate it from your own disc image, and its SHA-256 is pinned in `games/tekken4/` (the
  build stops on any difference). Instructions: `docs/BUILDING.md`.
- Launcher reproducibility (verified internally): bit-identical from two independent folders.
- Engine reproducibility (verified internally for v0.1.0): the engine was rebuilt from the tag's sources in the
  development tree and differs from the previous build only in the PE link timestamp (2 bytes). A rebuild on a
  second, clean machine has **not** been verified.

## Open questions / Cuestiones abiertas (not resolved by this release / no resueltas por esta versión)

1. Distributing translated game code requires rights that the project has **not** obtained. Requiring the user's own
   disc image is a technical measure, not a licence. / La distribución de código del juego traducido requiere derechos
   que el proyecto **no** ha obtenido. Exigir la imagen del disco propia es una medida técnica, no una licencia.
2. VC++ runtime redistribution relies on the distributor's Visual Studio licence (Distributable Code). / La
   redistribución del runtime de VC++ depende de la licencia de Visual Studio de quien distribuye.
