# Building Tekken 4 Native Recomp

This guide builds the engine and the launcher from source. **To just play, the prebuilt package
`Tekken4NativeRecomp-v0.2.0-win64.zip` from the Releases is enough** (no toolchain needed).

The repository contains no game code: the engine's translated code is generated on your machine from your
own disc image. No game data is downloaded, copied or written into the repository; the tools read the
image in place and extract only the boot executable into the ignored `cache/` folder.

> **Status.** These are the steps used on the development machine for v0.1.0, v0.1.1 and v0.2.0 (for v0.2.0
> the engine was rebuilt from the tag's sources in a second folder and differs only in the PE link timestamp).
> A full rebuild from a fresh clone on a second machine
> has not been verified yet. If a step fails, please
> open an issue with the tool's log (see *Logs*).

## 1. Requirements

### Disc image

Only one disc is supported: **Tekken 4, PAL, SCES-50878, version 1.00** (languages Es/Fr/De/En/It).
You need a 1:1 ISO image of your own disc:

| Property | Expected value |
|---|---|
| Size | 4,476,272,640 bytes |
| SHA-256 | `826121dcb5a85a8f085c267bcd385114e2d9c160b921291bce9d95a3376f3e6a` |

Other regions, versions or modified images are rejected by `tools/disc.py verify`.

### Toolchain (pinned in `toolchain.lock.json`)

| Tool | Version |
|---|---|
| Windows | 10 1903 or later, 64-bit (tested on Windows 11) |
| clang / LLVM | **23.1.4 exactly** (the translated code is certified with this compiler) |
| CMake | 3.24 or later (tested 4.4.4) |
| Ninja | 1.11 or later (tested 1.13.2) |
| Python | 3.10 or later (tested 3.10.5) |
| Git | 2.40 or later |
| MSVC runtime and libraries | Visual Studio 2022 Build Tools, MSVC 14.44 |
| Windows SDK | 10.0.26100.0 |
| Vulkan | runtime 1.2 or later from your GPU driver (no Vulkan SDK needed) |
| .NET Framework | 4.8 (part of Windows 10/11; builds and runs the launcher) |
| C# compiler (launcher) | Roslyn `csc` **4.14.0-3.26424.7** from Visual Studio 2022 Build Tools, with the .NET Framework 4.8 reference assemblies; needed only for a bit-identical launcher (see *Reproducible launcher build*) |

`tools/bootstrap.py` checks all of them and prints the pinned version of anything missing. It installs
nothing. Third-party sources (ps2-web-recomp, SDL3, Vulkan-Headers, glslang) are downloaded by
`tools/fetch_deps.py` at the commits and hashes pinned in `deps.lock.json`.

### Disk space

About 1 GB for the repository, dependencies, translated code and build folders (measured: deps 0.2 GB,
engine build 0.14 GB, IronGS build 0.04 GB), plus your disc image.

## 2. Build

Run every command from the repository root, in a terminal where clang, CMake and Ninja are on `PATH`.

```powershell
git clone --recurse-submodules https://github.com/Isaaki87/Tekken4NativeRecomp.git
cd Tekken4NativeRecomp
python tools/bootstrap.py
python tools/fetch_deps.py
python tools/disc.py verify --iso "D:\path\to\Tekken 4.iso"
python tools/disc.py extract-elf --iso "D:\path\to\Tekken 4.iso"
python tools/build_irongs.py
python tools/build_recomp.py
python tools/gen_recomp.py --check-determinism
python tools/vu_aot.py
python tools/build_runtime.py
python tools/build_launcher.py --self-test "D:\path\to\Tekken 4.iso"
python tools/make_package.py
```

What each step does:

1. `bootstrap.py`: checks the toolchain.
2. `fetch_deps.py`: downloads the pinned third-party sources into `deps/`.
3. `disc.py verify`: checks the size, SHA-256, ISO9660 volume, `SYSTEM.CNF` and boot executable.
4. `disc.py extract-elf`: writes only the boot executable to `cache/tekken4/` (hash-checked).
5. `build_irongs.py`: builds the IronGS graphics backend (submodule `irongs/`).
6. `build_recomp.py`: builds the pinned static recompiler tools.
7. `gen_recomp.py --check-determinism`: translates the game executable to C++ in `generated/`
   twice and checks that both runs are identical and match the hashes in `games/tekken4/generated.lock.json`.
8. `vu_aot.py`: translates the VU1 microcode ahead of time, also checked against pinned hashes.
9. `build_runtime.py`: compiles the engine, `build/runtime/t4native.exe`.
10. `build_launcher.py`: compiles the launcher, `build/launcher/Tekken4Launcher.exe`, and runs its self-test.
11. `make_package.py`: assembles a ready-to-play folder and ZIP in `build/package/`
    (`Tekken4NativeRecomp-v0.1.0-win64-PRIVATE` by default; pass `--version`), with the licence files.

Every hash check that fails stops the build: a mismatch means a different disc, a different compiler
or a modified tool, and the result would not be the certified one.

`generated/`, `cache/`, `build/` and `deps/` are ignored by Git. `generated/`, the engine and the package
contain code derived from the game: keep them out of the repository.

### Reproducible launcher build

The launcher is built as an explicit x64 .NET Framework 4.8 program with a deterministic compiler run
(`/platform:x64 /deterministic /pathmap`, reference assemblies instead of the installed framework). The
packaged launcher also carries the SHA-256 of the engine and of the Visual C++ runtime DLLs it ships with
(`engine-catalog.json`, embedded as a resource) and refuses to start anything else.

```powershell
$crt = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Redist\MSVC\14.44.35112\x64\Microsoft.VC143.CRT"
python tools/build_launcher.py --out build/v020/launcher --engine build/runtime/t4native.exe --crt $crt `
  --verify-reproducible --self-test "D:\path\to\Tekken 4.iso"
python tools/make_package.py --version 0.2.0 --public --tag v0.2.0 --texts kits/v020pub `
  --engine build/runtime/t4native.exe --launcher build/v020/launcher/Tekken4Launcher.exe --crt $crt
```

- The build log names the compiler (`compiler: Roslyn …`) and the launcher's SHA-256.
- `--verify-reproducible` builds a second time and stops if the two differ. The result does not depend
  on the folder the repository is in.
- Same sources, same Roslyn version (4.14.0-3.26424.7), same reference assemblies, same engine
  (`6dc23b0f…`) and same runtime DLLs (redist 14.44.35112) give the v0.2.0 launcher exactly:
  `221239aadd29db910376c5f82305fcda801e26ed4c20add7bbe4bfb7db3bf894`. A different engine or runtime
  changes the embedded list and therefore the hash.
- Without `--engine` the launcher is a source build: it has no list and checks nothing (logged).
- Without Roslyn the tool falls back to the .NET Framework `csc` (C# 5): it works, but is not
  deterministic.
- `make_package.py` stops if the launcher's list does not match the packaged `engine` folder.

## 3. Play

1. Open `build/package/Tekken4NativeRecomp-v0.1.0-win64-PRIVATE/Tekken4Launcher.exe`
   (you can move that folder anywhere).
2. *Choose ISO…*: pick your disc image. It is checked the first time.
3. Choose the language, the refresh rate (60 Hz or 50 Hz progressive) and the picture format
   (4:3, or experimental 16:9), then press **PLAY**.
4. In the game, **F11** toggles fullscreen and **Esc** quits.

Keyboard defaults (player 1): arrows = d-pad, Z = Cross, X = Circle, A = Square, S = Triangle,
Q = L1, W = R1, 1 = L2, 2 = R2, Enter = Start, Backspace = Select, I/J/K/L = left stick.
Gamepads are detected automatically and can be remapped in the launcher.

Settings, the memory card (`cards\Card1.ps2`, with automatic backups of the last 5 sessions) and logs
are kept in `%LOCALAPPDATA%\Tekken4NativeRecomp`. Put an empty `portable.txt` next to the launcher to
keep them in a `user` folder beside it instead.

## Logs

The launcher's *About → Open logs folder* opens `launcher.log` and `engine-*.log`. The build tools
write their logs to `logs/`. Logs contain no game data and can be attached to an issue.

## Advanced: engine profile

`auto` (default) uses the optimised threading with 4 or more physical cores and the RC2 sequential
threading otherwise. You can force one with the environment variable `T4_PROFILE=compas` or
`T4_PROFILE=secuencial`, or with `profile=` in the engine settings file.
