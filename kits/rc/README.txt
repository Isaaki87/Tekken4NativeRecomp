TEKKEN 4 NATIVE RECOMP — release candidate v0.1.0 (PRIVATE validation package)
================================================================================

For your own machines only, not for distribution: the engine (engine\t4native.exe) contains code translated
from the game's executable. No game data is included or downloaded.

Tested requirements
- Windows 10 1903 or later (tested on Windows 11), 64-bit.
- A GPU with Vulkan 1.2 or later and a current driver.
- .NET Framework 4.8 (part of Windows 10 and 11) for the launcher.
- Your own 1:1 ISO image of the Tekken 4 PAL disc (SCES-50878, v1.00, "Es,Fr,De,En,It"):
  4,476,272,640 bytes, SHA-256 826121dc…3376f3e6a.
- Tested machines: PC Ryzen 7 5700X3D + RTX 4080 SUPER, 32 GB; ROG Ally X (see limitations).
  No other minimum requirements are claimed.

Use
1. Extract the whole ZIP into a folder (spaces, brackets and accents are fine).
2. Open Tekken4Launcher.exe.
3. "Choose ISO…" and pick the image. The first time its integrity is verified (a few seconds) and the game is
   prepared; later starts are immediate. If you move the ISO, choose it again.
4. Pick the language (English, Spanish, French, German or Italian). The launcher changes at once, the game
   (menus, texts and subtitles) when you press PLAY.
5. Press PLAY. The game always starts in its progressive mode (480p at 60 Hz, 4:3 picture), with no selector.
   In the game: F11 switches between window and fullscreen; Esc closes the game.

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

Known limitations
- ROG Ally X: 480p at 60 Hz is stable only on the charger. On battery it drops below 60 (Turbo ≈57 fps;
  13 W ≈52 fps, measured in phase F7.7B).
- PAL 50 Hz and PAL 60 Hz are kept for internal diagnostics only; the launcher does not offer them.
- 4:3 picture at native x1 resolution; no widescreen or advanced scaling in this version.
- The French, German and Italian launcher texts have not been reviewed by native speakers.

If something fails
- The launcher shows the error and the log path. Logs: "About" → "Open logs folder" (launcher.log and
  engine-*.log). Attach them to a report; they contain no game data.
