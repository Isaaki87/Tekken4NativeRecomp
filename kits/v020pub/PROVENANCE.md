# Provenance / Procedencia — Tekken 4 Native Recomp v0.2.0

Source tag / Etiqueta de las fuentes: `v0.2.0`, IronGS `0.2.0` (`4d8f68a8c85178499cd1c766a70abaf154797314`).
v0.2.0 brings a new engine (graphics profiles Original/HD/Ultra, IronGS 0.2.0, 16:9 fixes) and launcher 0.2.0. /
La v0.2.0 trae un motor nuevo (perfiles gráficos Original/HD/Ultra, IronGS 0.2.0, correcciones 16:9) y el launcher 0.2.0.

## Engine / Motor — `engine/t4native.exe`

- SHA-256 `6dc23b0f2c1d3a1440afe618e1743285978c031542d2cdbe7885108f516269f2`, 20,255,744 bytes.
- Contents / Contenido:
  - ps2-web-recomp runtime (MIT, Samir Nuri, `d8a0a452`) with the 18 project patches in `patches/`; its IPU VLC
    tables come from Play! (BSD-2-Clause);
  - **game code translated automatically** from the boot executable of Tekken 4 PAL (SCES-50878 v1.00): EE code
    (guest `0x00180000`–`0x002ABFFF`, generated tree SHA-256 `d962b7b6…` pinned in `games/tekken4/generated.lock.json`)
    and the VU1 microprograms, translated ahead of time;
  - IronGS 0.2.0 Vulkan renderer (Apache-2.0, fork of CoreGS with the MIT notice of its GT4Recomp lineage), with
    internal scaling x1/x2/x3 and Lanczos-2 / FSR 1 EASU presentation (EASU written in plain GLSL after the design of
    AMD FidelityFX Super Resolution 1.0, MIT, Copyright (c) 2021 Advanced Micro Devices, Inc.);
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

- SHA-256 `221239aadd29db910376c5f82305fcda801e26ed4c20add7bbe4bfb7db3bf894`, 199,680 bytes, version 0.2.0.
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

## Sources / Fuentes — `Tekken4NativeRecomp-v0.2.0-source.zip`

- The complete sources of the `v0.2.0` tag, IronGS at its pinned revision, the patch series, the pinned dependency
  list, the toolchain pins and the build tools. Code generated from the game is **not** included: `tools/gen_recomp.py`
  and `tools/vu_aot.py` regenerate it from your own disc image, and its SHA-256 is pinned in `games/tekken4/` (the
  build stops on any difference). Instructions: `docs/BUILDING.md`.
- Launcher reproducibility (verified internally): bit-identical from two independent folders.
- Engine reproducibility (verified internally for v0.2.0): the engine was rebuilt from the same sources in a separate
  build folder and differs from the packaged one only in the PE link timestamp (2 bytes). A rebuild on a
  second, clean machine has **not** been verified.

## Open questions / Cuestiones abiertas (not resolved by this release / no resueltas por esta versión)

1. Distributing translated game code requires rights that the project has **not** obtained. Requiring the user's own
   disc image is a technical measure, not a licence. / La distribución de código del juego traducido requiere derechos
   que el proyecto **no** ha obtenido. Exigir la imagen del disco propia es una medida técnica, no una licencia.
2. VC++ runtime redistribution relies on the distributor's Visual Studio licence (Distributable Code). / La
   redistribución del runtime de VC++ depende de la licencia de Visual Studio de quien distribuye.
