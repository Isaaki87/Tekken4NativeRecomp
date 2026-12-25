# Building Tekken 4 Native Recomp

This guide builds the engine and the launcher from source. **To just play, the prebuilt package
`Tekken4NativeRecomp-v0.2.0-win64.zip` from the Releases is enough** (no toolchain needed).

The repository contains no game code: the engine's translated code is generated on your machine from your
own disc image. No game data is downloaded, copied or written into the repository; the tools read the
image in place and extract only the boot executable into the ignored `cache/` folder.

> **Status.** These are the steps used on the development machine for v0.1.0, v0.1.1 and v0.2.0 (for v0.2.0
> the engine was rebuilt from the tag's sources in a second folder and differs only in the PE link timestamp; since v0.3.0
> the rebuilt engine is identical, see *Reproducible engine*).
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
python tools/build_updater.py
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
11. `build_updater.py`: compiles `IronUpdater.exe`, which the package needs (see `ironupdater/README.md`).
12. `make_package.py`: assembles a ready-to-play folder and ZIP in `build/package/`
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

### Reproducible engine and the public generator

The same sources and tools give `t4native.exe` bit for bit, in any folder and with any number of parallel jobs. Four things used to
change it and are now fixed in `native/CMakeLists.txt` and in the recipe: the PE link date (`T4_PE_TIMESTAMP`), the
text IronGS took from `git describe` (`T4_IRONGS_COMMIT`) and, in the public generator, the Visual Studio version clang looks for;
and the folder of the sources, which clang hashes into the names of anonymous namespaces (`-ffile-prefix-map`).
The v0.3.0 engine is `cd372413e2ce2a75392e689241a1f6119d73fe8fca00a0b4078f1cbebb720536`. Both values change only with a new engine.

The engine carries code translated from the game, so it is never published. The public package has a `builder` folder instead:

```powershell
python tools/make_builder.py                      # build/ironbuilder: from build/runtime/t4native.exe and its .map
python tools/make_package.py --public --version 0.3.0 --builder build/ironbuilder --dxc <dxcompiler.dll> ...
```

- `tools/hollow.py` takes the translated code out of the engine (it becomes zeros in `engine.part`) and records where each piece goes.
- `builder/IronBuilder.cs` (.NET Framework 4.8, part of Windows) reads the boot executable from the user's ISO, translates it with
  `eerecomp`/`vurecomp`, compiles it with `clang.exe` for SSE2, SSE4.1 and AVX2 against the small headers of `builder/include`, puts
  the pieces in their places and accepts the result only if it has the SHA-256 of the engine above. Nothing has to be
  installed: no Visual Studio, Windows SDK, Python, CMake or LLVM.
- `recipe.json` has the SHA-256 of every tool, translated source, object and of the engine. Finished objects stay in `.ironbuilder`
  under their hash: a stopped run goes on, and an engine update compiles only what changed.
- The public package does not carry the Visual C++ runtime DLLs: build its launcher without `--crt`. The launcher checks the runtime of
  Windows (14.44 or later) and offers Microsoft's installer when it is missing.
- `make_builder.py` ends with an audit of the folder; `make_package.py` stops if it found anything of the game.

`IronBuilder --disc <iso> --out <folder> --cache <folder> [--jobs n]`. Exit codes: 0 done, 2 usage, 3 wrong disc, 4 no space, 5 a file of
`builder` is damaged, 6 the compiler failed, 7 the result is not the certified one, 8 already running, 1 anything else.
By default it uses half of the logical processors (2 to 8), below normal priority, and starts no compiler with less than 700 MB of free memory.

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
