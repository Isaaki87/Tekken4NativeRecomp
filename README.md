# Tekken 4 Native Recomp

Static recompilation of **Tekken 4 (PAL, SCES-50878, version 1.00)** for PC, with **IronGS**
(`irongs/`, a native Vulkan PS2 GS renderer, fragment shader interlock) as its renderer.

**No game data is in this repository**: no disc image, no executable, no DATA*.BIN, no IRX, no
translated code, no saves or captures. You need your own copy of the disc; the tools read it by path
and check it against `games/tekken4/iso.lock.json`.

Status: F3 (native runtime). The translated game runs headless from the ELF entry to its display-mode menu
with the runtime's diagnostic software GS; IronGS is not wired in yet. See `docs/ESTADO_PROYECTO.md`.

## Rebuild from a clean machine

Requirements: `toolchain.lock.json` (clang 23.1.4, CMake, Ninja, Python 3.10+, Git; Windows also
the MSVC 14.44 headers and the Windows SDK). Every tool writes a log in `logs/`.

```
git clone --recurse-submodules <this repository>
python tools/bootstrap.py                            # check the toolchain
python tools/fetch_deps.py                           # pinned dependencies (deps.lock.json) into deps/
python tools/disc.py verify --iso <Tekken 4.iso>     # size, SHA-256, SYSTEM.CNF, boot ELF hash
python tools/disc.py extract-elf --iso <Tekken 4.iso>  # only the boot ELF, into cache/
python tools/build_irongs.py                         # IronGS + CTest (serial)
python tools/build_recomp.py                         # eerecomp / vurecomp (ps2-web-recomp, pinned)
python tools/gen_recomp.py --check-determinism       # generated/tekken4, compared with the lock
python tools/build_runtime.py                        # native diagnostic executable (build/runtime/ps2run)
python tools/run_diag.py --iso <Tekken 4.iso> --expect games/tekken4/diag.lock.json  # controlled run from the ELF entry
python tools/vu_overlays.py list                     # VU microcode packets of the ELF
python tools/clean.py                                # remove build/ and generated/
python tools/recovery_test.py --iso <Tekken 4.iso>   # all of the above from GitHub in a temp dir
```

## Layout

| Path | Content |
|---|---|
| `irongs/` | IronGS (submodule, Apache-2.0; fork of CoreGS, see `irongs/IRONGS.md`) |
| `games/tekken4/` | disc identity, recompiler configuration, expected hashes (no game data) |
| `tools/` | bootstrap, dependencies, disc, builds, generation, cleaning, recovery, audit |
| `audit/f2/` | F2.1 provenance and similarity results (locations and statistics only) |
| `docs/`, `reports/` | project state, decisions, roadmap, hand-over, phase reports (Spanish) |
| `deps/`, `cache/`, `build/`, `generated/`, `logs/` | regenerated, never versioned |

## Licence

Own code: Apache-2.0 (`LICENSE`). Third parties: `NOTICE`. Tekken 4 is © Bandai Namco
Entertainment; this project is not affiliated with or endorsed by it and distributes none of its data.
