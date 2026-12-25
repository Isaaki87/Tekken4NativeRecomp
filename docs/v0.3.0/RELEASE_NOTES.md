## Tekken 4 Native Recomp v0.3.0 — Renaissance of Steel

**The game is not included, in any form: you need your own disc image** (Tekken 4 PAL, SCES-50878, v1.00). Unofficial project, not affiliated
with Bandai Namco or Sony.

> **Please read:** this version was tested on one PC only, mostly by automatic tests. **The physical tests are still pending** (see *Not verified yet*).
> IronUpdater is included but **not active**: new versions are installed by hand for now.

### Highlights

- **IronGS Core** renderer with **DirectX 11, DirectX 12 and Vulkan**.
- **Rendering optimisations**: fewer texture uploads and less repeated work, with the same picture.
- **IronBuilder**: no game code in the download. The engine is made on your PC from your disc image, once, in a few minutes, without
  development tools.
- **Fractional internal scales** (x1, x1.25, x1.5, x1.75, x2, x3), output resolution, and four filters including **IronScaler**.
- **16:9 and Tekken Force fixes**: spectators no longer appear and disappear at the sides; the life bar matches its frame.
- **IronCheats**: temporary cheats (nothing is saved while one is on) and permanent unlocks with a copy of the memory card.
- **New launcher**: profiles, gamepad use, diagnostics, five languages.
- **SSE2, SSE4.1 and AVX2** versions of the translated code, chosen at start.
- **IronUpdater**: ready for signed updates; it will be activated when the project's official key exists.

### Install

1. You need the current **Microsoft Visual C++ Redistributable (x64)**. Many PCs already have it; if not, the launcher says so and opens
   [Microsoft's official download](https://aka.ms/vc14/vc_redist.x64.exe).
2. Extract the whole ZIP to a folder you can write to.
3. Run `Tekken4Launcher.exe` and choose your ISO.
4. Wait for the engine (test PC: 75 s with 8 cores, 129 s with 4, 254 s with 2) and press PLAY.

A new installation starts with DirectX 11, x1, bilinear filter (no FSR), 4:3, progressive 60 Hz, VSync and full screen.

**Coming from v0.1.x or v0.2.0:** extract v0.3.0 to a new folder. Your settings and memory card in `%LOCALAPPDATA%\Tekken4NativeRecomp` are kept.

### Files

| File | SHA-256 |
|---|---|
| `Tekken4NativeRecomp-v0.3.0-win64.zip` | `@@WIN@@` |
| `Tekken4NativeRecomp-v0.3.0-source.zip` (with the IronGS sources) | `@@SRC@@` |

Engine made on your PC: `cd372413e2ce2a75392e689241a1f6119d73fe8fca00a0b4078f1cbebb720536`.

### Not verified yet

ROG Ally X and other handhelds, a second PC, AMD and Intel graphics, sound by ear, a real gamepad during play, visible full screen, and a PC
without the Visual C++ runtime. Reports are very welcome: *System → Diagnostics → Create report* has neither your name nor your folders.

What was tested, on a Ryzen 7 5700X3D with an RTX 4080 SUPER: the same picture with the three APIs, 20 minutes at 60 fps with DirectX 11 and
no audio cuts in the engine's counters, and the complete first installation from the ZIP.

### Known limitations

- 16:9 is experimental. Use 4:3 for the original picture.
- On 2 physical cores 60 Hz may not hold.
- This version cannot update itself later: the first version with the official key has to be installed by hand.
- The programs have no Authenticode signature: Windows SmartScreen may warn.
- Do not share `engine\t4native.exe` or `.ironbuilder`: they carry code translated from your disc.
