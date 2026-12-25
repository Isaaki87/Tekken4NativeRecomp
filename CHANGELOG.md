# Changelog

All notable changes to Tekken 4 Native Recomp are listed here. Versions follow
[Semantic Versioning](https://semver.org/). Results marked *lab* were certified on the development
bench (Ryzen 7 5700X3D + RTX 4080 SUPER) against recorded reference runs; they have not yet been
measured on other hardware.

## Unreleased

## [0.3.0] — 2026-12-25 — "Renaissance of Steel"

New engine (`cd372413…`) on IronGS Core, and launcher 0.3.0.

### Added

- The public package no longer has the engine or any code translated from the game: **IronBuilder** makes it on the player's PC from
  their own disc image, without installing anything, and accepts only the certified result.
- DirectX 11 and DirectX 12 besides Vulkan; internal scales x1, x1.25, x1.5, x1.75, x2 and x3; output resolution; bilinear, Lanczos,
  EASU and IronScaler filters.
- **IronUpdater**, for signed updates that undo themselves if something fails. It is included but off: there is no official key yet, so
  new versions are installed by hand. **IronCheats**: temporary cheats and permanent unlocks.
- SSE2, SSE4.1 and AVX2 versions of the translated code, chosen at start.

### Changed

- A new installation starts with DirectX 11, x1, the bilinear filter, automatic output, 4:3, progressive 60 Hz, VSync and full screen. So does
  the Original profile, which also turns the cheats off. Existing settings are kept.
- The package no longer carries the Visual C++ runtime DLLs: the launcher checks that Windows has them and offers Microsoft's installer.

### Fixed

- 16:9: spectators no longer appear and disappear at the sides; the Tekken Force life bar matches its frame again.

## [0.2.0] — 2026-12-13 — "HD & Ultra"

New engine (`t4native.exe` SHA-256 `6dc23b0f…`) on IronGS 0.2.0 (`4d8f68a`), and launcher 0.2.0.

### Added

- **Graphics profiles**: Original (x1, 640×448, default), HD (x2, 1280×896) and Ultra (x3, 1920×1344): the game's
  own 3D drawn at a higher internal resolution, no texture packs, same simulation (*lab*: EE cycles and guest
  state identical at x1/x2/x3 on five routes, 4:3 and 16:9). Launcher selector *Graphics*; engine ini key
  `graphics = original | hd | ultra` (`T4_GRAPHICS`; `T4_SCALE` still overrides).
- Automatic presentation filter: FSR 1 EASU when the picture is enlarged to the window, Lanczos-2 when reduced.

### Changed

- IronGS 0.2.0 generic core: scaled render targets with the HD sprite fixes (aligned sprite edges, batch and
  per-sprite UV clamps) that remove the seams of scaled 2D.
- 16:9: the render frustum and the model side-plane test follow the wider view (no more bands of missing geometry
  at the edges), and the fight HUD keeps its proportions (bars, timer, names, damage counters, Tekken Force labels,
  ranking header).
- *Lab* performance (Ryzen 7 5700X3D + RTX 4080 SUPER): every profile holds 60.0 fps at 60 Hz progressive and
  50.0 fps in the game's PAL 50 Hz mode; Ultra costs about +1 ms of GPU and +100 MB of VRAM over Original; CPU
  unchanged. The 50 Hz lab runs used the game's interlaced PAL mode: 50 Hz *progressive* at HD and Ultra has only
  been checked functionally (start, 50.00 Hz, scale).

### Known limitations

- ROG Ally X: physical validation of this version pending.
- HD (x2): a 1-pixel coverage gap on the ground of one outdoor stage was seen in lab tests with the PAL interlaced
  mode (IronGS rasterisation at exactly x2; Original and Ultra are not affected); left for IronGS 0.2.1.
- 16:9 remains experimental: some 2D texts and effects may still appear stretched.

## [0.1.1] — 2026-12-10 — "Steel Shield"

Maintenance, security and RecompLauncher integration release. **The engine is the v0.1.0 one, unchanged**
(`t4native.exe` SHA-256 `63ed0b61…`); only the launcher and the package change.

- Added Windows Easy Setup, direct Play and in-launcher settings for RecompLauncher.
  Managed settings and memory cards live in RecompLauncher's data folder.
- Launcher hardening (engine unchanged): the engine and the gamepad probe inherit only the handles they
  need (`PROC_THREAD_ATTRIBUTE_HANDLE_LIST`); a package never starts an engine outside its own folder;
  Explorer is started from the Windows folder; no reflection in the self-test; version information in the
  executable; high-entropy ASLR; deterministic build (Roslyn `/deterministic`, .NET Framework 4.8 reference
  assemblies), with `tools/build_launcher.py --verify-reproducible`.
- Engine integrity check: the packaged launcher carries the SHA-256 of `engine\t4native.exe` and of the
  Visual C++ runtime DLLs (`build_launcher.py --engine --crt`) and refuses to start a modified, missing or
  foreign file (any unlisted DLL in `engine\` too). The verified files stay locked against writing while
  the launcher holds the engine. `make_package.py` refuses a launcher whose catalog differs from the package.
- The launcher is built as an explicit x64 program (`/platform:x64`, PE32+), matching the x64-only engine.
  The Roslyn version used for the bit-identical build (4.14.0-3.26424.7) is pinned in `toolchain.lock.json`
  and the reproducible build is documented in `docs/BUILDING.md`.
- The launcher reports version 0.1.1 and no longer calls itself a release candidate on its *About* page.

## [0.1.0] — 2026-12-08 — "First Strike"

First public release: a prebuilt Windows package (`Tekken4NativeRecomp-v0.1.0-win64.zip`, see its
`PROVENANCE.md`) and the source archive. Both need your own disc image; you can also build the engine from
source (see [docs/BUILDING.md](docs/BUILDING.md)).

### Base: release candidate RC2

- Static recompilation of the PAL game executable (SCES-50878, v1.00) to native x86-64 code on top of
  the ps2-web-recomp runtime; ahead-of-time VU1 microcode translation.
- IronGS native Vulkan graphics backend (a CoreGS fork), native x1 internal resolution.
- SDL3 window, audio and input: keyboard and gamepads (hot-plug, two players, remapping).
- PS2 memory card in a file, with automatic backups of the last 5 sessions.
- Graphical launcher (Windows, .NET Framework 4.8): ISO verification, game language
  (English, Spanish, French, German, Italian), display, audio and control settings, logs.
- Window and fullscreen (F11), V-Sync, 60 Hz progressive (480p) mode.

### Added

- **50 Hz progressive mode** (Panoramic Steel 50): the game's own PAL 50 Hz timing, shown as a full
  progressive picture instead of interlaced fields. *Lab: 50.00 fps, frame time P99 20.1 ms on 4 cores.*
- **Experimental 16:9 widescreen (Hor+)**: the fight camera widens horizontally with the same vertical
  field of view, camera and gameplay. Menus, character select and videos stay 4:3 with side bars; the
  picture format is switched per frame on black transition frames, so 3D is never shown squeezed.
  The window opens at 1280×720 in 16:9 and 1280×960 in 4:3. See *Known limitations*.
- **Engine profile** (`auto`, `compas`, `secuencial`). `auto` (default) picks the optimised threading on
  machines with 4 or more physical cores (counted within the process affinity) and the RC2 sequential
  threading otherwise. The engine log names the profile in use.

### Changed

- **Steel Trident** (F9.2): VU1 runs on its own thread, in parallel with the EE.
- **Steel Compass** (F9.3): the GS thread wakes on events instead of polling, the frame pacer uses a
  single high-resolution wait, input is polled as late as possible and the VU ring signals on every
  submission. Active with the `compas` profile.
- **Steel Core** (F10): exact memoisation of CLUT decoding and of the palette keys in IronGS, on by
  default (`COREGS_CLUT_DECODE_MEMO=0` / `COREGS_CORE2_PALETTE_KEY_MEMO=0` switch them off).
- Every change above was certified as exact in the lab: 7/7 reference runs (picture, audio and game
  state hashes) match the RC2 behaviour, and the sequential profile still matches.

### Known limitations

- 16:9 is experimental: the fight HUD, rankings and other 2D drawn over 3D scenes are stretched, and
  objects at the far left and right edges can be missing (the game's own culling is unchanged).
- A rare pause of about 0.5 s (roughly once every 20–40 minutes, seen only with the 4-core profile).
  The game then continues normally, with no audio cut. The cause is under investigation.
- On 2 physical cores 60 Hz does not hold (≈57 fps); 50 Hz does.
- The performance changes of this version have not yet been measured on the ROG Ally X. The previous
  engine on battery reached ≈57 fps (Turbo) and ≈52 fps (13 W) at 60 Hz.
- Native x1 internal resolution only (HD scaling is planned for v0.1.1).
- Windows x64 only.

[0.1.1]: https://github.com/Isaaki87/Tekken4NativeRecomp/releases/tag/v0.1.1
[0.1.0]: https://github.com/Isaaki87/Tekken4NativeRecomp/releases/tag/v0.1.0
