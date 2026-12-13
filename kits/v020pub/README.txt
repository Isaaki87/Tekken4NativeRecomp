TEKKEN 4 NATIVE RECOMP — v0.2.0 "HD and Ultra"
==============================================

Unofficial project, not affiliated with Bandai Namco or Sony. No game data is included or downloaded: you need
your own disc image. The engine (engine\t4native.exe) contains code translated automatically from the game's
executable; that code has no free licence and belongs to its rights holders. See PROVENANCE.md.

Tested requirements
- Windows 10 1903 or later (tested on Windows 11), 64-bit.
- A GPU with Vulkan 1.2 or later and a current driver.
- .NET Framework 4.8 (part of Windows 10 and 11) for the launcher.
- Your own 1:1 ISO image of the Tekken 4 PAL disc (SCES-50878, v1.00, "Es,Fr,De,En,It"):
  4,476,272,640 bytes, SHA-256 826121dc…3376f3e6a.
- Tested machines: PC Ryzen 7 5700X3D + RTX 4080 SUPER, 32 GB; ROG Ally X (see limitations).
  Recommended: 4 or more physical cores. No other minimum requirements are claimed.

Use
1. Extract the whole ZIP into a folder (spaces, brackets and accents are fine).
2. Open Tekken4Launcher.exe.
3. "Choose ISO…" and pick the image. The first time its integrity is verified (a few seconds) and the game is
   prepared; later starts are immediate. If you move the ISO, choose it again.
4. Pick the language (English, Spanish, French, German or Italian). The launcher changes at once, the game
   (menus, texts and subtitles) when you press PLAY.
5. Under "Display" choose the graphics, the refresh rate and the picture format (see "Video modes").
6. Press PLAY. In the game: F11 switches between window and fullscreen; Esc closes the game.

Video modes
- Graphics (internal resolution of the game's own 3D; no texture packs, no gameplay changes): Original (x1,
  640×448, lowest consumption, default), HD (x2, 1280×896) or Ultra (x3, 1920×1344). The picture is fitted to
  the window or screen automatically: FSR 1 EASU when enlarging, Lanczos-2 when reducing.
  Suggested: Original for 720p and handhelds (ROG Ally X at low power), HD for 1080p, Ultra for 1440p and 4K.
- Refresh rate: 60 Hz progressive (480p, the game's original mode, default) or 50 Hz progressive (the game's own
  PAL 50 Hz mode, with its exact speed and timing, shown whole and progressive instead of interlaced). 50 Hz is
  best on a 50/100 Hz or VRR display; on a 60 Hz display one picture in five is shown twice.
- Picture format: 4:3 (original, default) or 16:9 widescreen (EXPERIMENTAL). 16:9 widens the 3D view to the
  sides with the same vertical view, the same camera and the same gameplay; the fight HUD keeps its proportions.
  Menus and videos stay 4:3 with bars.
- VSync: off = lowest latency; on = no tearing. Window or fullscreen (F11).
- 60 Hz with 4:3 is the reference: go back to it if anything looks wrong.

Engine
- With 4 or more physical cores the engine uses its optimised threads (VU1 on its own thread, event wake-ups,
  one-wait pacing and late input polling); with fewer, the thread layout of release candidate RC2, which does
  better on 2 cores. It is automatic. The engine log names the profile in use.

Controls
- Gamepads: detected automatically; the first is player 1 (selectable under "Controls"), another is player 2.
  They can be connected and disconnected while playing. Buttons can be remapped.
- Keyboard (player 1), defaults: arrows = d-pad, Z = Cross, X = Circle, A = Square, S = Triangle, Q = L1,
  W = R1, 1 = L2, 2 = R2, Enter = Start, Backspace = Select; left stick I/J/K/L. Remappable.

Data and saves
- Settings, memory card (cards\Card1.ps2), automatic card copies (the newest 5, before each session) and logs:
  %LOCALAPPDATA%\Tekken4NativeRecomp. Kept when you update to another version.
- Portable mode: put an empty file portable.txt next to Tekken4Launcher.exe; data then goes to the "user" folder.
- To save: Options → Memory Card (PS2) → Save Data (or turn Auto Save on). The first time the game offers to
  format the new card: accept. With saved data the game reads it at start.
- The card is the same in every video mode.

Known limitations
- ROG Ally X: this version's performance was measured on the lab PC only; physical validation on the Ally X is
  pending. At low power use Original; Ultra is not meant for 13 W. If it does not reach 60 on battery, 50 Hz
  progressive is an exact alternative of the game itself.
- With 2 physical cores, 60 Hz does not hold (≈57 fps); 50 Hz does.
- 16:9 is experimental: some 2D texts and effects may still appear stretched.
- HD (x2): a thin 1-pixel line on the ground of one outdoor stage was seen (in lab tests with the PAL interlaced
  mode). Original and Ultra do not show it.
- Rarely (about once every 20-40 minutes, seen only on 4+ core machines) the game can freeze for about
  half a second and then continue normally (no audio cut, no change to the match). Cause still under investigation.
- The French, German and Italian launcher texts have not been reviewed by native speakers.

Integrity and RecompLauncher
- Before every start the launcher checks the SHA-256 of engine\t4native.exe and of the runtime DLLs in
  engine\ against the list built into it. If a file was modified, is missing or does not belong to the
  package (an extra DLL too), it refuses to start: extract the whole ZIP again.
- The launcher has no network access, no updater and no telemetry. Antivirus results can change over time
  and are not a guarantee; check the SHA-256 of the ZIP against the .sha256 file published with it.
- RecompLauncher: recomplauncher.json describes the package. In RecompLauncher, Easy Setup asks for your
  ISO and prepares the game; Play starts it. Settings, memory card and logs then live in RecompLauncher's
  data folder, separate from %LOCALAPPDATA%\Tekken4NativeRecomp.

If something fails
- The launcher shows the error and the log path. Logs: "About" → "Open logs folder" (launcher.log and
  engine-*.log). Attach them to a report; they contain no game data.
