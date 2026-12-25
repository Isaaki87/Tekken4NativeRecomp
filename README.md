
# TEKKEN 4 — NATIVE RECOMP

**The King of Iron Fist Tournament returns. Natively on PC.**

![Version](https://img.shields.io/badge/version-0.3.0-blue)
![Platform](https://img.shields.io/badge/platform-Windows%20x64-0078D6)
![Renderer](https://img.shields.io/badge/renderer-DX11%20%7C%20DX12%20%7C%20Vulkan-red)
![Graphics](https://img.shields.io/badge/graphics-IronGS%20Core-orange)
![Status](https://img.shields.io/badge/status-Early%20Release-yellow)
![License](https://img.shields.io/badge/license-Apache--2.0-green)

<a href="https://recomplauncher.com"><picture><source media="(prefers-color-scheme: dark)" srcset="https://recomplauncher.com/assets/press/launcher/badge-light.svg"><img alt="Get it on RecompLauncher" src="https://recomplauncher.com/assets/press/launcher/badge-dark.svg" height="48"></picture></a>

---

## About the project

**Tekken 4 Native Recomp** is an independent static recompilation project bringing the original
PlayStation 2 version of Tekken 4 to modern PCs.

Rather than recreating the game from scratch, this project recompiles the original game code into native
x86-64 code, supported by a dedicated PS2 runtime and the IronGS Core graphics backend.

Our philosophy is simple:

**Preserve the original game. Reduce hardware requirements. Improve the experience.**

> **Two ways to play, both with your own legally obtained disc image** (it is never included):
> - **Package** (`Tekken4NativeRecomp-v0.3.0-win64.zip` in
>   [Releases](https://github.com/Isaaki87/Tekken4NativeRecomp/releases)): extract, run `Tekken4Launcher.exe` and
>   choose your disc image. The engine is made on your PC from it, once, in a few minutes; then press PLAY. The package
>   contains no game code. See `PROVENANCE.md` in it.
> - **Build from source**: this repository contains no game code and no game data; you generate and build
>   the engine on your own PC from your disc image, see **[docs/BUILDING.md](docs/BUILDING.md)**.

## Features

- Native x86-64 execution of the statically recompiled game executable.
- Ahead-of-time VU1 microcode recompilation.
- Multithreaded execution (EE, VU1 and GS on separate threads on 4+ core CPUs).
- DirectX 11, DirectX 12 and Vulkan rendering through IronGS Core.
- SSE2, SSE4.1 and AVX2 versions of the translated code, chosen at start.
- Internal resolution x1 (640×448), x1.25, x1.5, x1.75, x2 (1280×896) and x3 (1920×1344), and an output resolution selector.
- Bilinear, Lanczos, automatic (FSR 1 EASU / Lanczos) and IronScaler upscaling filters.
- **IronBuilder**: the engine is made on your PC from your own disc image. The download has no game code.
- **IronUpdater** (included, **not active yet**): signed updates that undo themselves if something fails. Until the project's official key
  exists, new versions are installed by hand.
- **IronCheats**: optional temporary cheats (nothing is saved while one is on) and permanent unlocks with a copy of the card.
- Progressive 50 Hz and 60 Hz video modes.
- Experimental Hor+ 16:9 widescreen with corrected fight HUD proportions.
- High-resolution frame pacing and independent audio timing.
- Keyboard and gamepads (hot-plug, two players, remapping).
- Fullscreen and windowed presentation.
- PS2 memory card in a file, with automatic backups.
- Graphical launcher with profiles, full gamepad use and diagnostics, in English, Spanish, French, German and Italian.
- The game's own five PAL languages.

## Video modes

| Mode | Aspect ratio | Target FPS |
|---|---|---|
| Progressive (default, reference) | 4:3 | 60 |
| Progressive Wide (experimental) | 16:9 | 60 |
| PAL Progressive | 4:3 | 50 |
| PAL Progressive Wide (experimental) | 16:9 | 50 |

A new installation starts with the **Original** profile: DirectX 11, x1, bilinear filter, automatic output, 4:3, progressive 60 Hz, VSync,
full screen, no cheats. The other profiles and every setting are in *Graphics*. An update keeps your settings.

The scales change only the resolution the game's own 3D is drawn at; the simulation is the same (lab: identical
EE cycles and game state at x1, x2 and x3 on five routes, 4:3 and 16:9).

The 50 Hz mode keeps the game's original PAL timing and speed while showing the full progressive picture
instead of the original interlaced output. It is best on a 50/100 Hz or VRR display.

Widescreen widens the horizontal field of view of the fight camera while keeping the original vertical
field of view. Menus, character select and videos stay 4:3 with side bars. See *Known limitations*.

## Built for efficiency

Performance is not only about higher frame rates. The design goals are:

- Stable frame delivery at the game's original refresh rate.
- Low CPU overhead, so the game holds its speed on modest and handheld PCs.
- Late input polling and single-wait frame pacing.
- Exact behaviour: optimisations must not change the game.

The game stays limited to its selected original refresh rate: spare performance goes into stability and
efficiency, not into running the game faster.

## Under the hood

### IronGS

A graphics backend based on CoreGS that processes PlayStation 2 GS graphics natively
through DirectX 11, DirectX 12 and Vulkan.

### Project Steel

The engineering operations behind this release:

| Operation | What it changed |
|---|---|
| Steel Trident | VU1 runs on its own thread |
| Steel Compass | Event-driven GS thread, single-wait frame pacing, late input polling |
| Steel Core | Exact caching of palette (CLUT) decoding in IronGS |
| Panoramic Steel 50 | 50 Hz progressive mode and experimental 16:9 widescreen |
| Steel HD / Panoramic Steel (v0.2.0) | IronGS 0.2.0 scaled rendering (x2/x3), HD sprite fixes, 16:9 HUD and edge fixes |
| Renaissance of Steel (v0.3.0) | IronGS Core with three APIs, fractional scales, SIMD variants, IronBuilder, IronUpdater, IronCheats, new launcher |

Every optimisation is checked against recorded reference runs: picture, audio and game-state hashes must
match exactly. See [CHANGELOG.md](CHANGELOG.md).

## Getting started

You will need:

- Windows 10 (1903 or later) or Windows 11, 64-bit.
- A GPU with DirectX 11, DirectX 12 or Vulkan 1.2, and a current driver.
- The current [Microsoft Visual C++ Redistributable (x64)](https://aka.ms/vc14/vc_redist.x64.exe). Many PCs already have it; the launcher
  says so if it is missing.
- Your own 1:1 ISO image of the supported disc (below).
- Only to build from source: the toolchain listed in [docs/BUILDING.md](docs/BUILDING.md) (clang 23.1.4, CMake, Ninja,
  Python, Visual Studio 2022 Build Tools).

### Supported game version

| Property | Value |
|---|---|
| Game | Tekken 4 |
| Platform | PlayStation 2 |
| Region | PAL (Es/Fr/De/En/It) |
| Serial | SCES-50878 |
| Disc version | 1.00 |
| Image size | 4,476,272,640 bytes |
| Image SHA-256 | `826121dcb5a85a8f085c267bcd385114e2d9c160b921291bce9d95a3376f3e6a` |

Game data is not included and is never downloaded. Use the package from
[Releases](https://github.com/Isaaki87/Tekken4NativeRecomp/releases), or follow
[docs/BUILDING.md](docs/BUILDING.md) to build the engine and launcher from your own disc image.
The package needs no build toolchain. The launcher needs .NET Framework 4.8 (part of Windows 10 and 11).

For a package with `recomplauncher.json`, select your PAL v1.00 ISO in RecompLauncher Easy Setup and
keep the ISO available for Play. RecompLauncher keeps its settings, memory card and logs in its
managed data folder. The standalone launcher uses `%LOCALAPPDATA%\Tekken4NativeRecomp` by default.

Before every start the launcher checks the SHA-256 of `engine\t4native.exe` and of the DLL next to it against the
list built into it, and refuses a modified, missing or extra file. It does not connect to the internet: IronUpdater is off in v0.3.0,
so look for new versions in [Releases](https://github.com/Isaaki87/Tekken4NativeRecomp/releases). There is no telemetry. Do not share `engine\t4native.exe` or the `.ironbuilder` folder: they carry code translated from your disc. Antivirus results can change
over time and are not a guarantee; the SHA-256 of each release file is published next to it.

## Tested hardware

| Machine | Result |
|---|---|
| Ryzen 7 5700X3D + RTX 4080 SUPER, 32 GB, Windows 11 (development bench) | All four modes hold 60.00 / 50.00 fps on 4 cores; frame time P99 16.8 ms (60 Hz) and 20.1 ms (50 Hz) |
| Same bench limited to 2 physical cores | 50 Hz holds; 60 Hz does not (≈57 fps) |
| Same bench, v0.2.0 profiles | Original, HD and Ultra hold 60.00 fps at 60 Hz progressive and 50.00 fps in the game's PAL 50 Hz mode; Ultra costs ≈ +1 ms GPU and +100 MB VRAM. 50 Hz progressive at HD/Ultra checked functionally only |
| ASUS ROG Ally X (Windows 11) | Measured with an older engine only: 60 Hz on battery reached ≈57 fps (Turbo) and ≈52 fps (13 W). v0.2.0 was not validated on it |
| First bench, v0.3.0 | DirectX 11 x1, 20 minutes: 60 fps, frame time P99 16.8 ms, no audio cut. DirectX 12 and Vulkan, 4 minutes each: 60 fps |

Recommended: 4 or more physical cores. No other minimum requirements are claimed yet. Hardware reports are
very welcome.

## Known limitations

This is an early release of an ongoing engineering project.

- **16:9 is experimental.** The fight HUD keeps its proportions and the edges are no longer culled, but some
  2D texts and effects may still appear stretched. Use 4:3 for maximum visual fidelity.
- **Physical tests are pending.** v0.3.0 was tested on one PC, mostly by automatic tests with hidden windows and no sound. Not verified: ROG Ally X,
  a second PC, AMD and Intel graphics, sound by ear, a real gamepad, visible full screen, and a PC without the Visual C++ runtime.
- **Updates are manual** in v0.3.0: it cannot update itself, not even once later versions have the official key.
- **x2 scale:** v0.2.0 showed a 1-pixel line on the ground of one outdoor stage in the game's interlaced PAL mode. It has not been checked
  again in v0.3.0; the default mode is progressive.
- The programs have no Authenticode signature: Windows SmartScreen may warn.
- **Rare pause of about 0.5 s.** Roughly once every 20–40 minutes, seen only with the 4-core profile, the
  game can freeze for about half a second and then continue normally (no audio cut, no change to the
  match). The cause is under investigation.
- On 2 physical cores 60 Hz does not hold; use 50 Hz.
- Only the PAL disc above is supported.
- Windows x64 only; Linux and Android builds are not currently supported.
- The French, German and Italian launcher texts have not been reviewed by native speakers.

## Roadmap

### v0.1.0 — First Strike

- [x] Native Windows execution
- [x] IronGS Vulkan backend
- [x] Multithreaded VU1
- [x] Progressive 50/60 Hz modes
- [x] Experimental widescreen
- [x] Graphical launcher

### v0.1.1 — Steel Shield (maintenance)

- [x] Launcher security hardening (handle inheritance, engine path, Explorer path)
- [x] Engine and runtime integrity check before every start
- [x] Explicit x64 launcher, deterministic and reproducible build
- [x] RecompLauncher integration (`recomplauncher.json`)

### v0.2.0 — HD & Ultra

- [x] IronGS 0.2.0 scaled rendering
- [x] 2x and 3x rendering modes (HD and Ultra)
- [x] Automatic EASU / Lanczos-2 presentation
- [x] 16:9 HUD proportions and edge culling fixes
- [x] Original (x1) stays the default for low-power devices

### v0.3.0 — Renaissance of Steel

- [x] IronGS Core with DirectX 11, DirectX 12 and Vulkan
- [x] Fractional internal scales, output resolution selector and IronScaler
- [x] SSE2, SSE4.1 and AVX2 translated code
- [x] 16:9 spectators and Tekken Force life bar fixes
- [x] New launcher, IronCheats and IronBuilder
- [ ] IronUpdater active (needs the official key)
- [ ] Physical validation on ROG Ally X

### Future operations

- [ ] Linux support
- [ ] Steam Deck compatibility
- [ ] Bazzite compatibility
- [ ] ARM64 support
- [ ] Android research
- [ ] Further graphics accuracy improvements

## Reporting issues

When reporting an issue, please include:

- CPU and GPU model.
- Operating system.
- Graphics driver version.
- Project version (and Git commit if you built from source).
- Selected video mode and picture format.
- Steps to reproduce the issue.
- The launcher and engine logs (launcher: *System → Diagnostics → Create report*); they contain no game data.

Please never attach disc images, extracted game files, the `generated/` folder or engine executables.

Handheld performance reports are especially welcome.

## License

The project's own code is licensed under the [Apache License 2.0](LICENSE). Third-party components keep
their own licences; see [NOTICE](NOTICE).

## Credits and acknowledgements

This project builds upon the work of the PlayStation 2 recompilation, emulation and open-source
communities:

- **ps2-web-recomp** by Samir Nuri (MIT): static recompiler and PS2 runtime. Its IPU tables come from
  **Play!** (BSD-2-Clause).
- **CoreGS** by João Alano and the GT4Recomp contributors (moesuito/coregs, Apache-2.0, with the MIT
  notice of its GT4Recomp lineage): the base of IronGS.
- **SDL3** (Zlib): window, input and audio.
- **Khronos Vulkan-Headers** (Apache-2.0 / MIT) and **glslang** (BSD/MIT/Apache-2.0).
- **PCSX2**, used only as an external visual reference for comparing pictures; none of its code is used.

Third-party components keep their licences and copyright notices; see [NOTICE](NOTICE) and
`irongs/NOTICE`.

## Disclaimer

Tekken 4 Native Recomp is an unofficial, independent fan engineering project.

It is not affiliated with, endorsed by or sponsored by Bandai Namco Entertainment or Sony Interactive
Entertainment.

Tekken and all associated characters, trademarks, artwork and game assets belong to their respective
owners.

No original game assets, game data, disc images or game code are distributed with this project from v0.3.0 on: the engine is made
on the user's PC from the user's own disc image (see `PROVENANCE.md` in the package). The packages of v0.1.0, v0.1.1 and v0.2.0
contained an engine with code translated from the game. The repository and the source archives contain no game code.

---

**Built with precision. Driven by performance. Faithful to the original.**

### THE KING OF IRON FIST TOURNAMENT IS BACK.
