TEKKEN 4 NATIVE RECOMP - v0.3.0
===============================

This package contains nothing of the game. You need your own disc image (1:1 ISO) of Tekken 4 PAL (SCES-50878, v1.00).

The first time
1. Extract the whole ZIP to a folder you can write to (not Program Files).
2. Open Tekken4Launcher.exe and choose your ISO. If it finds it on your PC, it offers it.
3. The game engine is created by itself from your ISO. It takes a few minutes and is done once.
4. Press PLAY.

While the engine is being created
- You can go on using the PC. "Stop for now" or closing the window loses nothing: it goes on later from where it was.
- No development tools have to be installed: no Visual Studio, Python, CMake or LLVM.
- About 200 MB of free space are needed besides the package. It does not connect to the internet.
- If the antivirus removes a file of the "builder" folder, the launcher says so: extract the package again.

Requirements
- 64-bit Windows 10 (1903) or 11, .NET Framework 4.8 (part of Windows) and 4 GB of memory.
- A current Microsoft Visual C++ Redistributable (x64). Many PCs already have it. If it is missing, the launcher says so and opens
  Microsoft's official download: https://aka.ms/vc14/vc_redist.x64.exe
- A graphics card with DirectX 11, DirectX 12 or Vulkan 1.2, and an up-to-date driver.

Gamepad: d-pad or stick to move, A to choose, B to go back, LB/RB to change section, Menu to play. The Windows dialog that picks the ISO does
not work with a gamepad: use "Search this PC" or the touch screen. In the game: F11 full screen, Esc quit.

A new installation starts with the Original profile: DirectX 11, original resolution (x1), bilinear filter, automatic output, 4:3, progressive
60 Hz, VSync, full screen and no cheats. If your PC cannot use DirectX 11, the launcher says so and offers another API. Everything can be
changed in Graphics. Settings of an earlier version are kept.

Updates are manual in this version: the launcher neither looks for nor downloads anything. New versions are in
https://github.com/Isaaki87/Tekken4NativeRecomp/releases: extract the ZIP to a new folder; your data are kept.
(With "portable.txt", first copy that file and the "user" folder.)

Your data (settings, memory card, copies) are in %LOCALAPPDATA%\Tekken4NativeRecomp and are kept from earlier versions. With an empty
"portable.txt" next to the launcher they stay in its "user" folder.

IronCheats: with a temporary cheat on, NOTHING is saved during the session. Permanent unlocks ask first and keep a copy.

The engine made (engine\t4native.exe) and the hidden .ironbuilder folder carry code translated from your disc: they are for you, do not
share them. You may delete .ironbuilder; it only makes the next engine updates faster.

Problems: System > Diagnostics > Create report. It has neither your name nor your folders and is not sent by itself.
