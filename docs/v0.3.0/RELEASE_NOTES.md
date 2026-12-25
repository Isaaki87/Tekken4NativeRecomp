<!-- DRAFT. Not published. Fill in the hashes marked … from the signed build (docs/v0.3.0/PUBLICAR.md). -->
## Tekken 4 Native Recomp v0.3.0

**The game is not included, in any form: you need your own disc image** (Tekken 4 PAL, SCES-50878, v1.00). Unofficial project, not affiliated
with Bandai Namco or Sony.

### Highlights

- **No game code in the download.** The engine is made on your PC from your disc image, once, in a few minutes, without development tools.
- **DirectX 11, DirectX 12 and Vulkan**, on the new IronGS Core renderer. Internal scales from x1 to x3, output resolution and four filters.
- **New launcher**: profiles, full gamepad use, diagnostics, five languages.
- **IronUpdater**: signed updates from the launcher, with your settings and saves kept.
- **IronCheats**: temporary cheats (nothing is saved while one is on) and permanent unlocks with a copy of the card.
- **16:9 fixes**: spectators no longer appear and disappear at the sides; the Tekken Force life bar matches its frame.

### Install

0. You need the current **Microsoft Visual C++ Redistributable (x64)**. Many PCs already have it; if not, the launcher says so and opens
   [Microsoft's official download](https://aka.ms/vc14/vc_redist.x64.exe).
1. Extract the whole ZIP to a folder you can write to.
2. Run `Tekken4Launcher.exe` and choose your ISO.
3. Wait for the engine (lab PC: 75 s with 8 cores, 129 s with 4, 254 s with 2) and press PLAY.

A new installation starts with DirectX 11, x1, bilinear filter, 4:3, 60 Hz, VSync and full screen.

**Coming from v0.1.x or v0.2.0:** those launchers have no updater. Extract v0.3.0 to a new folder; your settings and memory card in
`%LOCALAPPDATA%\Tekken4NativeRecomp` are kept.

### Files

| Asset | SHA-256 |
|---|---|
| `Tekken4NativeRecomp-v0.3.0-win64.zip` | `…` |
| `update.json`, `update.json.sig` | signed list for IronUpdater |
| `Tekken4NativeRecomp-v0.3.0-source.zip` | `…` |

Engine made on your PC: `cd372413e2ce2a75392e689241a1f6119d73fe8fca00a0b4078f1cbebb720536`.

### Known limitations

- Tested on one PC (Ryzen 7 5700X3D, RTX 4080 SUPER). ROG Ally X, AMD and Intel graphics: <!-- update after the physical tests -->not verified.
- 16:9 is experimental. Use 4:3 for the original picture.
- On 2 physical cores 60 Hz may not hold.
- The programs have no Authenticode signature: Windows SmartScreen may warn.
- Do not share `engine\t4native.exe` or `.ironbuilder`: they carry code translated from your disc.
