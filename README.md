# TEKKEN 4 — NATIVE RECOMP

**The King of Iron Fist Tournament returns. Natively on PC.**

![Version](https://img.shields.io/badge/version-0.1.0-blue)
![Platform](https://img.shields.io/badge/platform-Windows%20x64-0078D6)
![Renderer](https://img.shields.io/badge/renderer-Vulkan-red)
![Graphics](https://img.shields.io/badge/graphics-IronGS-orange)
![Status](https://img.shields.io/badge/status-Early%20Release-yellow)

---

## About the project

**Tekken 4 Native Recomp** is an independent static recompilation project bringing the original PlayStation 2 version of Tekken 4 to modern PCs.

Rather than recreating the game from scratch, this project recompiles the original game code into native executable code, supported by a dedicated PS2 runtime and the IronGS graphics backend.

Our philosophy is simple:

**Preserve the original game. Reduce hardware requirements. Improve the experience.**

## Features

- Native x86-64 execution.
- Static EE recompilation.
- Ahead-of-time VU1 recompilation.
- Multithreaded execution.
- Native Vulkan rendering through IronGS.
- Progressive 50 Hz and 60 Hz video modes.
- Experimental Hor+ widescreen support.
- High-precision frame pacing.
- Independent audio timing.
- Gamepad support.
- Fullscreen and windowed presentation.
- Multilingual graphical launcher.
- Original PAL game content and languages.

## Video modes

| Mode | Aspect ratio | Target FPS |
|---|---|---|
| PAL Progressive | 4:3 | 50 |
| PAL Progressive Wide | 16:9 | 50 |
| Progressive | 4:3 | 60 |
| Progressive Wide | 16:9 | 60 |

The 50 Hz progressive mode preserves the original PAL timing while presenting the full progressive image instead of the original interlaced output.

Widescreen support expands the horizontal field of view while preserving the original vertical field of view.

## Built for efficiency

Performance is not just about achieving higher frame rates.

Tekken 4 Native Recomp focuses on:

- Stable frame delivery.
- Low CPU overhead.
- Reduced GPU workload.
- Low input latency.
- Efficient resource management.
- Handheld gaming PCs.
- Preservation of the original game behaviour.

The game remains limited to its selected original refresh rate. Additional performance headroom is intended to improve stability and efficiency rather than accelerate gameplay.

## Under the hood

### IronGS

A dedicated graphics backend based on CoreGS, evolving towards efficient and accurate PlayStation 2 graphics processing through native Vulkan.

### Project Steel

The engineering operations behind this release:

| Operation | Purpose |
|---|---|
| Steel Trident | Multithreaded VU1 execution |
| Steel Compass | Frame pacing and thread synchronisation |
| Steel Core | Graphics and palette processing optimisation |
| Panoramic Steel 50 | Progressive 50 Hz and widescreen presentation |

Every major optimisation is evaluated against reference executions to detect regressions in game behaviour, graphics and audio.

## Getting started

You will need:

- A compatible Windows 10 or Windows 11 64-bit system.
- A compatible Vulkan graphics device and driver.
- Your own legally obtained Tekken 4 PAL disc image.

### Supported game version

| Property | Value |
|---|---|
| Game | Tekken 4 |
| Platform | PlayStation 2 |
| Region | PAL |
| Serial | SCES-50878 |
| Disc version | 1.00 |

Game data is not included in this repository.

Follow the installation and build instructions provided with the release to prepare the native executable using your own disc image.

## Known limitations

This is an early release of an ongoing engineering project.

- Widescreen support is experimental.
- Some HUD elements and 2D overlays may appear stretched in widescreen mode.
- Original 4:3 mode is recommended for maximum visual fidelity.
- Internal HD resolution scaling is not yet available.
- Hardware compatibility is still being evaluated.
- Linux and Android builds are not currently supported.

## Roadmap

### v0.1.0 — First Strike

- [x] Native Windows execution
- [x] IronGS Vulkan backend
- [x] Multithreaded VU1
- [x] Progressive 50/60 Hz modes
- [x] Experimental widescreen
- [x] Graphical launcher

### v0.1.1 — Operation Steel HD

- [ ] Efficient internal resolution scaling
- [ ] 2x and 3x rendering modes
- [ ] Improved HD presentation
- [ ] Preservation of low-power performance at native resolution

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
- Project version.
- Selected video mode.
- Steps to reproduce the issue.
- Relevant logs or screenshots.

Handheld performance reports are especially welcome.

## Credits and acknowledgements

This project builds upon the work of the PlayStation 2 recompilation, emulation and open-source development communities.

Special thanks to the developers and contributors behind CoreGS, PS2 Web Recomp, SDL3, Vulkan and the other open-source technologies used by this project.

Third-party components retain their respective licenses and copyright notices.

## Disclaimer

Tekken 4 Native Recomp is an unofficial, independent fan engineering project.

It is not affiliated with, endorsed by or sponsored by Bandai Namco Entertainment or Sony Interactive Entertainment.

Tekken and all associated characters, trademarks, artwork and game assets belong to their respective owners.

No original game assets or disc images are distributed with this project.

---

**Built with precision. Driven by performance. Faithful to the original.**

### THE KING OF IRON FIST TOURNAMENT IS BACK.
