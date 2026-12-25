// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// Native host t4native: the ps2-web-recomp command line (host/main.cpp, unchanged) with this file as
// its window layer (open_window/run_window of host/window.hpp). SDL3 gives the window, keyboard,
// gamepads and (experimental) audio; the GS backend is selected at run time:
//
//   T4_GS=irongs    IronGS (Vulkan) draws and answers LOCAL->HOST; the software rasteriser is off (default)
//   T4_GS=both      the software GS keeps drawing and answering; IronGS draws a second picture
//   T4_GS=software  the runtime's software GS, shown through an SDL texture (diagnostic reference)
//
// Other switches: T4_HEADLESS=1 (no window, no input, no pacing), T4_PACE=0 (uncapped), T4_INPUT=0,
// T4_AUDIO=0/1 (SPU2 output, on by default since F7.8), T4_FRAMES_DIR=dir (IronGS frame dumps every --frame-every),
// T4_STATS=file.json (timings and counters at exit), T4_SCALE=n (IronGS internal scale 1|1.25|1.5|1.75|2|3, default 1; overrides
// T4_GRAPHICS / the ini key graphics = original | hd | ultra, x1 / x2 / x3).
//
// F6 user configuration: t4native.ini next to the executable (created with defaults on the first interactive
// run; T4_CONFIG=file or none). Keys language (F8: es|en|fr|de|it, the console language the game reads),
// fullscreen, vsync, audio, volume, gamepad, gs_thread, and video_mode (diagnostics only, not in the file:
// progressive by default |pal60|pal50|selector); environment overrides T4_LANGUAGE, T4_VIDEO_MODE, T4_VSYNC,
// T4_AUDIO, T4_VOLUME, T4_GAMEPAD, T4_GS_THREAD. Headless runs ignore the file.
//
// The emulation runs on the main thread and, with IronGS, the GS on a second thread (F7.5/F7.6, default; both
// modes certified by the reference runs); the host acts once per guest VBlank. Pacing follows the guest's own rate (50 Hz PAL, 60 Hz NTSC/480p as
// the runtime counts it), never the monitor: presentation uses mailbox (or immediate), so a present
// never blocks on the display, and a frame that is late is not caught up in a burst.

#include "window.hpp"

#include "cpu_place.hpp"
#include "irongs_observer.hpp"
#include "isa.hpp"
#include "cpu_features.hpp"
#include "panoramico.hpp"
#include "ironcheats/t4_cheats.hpp"
#include "sampler.hpp"
#include "coregs/caps.h"
#include "coregs/version.h"
#include "ps2/gs_observer.hpp"
#include "ps2/memory.hpp"
#include "ps2/system.hpp"
#include "ps2/vu_ops.hpp"

#include <SDL3/SDL.h>

#include <algorithm>
#include <atomic>
#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <filesystem>
#include <memory>
#include <string>
#include <thread>
#include <vector>

namespace {

enum Button : std::uint16_t {
    kSelect = 1u << 0, kL3 = 1u << 1, kR3 = 1u << 2, kStart = 1u << 3,
    kUp = 1u << 4, kRight = 1u << 5, kDown = 1u << 6, kLeft = 1u << 7,
    kL2 = 1u << 8, kR2 = 1u << 9, kL1 = 1u << 10, kR1 = 1u << 11,
    kTriangle = 1u << 12, kCircle = 1u << 13, kCross = 1u << 14, kSquare = 1u << 15,
};

// F8: both maps are the defaults; the configuration's key_<button> / pad_<button> entries replace them.
struct KeyBinding { SDL_Scancode key; std::uint16_t button; };
KeyBinding kKeys[] = {
    {SDL_SCANCODE_UP, kUp},        {SDL_SCANCODE_DOWN, kDown},     {SDL_SCANCODE_LEFT, kLeft},
    {SDL_SCANCODE_RIGHT, kRight},  {SDL_SCANCODE_Z, kCross},       {SDL_SCANCODE_X, kCircle},
    {SDL_SCANCODE_A, kSquare},     {SDL_SCANCODE_S, kTriangle},    {SDL_SCANCODE_Q, kL1},
    {SDL_SCANCODE_W, kR1},         {SDL_SCANCODE_1, kL2},          {SDL_SCANCODE_2, kR2},
    {SDL_SCANCODE_RETURN, kStart}, {SDL_SCANCODE_BACKSPACE, kSelect},
};

struct PadBinding { SDL_GamepadButton button; std::uint16_t mask; };
PadBinding kPadButtons[] = {
    {SDL_GAMEPAD_BUTTON_SOUTH, kCross},          {SDL_GAMEPAD_BUTTON_EAST, kCircle},
    {SDL_GAMEPAD_BUTTON_WEST, kSquare},          {SDL_GAMEPAD_BUTTON_NORTH, kTriangle},
    {SDL_GAMEPAD_BUTTON_LEFT_SHOULDER, kL1},     {SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER, kR1},
    {SDL_GAMEPAD_BUTTON_LEFT_STICK, kL3},        {SDL_GAMEPAD_BUTTON_RIGHT_STICK, kR3},
    {SDL_GAMEPAD_BUTTON_BACK, kSelect},          {SDL_GAMEPAD_BUTTON_START, kStart},
    {SDL_GAMEPAD_BUTTON_DPAD_UP, kUp},           {SDL_GAMEPAD_BUTTON_DPAD_DOWN, kDown},
    {SDL_GAMEPAD_BUTTON_DPAD_LEFT, kLeft},       {SDL_GAMEPAD_BUTTON_DPAD_RIGHT, kRight},
};

enum class Backend { irongs, both, software };

using Clock = std::chrono::steady_clock;

struct Host {
    Backend backend = Backend::irongs;
    bool headless = false, fullscreen = false, pace = true, input = true, audio = true;  // audio on since F7.8 (D-F7-14)
    std::string frames_dir, stats_path;
    std::uint32_t scale = 4;                 // IronGS's internal scale in quarters: 4 x1, 5 x1.25, 6 x1.5, 7 x1.75, 8 x2, 12 x3
    std::string api = "auto";                // v0.3.0: auto (Vulkan, then Direct3D 12, then 11, by what the card has) | vulkan | d3d12 | d3d11
    bool hidden = false;                     // T4_HIDDEN=1 (tests): the window is made and presented to, never shown
    int output = 0;                          // v0.3.0: height of the shown picture (720, 900, 1080, 1440, 2160); 0: the window's own size
    bool seam_weld = true;                   // v0.3.0 F3, experimental: join corners 1/16 of a pixel apart above x1
    std::string upscale = "auto";            // v0.3.0: auto (FSR 1 EASU, Lanczos-2 when it shrinks) | lanczos | ironscaler | bilinear
    SDL_Window *window = nullptr;
    SDL_Renderer *sdl_renderer = nullptr;  // software backend only
    SDL_Texture *texture = nullptr;
    std::uint32_t tex_w = 0, tex_h = 0;
    std::vector<std::uint32_t> pixels;
    SDL_Gamepad *pads[2] = {};
    bool plugged[2] = {};
    SDL_AudioStream *audio_stream = nullptr;
    std::uint64_t audio_frames = 0, audio_drops = 0;
    std::unique_ptr<coregs::Renderer> gs;
    std::unique_ptr<t4::IronGsObserver> observer;
    std::uint64_t last_scripted = 0;
    // timing
    Clock::time_point start, last, due;
    bool timing = false;
    std::vector<float> frame_ms, work_ms;
    double wait_ms_total = 0, poll_ms_total = 0, soft_present_ms_total = 0;
    std::vector<ps2::Press> input_test;  // T4_INPUT_TEST: virtual key presses fed through the live-input path
    std::vector<ps2::Press> pad2_test;   // T4_PAD2_TEST: scripted presses of a second pad (headless; --press only drives the first)
    std::FILE *frame_csv = nullptr;  // T4_FRAMETIMES: one line per guest frame
    double last_gs_ms = 0;
    double frame_lag_ms = 0, last_gs_wait_us = 0, last_gpu_us = 0;  // F7.7B: per-frame CSV columns
    std::atomic<std::uint64_t> gs_idle_ns{0};  // F7.9: time the GS thread waited for work (its busy time = wall - idle)
    std::uint64_t last_gs_idle_ns = 0;
    std::uint64_t last_vu1_calls = 0, last_vu1_compiled = 0;
    double last_subsystem_ms[4] = {};
    // F6.5 user configuration (t4native.ini; T4_* environment variables override it).
    std::string config_path;
    std::string video_mode = "progressive";  // progressive | pal50p | pal60 | pal50 | selector
    bool video_mode_env = false;             // T4_VIDEO_MODE given (then it applies to scripted runs too)
    bool video_mode_set = false;             // video_mode given (file or environment): `refresh` does not apply
    int refresh = 60;                        // F11: 60 = progressive 480p, 50 = PAL50 shown progressive (pal50p)
    int wide_log = 0;                        // T4_WIDE_LOG: 1 aspect switches, 2 every VBlank (diagnostics)
    std::uint64_t wide_switches = 0;         // F11: 16:9 <-> 4:3 changes of the shown aspect
    bool wide = false;                       // F11: aspect = 16:9 (Hor+ through the probes, panoramico.cpp); false: 4:3
    std::string profile = "auto";            // v0.1.0: auto | compas | secuencial (engine threads, see choose_profile)
    bool compas = false;                     // v0.1.0: the profile in use is Compás (F9.2 + F9.3)
    int physical_cores = 0;                  // v0.1.0: physical cores of the process's affinity mask (0 unknown)
    bool vsync = false;                      // false: mailbox (never waits for the monitor), true: fifo
    int volume = 100;                        // master volume, percent
    std::string gamepad;                     // empty/auto: any; else a substring of the gamepad's name for port 1
    // F8: the game's own video-mode selector given its answer (see choose_video_mode); checked afterwards.
    int auto_choice = -1;                    // the selector's choice code to give (-1: none or already given)
    std::uint32_t auto_crt_mode = 0;         // the SetGsCrt mode the selection must reach (0: no auto selection)
    std::uint64_t auto_check_frame = 0;
    // F6.3 pacing measurements
    Clock::time_point release, first_release;
    bool paced = false;
    std::int64_t ideal_ns = 0;               // sum of the periods since the first paced frame
    std::uint64_t late_frames = 0;           // frames released more than the slack after their due time
    double lost_ms = 0;                      // time dropped by late frames (not caught up)
    std::uint64_t rate_crt_calls = ~0ull, rate_frame0 = 0, rate_cycle0 = 0;
    std::uint64_t audio_queue_max = 0, audio_queue_sum = 0, audio_queue_samples = 0, audio_underruns = 0;  // bytes queued in SDL
    bool audio_playing = false;
    std::vector<std::uint64_t> audio_underrun_frames;  // F7.8: guest frame of the first underruns (diagnostic)
    bool audio_drc = true;                              // F7.8: dynamic rate control (T4_AUDIO_DRC)
    std::uint64_t audio_win_sum = 0, audio_win_n = 0, audio_win_frames = 0, audio_ratio_n = 0;
    double audio_ratio_min = 1.0, audio_ratio_max = 1.0, audio_ratio_sum = 0;
    // F7.5: the GS (IronGS and the runtime's GS front end) on its own thread (T4_GS_THREAD=1): the emulation thread
    // posts the GIF stream, privileged writes, SetGsCrt and VBlanks to the runtime's render queue in guest order and
    // never runs more than one frame ahead of it (on_vblank waits for the previous VBlank's present).
    bool gs_thread = true;  // F7.6: on by default (IronGS); t4native.ini gs_thread = 0 or T4_GS_THREAD=0 turns it off
    bool gs_spread = true;  // T4_GS_SPREAD: the two threads on distinct physical cores (cpu_place.cpp)
    std::thread gs_worker;
    // F9.2 (experimental, off by default): VU1 microprograms on their own thread (T4_VU_THREAD=1), the runtime's VU
    // thread with patch 0016 (prompt VU ring, flushes on EE access to VU1 memory). The emulation thread posts VIF1 to
    // it; it runs VIF1/VU1/XGKICK and forwards everything to the GS thread in order. T4_GS_WAKE=1 (diagnostic): the GS
    // ring wakes the GS thread at once too.
    bool vu_thread = false, gs_wake = false;
    std::thread vu_worker;
    double last_vu_idle_ms = 0, last_vu_sync_ms = 0;
    std::uint64_t audio_hash = 0xcbf29ce484222325ull, audio_hash_frames = 0;
    // F9.3 «Compás de Acero» (experimental, all off by default = F9.2):
    //   T4_PACER=sdl (default: SDL_DelayPrecise, 1 ms sleeps then a spin) | hr (one high-resolution sleep to the due
    //   time minus an adaptive margin, then a short spin) | sleep (one high-resolution sleep, no spin)
    //   T4_POLL_LATE=1: input and window events are read after the pacer's wait, right before the frame is released
    //   T4_GS_TIMEOUT_MS: the GS thread's sleep timeout (default 4); T4_GS_SPIN_US: its spin with T4_GS_WAKE (default 20)
    //   T4_RING_STATS=1: wake-up statistics of the GS and VU rings (patch 0017)
    int pacer = 0;  // 0 sdl, 1 hr, 2 sleep
    bool vu_wake = false;  // T4_VU_WAKE=1: every VU ring post notifies the VU thread (no lost wake-ups)
    bool poll_late = false, ring_stats = false, gs_wake_events = false;  // T4_GS_WAKE=2: wake the GS on events only
    int gs_timeout_ms = 4;
    unsigned gs_spin_us = 20;
    double pacer_margin_us = 300, pacer_overshoot_max_us = 0, pacer_spin_ms_total = 0;
    std::uint64_t pacer_sleeps = 0;
    std::int64_t poll_ns = 0, poll_prev_ns = 0, poll_hist[3] = {};  // poll_hist[0]: the latest poll
    float input_latency_ms = 0;
    std::vector<float> input_latency;
    double last_cpu_ms[3] = {};  // F9.2 T4_AUDIO_HASH (diagnostic, audio off)
    std::atomic<bool> gs_stop{false};
    std::atomic<std::uint64_t> gs_resize{0};  // pending window size (w << 32 | h), applied on the GS thread
    std::uint64_t vblanks_posted = 0;
    double gs_lag_wait_ms_total = 0;
    // F7.6: release-to-present latency (on_vblank's release to the end of that VBlank's present, any thread) and the
    // pacer test T4_DELAY_TEST=<frame>:<ms>[:gs],... (a sleep at that guest frame on the emulation thread, or on the
    // GS thread with :gs; wall time only, the emulation is unchanged).
    std::vector<float> latency_ms;
    float frame_latency_ms = 0;
    std::vector<std::pair<std::uint64_t, unsigned>> emu_delays, gs_delays;
    std::size_t emu_delay_at = 0, gs_delay_at = 0;
    std::atomic<unsigned> delays_applied{0};
};

Host g;

bool env_on(const char *name, bool fallback) {
    const char *v = std::getenv(name);
    if (!v || !*v) return fallback;
    return std::strcmp(v, "0") != 0 && std::strcmp(v, "off") != 0 && std::strcmp(v, "false") != 0;
}

// ---- F6.5 configuration -------------------------------------------------------------------------------
// A plain key = value file. Default place: t4native.ini next to the executable (portable: build/ is not
// versioned and the file holds no paths); T4_CONFIG=file picks another, T4_CONFIG=none reads nothing.
// Headless runs (the reference tools) never read it, so the user's choices cannot change a certified run.
constexpr const char *kConfigTemplate =
    "# Tekken 4 Native Recomp - user configuration (T4_* environment variables override these values)\n"
    "# refresh: 60 = the game's progressive mode (480p, 60 Hz, default); 50 = its PAL 50 Hz mode, shown progressive\n"
    "refresh = 60\n"
    "# aspect: 4:3 = the game's own picture (default); 16:9 = native widescreen (Hor+, same vertical field of view)\n"
    "aspect = 4:3\n"
    "# graphics: original = the game's own resolution (x1, 640x448, lowest cost, default); hd = x2 internal resolution;\n"
    "# ultra = x3 (T4_SCALE overrides it). The picture is fitted to the window with FSR1 EASU (larger) or Lanczos-2 (smaller)\n"
    "graphics = original\n"
    "# scale: internal resolution in more steps, instead of graphics: 1 | 1.25 | 1.5 | 1.75 | 2 (recommended maximum) | 3\n"
    "# scale = 1.5\n"
    "# api: auto (Vulkan, then Direct3D 12, then Direct3D 11, by what the card has) | vulkan | d3d12 | d3d11\n"
    "api = auto\n"
    "# output: size of the shown picture, whatever the internal resolution: native (the window or screen) | 720 | 900 | 1080 |\n"
    "# 1440 | 2160. Fullscreen uses that mode of the screen when it has it\n"
    "output = native\n"
    "# upscale: how the picture is fitted to it: auto (FSR 1 EASU, Lanczos-2 when it shrinks) | lanczos |\n"
    "# ironscaler (experimental: Lanczos-2 that undoes the shift and the dither of the game's last copy) | bilinear\n"
    "upscale = auto\n"
    "# seam_weld: 1 = above x1, join the corners the game leaves 1/16 of a pixel apart (experimental), 0 = off\n"
    "seam_weld = 0\n"
    "# language: es | en | fr | de | it (the console language the game reads at start)\n"
    "language = en\n"
    "# fullscreen: 0 window, 1 fullscreen (F11 toggles while playing)\n"
    "fullscreen = 0\n"
    "# vsync: 0 = present without waiting for the monitor (mailbox), 1 = wait for it (fifo)\n"
    "vsync = 0\n"
    "# gs_thread: 1 = the GS (IronGS) on its own thread (default: faster, up to one frame more latency), 0 = off\n"
    "gs_thread = 1\n"
    "# audio: 0 off, 1 on (default)\n"
    "audio = 1\n"
    "# volume: master volume 0-100\n"
    "volume = 100\n"
    "# gamepad: auto, or part of the gamepad's name to use it for player 1\n"
    "gamepad = auto\n"
    "# Keyboard (player 1): key_<button> = SDL key name; gamepads: pad_<button> = SDL gamepad button\n"
    "# (a = bottom, b = right, x = left, y = top, leftshoulder, rightshoulder, leftstick, rightstick, back, start, dpup, ...).\n"
    "# Buttons: cross circle square triangle l1 r1 l2 r2 l3 r3 start select up down left right. Defaults:\n"
    "# key_up = Up, key_down = Down, key_left = Left, key_right = Right, key_cross = Z, key_circle = X,\n"
    "# key_square = A, key_triangle = S, key_l1 = Q, key_r1 = W, key_l2 = 1, key_r2 = 2, key_start = Return,\n"
    "# key_select = Backspace; pad_cross = a, pad_circle = b, pad_square = x, pad_triangle = y.\n";

std::string trim(std::string s) {
    const auto first = s.find_first_not_of(" \t\r\n");
    if (first == std::string::npos) return {};
    return s.substr(first, s.find_last_not_of(" \t\r\n") - first + 1);
}

// Reads the file into `values` (creating it from the template when it does not exist); false if unreadable.
bool read_config(const std::string &path, std::vector<std::pair<std::string, std::string>> &values) {
    std::FILE *f = std::fopen(path.c_str(), "r");
    if (!f) {
        if (std::FILE *w = std::fopen(path.c_str(), "w")) {
            std::fputs(kConfigTemplate, w);
            std::fclose(w);
            std::fprintf(stderr, "[host] configuration created: %s\n", path.c_str());
        }
        f = std::fopen(path.c_str(), "r");
        if (!f) return false;
    }
    char line[512];
    while (std::fgets(line, sizeof line, f)) {
        std::string s = line;
        if (const auto hash = s.find('#'); hash != std::string::npos) s.resize(hash);
        const auto eq = s.find('=');
        if (eq == std::string::npos) continue;
        values.emplace_back(trim(s.substr(0, eq)), trim(s.substr(eq + 1)));
    }
    std::fclose(f);
    return true;
}

bool flag_value(const std::string &v) { return v == "1" || v == "on" || v == "true" || v == "yes"; }

// F8: the game takes its language from the console's (GetOsdConfigParam, ConfigParam.language); the PAL disc
// holds English, French, German, Italian and Spanish text. Codes as the console's: 1 en, 2 fr, 3 es, 4 de, 5 it.
struct Language { const char *name; int code; };
constexpr Language kLanguages[] = {{"en", 1}, {"fr", 2}, {"es", 3}, {"de", 4}, {"it", 5}};

// F8: button names of the configuration (key_<name> = SDL key name, pad_<name> = SDL gamepad button name).
struct ButtonName { const char *name; std::uint16_t mask; };
constexpr ButtonName kButtonNames[] = {
    {"cross", kCross}, {"circle", kCircle}, {"square", kSquare}, {"triangle", kTriangle}, {"l1", kL1}, {"r1", kR1},
    {"l2", kL2}, {"r2", kR2}, {"l3", kL3}, {"r3", kR3}, {"start", kStart}, {"select", kSelect},
    {"up", kUp}, {"down", kDown}, {"left", kLeft}, {"right", kRight},
};

std::vector<std::pair<std::uint16_t, std::string>> g_key_names;  // key_<button> entries, resolved after SDL_Init

void resolve_key_bindings() {
    for (const auto &[mask, name] : g_key_names) {
        const SDL_Keycode key = SDL_GetKeyFromName(name.c_str());
        SDL_Scancode sc = key == SDLK_UNKNOWN ? SDL_SCANCODE_UNKNOWN : SDL_GetScancodeFromKey(key, nullptr);
        if (sc == SDL_SCANCODE_UNKNOWN) sc = SDL_GetScancodeFromName(name.c_str());
        if (sc == SDL_SCANCODE_UNKNOWN || sc == SDL_SCANCODE_ESCAPE || sc == SDL_SCANCODE_F11) {
            std::fprintf(stderr, "[host] configuration: key \"%s\" not usable; default kept\n", name.c_str());
            continue;
        }
        for (KeyBinding &b : kKeys)
            if (b.button == mask) b.key = sc;
    }
}

// key_<button> / pad_<button>: true if the key was one of them (applied or reported).
bool set_binding(const std::string &key, const std::string &value) {
    const bool keyboard = key.rfind("key_", 0) == 0, pad = key.rfind("pad_", 0) == 0;
    if (!keyboard && !pad) return false;
    std::uint16_t mask = 0;
    for (const ButtonName &b : kButtonNames)
        if (key.compare(4, std::string::npos, b.name) == 0) mask = b.mask;
    bool done = false;
    if (keyboard && mask) {
        // Resolved once SDL runs (resolve_key_bindings): a key name means the key that bears it in the user's layout.
        if (!value.empty()) g_key_names.emplace_back(mask, value), done = true;
    } else if (pad && mask) {
        const SDL_GamepadButton gb = SDL_GetGamepadButtonFromString(value.c_str());
        for (PadBinding &b : kPadButtons)
            if (gb != SDL_GAMEPAD_BUTTON_INVALID && b.mask == mask) b.button = gb, done = true;
    }
    if (!done) std::fprintf(stderr, "[host] configuration: %s = %s not understood; default kept\n", key.c_str(), value.c_str());
    return true;
}

void set_language(const std::string &value) {
    for (const Language &l : kLanguages)
        if (value == l.name) {
            ps2::g_options.osd_language = l.code;
            return;
        }
    std::fprintf(stderr, "[host] language \"%s\" unknown (es, en, fr, de, it): the previous one is kept\n", value.c_str());
}

// F11: refresh = 60 (the game's progressive mode, 480p) | 50 (the game's PAL 50 Hz mode, every frame shown whole and
// progressive by IronGS's progressive capture, IN-548: video mode pal50p).
void set_refresh(const std::string &value) {
    if (value == "50" || value == "60") g.refresh = std::atoi(value.c_str());
    else std::fprintf(stderr, "[host] refresh \"%s\" unknown (50, 60): %d kept\n", value.c_str(), g.refresh);
}

// v0.3.0: the internal scales offered. IronGS keeps fractions as quarters; x2 is the recommended maximum, x3 stays for
// v0.2.0's "ultra".
struct Scale { const char *name; std::uint32_t quarters; };
constexpr Scale kScales[] = {{"1", 4}, {"1.25", 5}, {"1.5", 6}, {"1.75", 7}, {"2", 8}, {"3", 12}};

void set_scale(const std::string &value) {
    for (const Scale &x : kScales)
        if (value == x.name) {
            g.scale = x.quarters;
            return;
        }
    std::fprintf(stderr, "[host] scale \"%s\" unknown (1, 1.25, 1.5, 1.75, 2, 3): x%g kept\n", value.c_str(), g.scale / 4.0);
}

// graphics = original (x1) | hd (x2) | ultra (x3): v0.2.0's names, what its launcher writes; `scale` after it wins.
void set_graphics(const std::string &value) {
    if (value == "original") g.scale = 4;
    else if (value == "hd") g.scale = 8;
    else if (value == "ultra") g.scale = 12;
    else std::fprintf(stderr, "[host] graphics \"%s\" unknown (original, hd, ultra): x%g kept\n", value.c_str(), g.scale / 4.0);
}

void set_api(const std::string &value) {
    if (value == "auto" || value == "vulkan" || value == "d3d12" || value == "d3d11") g.api = value;
    else std::fprintf(stderr, "[host] api \"%s\" unknown (auto, vulkan, d3d12, d3d11): %s kept\n", value.c_str(), g.api.c_str());
}

void set_output(const std::string &value) {
    if (value == "native") g.output = 0;
    else if (value == "720" || value == "900" || value == "1080" || value == "1440" || value == "2160") g.output = std::atoi(value.c_str());
    else std::fprintf(stderr, "[host] output \"%s\" unknown (native, 720, 900, 1080, 1440, 2160): %d kept\n", value.c_str(), g.output);
}

void set_upscale(const std::string &value) {
    if (value == "auto" || value == "lanczos" || value == "ironscaler" || value == "bilinear") g.upscale = value;
    else std::fprintf(stderr, "[host] upscale \"%s\" unknown (auto, lanczos, ironscaler, bilinear): %s kept\n", value.c_str(), g.upscale.c_str());
}

// A setting for IronGS, which reads the process environment (SDL_setenv only changes SDL's copy). What is there wins.
void irongs_default(const char *name, const std::string &value) {
    if (std::getenv(name)) return;
#ifdef _WIN32
    _putenv_s(name, value.c_str());
#else
    setenv(name, value.c_str(), 1);
#endif
}

// F11: aspect = 4:3 (the game's own picture, default) | 16:9 (Hor+: same vertical field of view, wider horizontal one).
void set_aspect(const std::string &value) {
    if (value == "4:3" || value == "16:9") g.wide = value == "16:9";
    else std::fprintf(stderr, "[host] aspect \"%s\" unknown (4:3, 16:9): %s kept\n", value.c_str(), g.wide ? "16:9" : "4:3");
}

// v0.3.0 F4: the temporary cheats' switches: T4_CHEATS=file | none, or ironcheats.ini beside the configuration file.
std::string cheats_file() {
    if (const char *v = std::getenv("T4_CHEATS"); v && *v) return std::strcmp(v, "none") == 0 ? std::string() : v;
    std::string config = g.config_path;
    if (const char *v = std::getenv("T4_CONFIG"); config.empty() && v && *v) config = std::strcmp(v, "none") == 0 ? "" : v;
    else if (const char *base = config.empty() ? SDL_GetBasePath() : nullptr) config = std::string(base) + "t4native.ini";
    return config.empty() ? config : (std::filesystem::path(config).parent_path() / "ironcheats.ini").string();
}

void load_config(bool &fullscreen) {
    const char *env = std::getenv("T4_CONFIG");
    if (env && std::strcmp(env, "none") == 0) return;
    if (env && *env) g.config_path = env;
    else if (const char *base = SDL_GetBasePath()) g.config_path = std::string(base) + "t4native.ini";
    else return;
    std::vector<std::pair<std::string, std::string>> values;
    if (!read_config(g.config_path, values)) {
        std::fprintf(stderr, "[host] configuration %s unreadable; defaults used\n", g.config_path.c_str());
        return;
    }
    for (const auto &[key, value] : values) {
        if (key == "video_mode") g.video_mode = value, g.video_mode_set = true;
        else if (key == "refresh") set_refresh(value);
        else if (key == "aspect") set_aspect(value);
        else if (key == "graphics") set_graphics(value);
        else if (key == "scale") set_scale(value);
        else if (key == "api") set_api(value);
        else if (key == "output") set_output(value);
        else if (key == "upscale") set_upscale(value);
        else if (key == "profile") g.profile = value;
        else if (key == "seam_weld") g.seam_weld = flag_value(value);
        else if (key == "language") set_language(value);
        else if (key == "fullscreen") fullscreen = fullscreen || flag_value(value);
        else if (key == "vsync") g.vsync = flag_value(value);
        else if (key == "gs_thread") g.gs_thread = flag_value(value);
        else if (key == "audio") g.audio = flag_value(value);
        else if (key == "volume") g.volume = std::atoi(value.c_str());
        else if (key == "gamepad") g.gamepad = value == "auto" ? std::string() : value;
        else if (set_binding(key, value)) {}
        else std::fprintf(stderr, "[host] configuration: unknown key \"%s\" ignored\n", key.c_str());
    }
}

// ---- F6.1/F8 video mode -----------------------------------------------------------------------------------
// Tekken 4 (PAL) asks for the video mode at every boot, before any memory card access. Its selector is a
// static object at 0x003716A0 run by a state table at 0x00310AF8 (boot phase 2 starts it). State 3 waits
// for the player on the mode page (cursor items PAL 50 Hz, PAL 60 Hz, Progressive); picking an item sets
// state 9 with the choice in byte +2 (0 PAL60, 1 PAL50, 2 480p) and the next state in byte +1. State 9 hides
// the page and calls the game's own setter (0x001EDA58 / 0x001EDA90 / 0x001EDAC0: display request 1|2 / 4 / 6,
// whence SetGsCrt 1/0x2/1, 1/0x3/1, 0/0x50/1), waits 40 frames, and the 60 Hz modes then ask "Start game?"
// (state 4/5) whose Yes leads to state 8: the game stores the choice and ends the selector.
// F8: the port no longer presses buttons. On the first VBlank (an EE-timeline event, deterministic) at which
// the selector waits in state 3 on its mode page, it gives the selector the answer a player gives (choice,
// next state 8 = the confirmed end), and everything after that, display setting included, is the game's own
// code. Nothing is done if the selector or its state table is not the one described (another build).
struct VideoMode { const char *name; int choice; std::uint32_t crt_mode; };
// F11: pal50p is the game's PAL50 mode (same choice, same SetGsCrt) shown through IronGS's progressive capture.
constexpr VideoMode kModes[] = {{"progressive", 2, 0x50}, {"pal50p", 1, 0x03}, {"pal60", 0, 0x02}, {"pal50", 1, 0x03}};
constexpr std::uint32_t kSelector = 0x003716A0, kSelectorStates = 0x00310AF8;

void plan_video_mode() {
    if (g.video_mode == "selector") return;
    const VideoMode *mode = nullptr;
    for (const VideoMode &m : kModes)
        if (g.video_mode == m.name) mode = &m;
    if (!mode) {
        std::fprintf(stderr, "[host] video_mode \"%s\" unknown (progressive, pal50p, pal60, pal50, selector): the game's selector is shown\n",
                     g.video_mode.c_str());
        return;
    }
    // Scripted presses (lab scripts that answer the selector themselves) leave it alone unless T4_VIDEO_MODE asks.
    const bool scripted = !ps2::g_options.presses.empty() || !ps2::g_options.axis_presses.empty();
    if ((scripted && !g.video_mode_env) || g.headless || !g.input_test.empty()) {
        std::fprintf(stderr, "[host] video mode left to the script/snapshot (scripted presses, headless run or loaded state)\n");
        return;
    }
    g.auto_choice = mode->choice;
    g.auto_crt_mode = mode->crt_mode;
    g.auto_check_frame = UINT64_MAX;  // set when the choice is given
}

// Runs at every VBlank until the choice is given or the selector is gone (a player answered it first).
void choose_video_mode() {
    if (g.auto_choice < 0) return;
    const std::uint64_t frame = ps2::frame_count();
    // The selector's states 3, 8 and 9 must be the handlers described above (this build of the game).
    const bool known = ps2::ld32(kSelectorStates + 3 * 4) == 0x001EDCF8u && ps2::ld32(kSelectorStates + 8 * 4) == 0x001EDF40u &&
                       ps2::ld32(kSelectorStates + 9 * 4) == 0x001EDB08u;
    if (!known) {
        std::fprintf(stderr, "[host] WARNING: video mode selector not recognised (another build?): the game's selector is yours\n");
        g.auto_choice = -1;
        g.auto_crt_mode = 0;
        return;
    }
    const std::uint8_t state = ps2::ld8(kSelector);
    const std::uint32_t page = ps2::ld32(kSelector + 8);  // the selector's menu: shown page (4 = video modes)
    if (state != 3 || page != 4) {
        if (frame > 1200) {  // 20+ s without the selector waiting: give up, never act late
            std::fprintf(stderr, "[host] WARNING: the video mode selector never waited for a choice: it is yours\n");
            g.auto_choice = -1;
            g.auto_crt_mode = 0;
        }
        return;
    }
    ps2::st8(kSelector + 2, static_cast<std::uint8_t>(g.auto_choice));
    ps2::st8(kSelector + 1, 8);
    ps2::st8(kSelector, 9);
    std::fprintf(stderr, "[host] video mode %s chosen in the game's selector at frame %llu\n", g.video_mode.c_str(),
                 static_cast<unsigned long long>(frame));
    g.auto_choice = -1;
    g.auto_check_frame = frame + 90;
}

void check_video_mode() {
    choose_video_mode();
    if (!g.auto_crt_mode || ps2::frame_count() < g.auto_check_frame) return;
    const std::uint32_t mode = g.auto_crt_mode;
    g.auto_crt_mode = 0;
    if (!g.observer) return;
    const t4::IronGsTimes t = g.observer->times();
    if (t.crt_mode == mode)
        std::fprintf(stderr, "[host] video mode confirmed: SetGsCrt interlace %u mode 0x%X field %u\n", t.crt_interlace, t.crt_mode, t.crt_field);
    else
        std::fprintf(stderr, "[host] WARNING: the selection did not reach SetGsCrt mode 0x%X (last 0x%X): the game's own selector is yours\n",
                     mode, t.crt_mode);
}

std::uint8_t axis_value(SDL_Gamepad *pad, SDL_GamepadAxis a) {
    const int v = SDL_GetGamepadAxis(pad, a);
    return static_cast<std::uint8_t>(std::clamp((v + 32768) >> 8, 0, 255));
}

void open_pad(SDL_JoystickID id) {
    for (SDL_Gamepad *pad : g.pads)
        if (pad && SDL_GetGamepadID(pad) == id) return;
    // F6.5: a gamepad whose name contains the configured text takes port 1 (the one in it moves to port 2).
    const char *name = SDL_GetGamepadNameForID(id);
    const bool preferred = !g.gamepad.empty() && name && SDL_strcasestr(name, g.gamepad.c_str()) != nullptr;
    if (preferred && g.pads[0] && !g.pads[1]) std::swap(g.pads[0], g.pads[1]);
    for (SDL_Gamepad *&slot : g.pads)
        if (!slot) {
            slot = SDL_OpenGamepad(id);
            if (slot) std::fprintf(stderr, "[host] gamepad \"%s\" on port %d\n", SDL_GetGamepadName(slot), static_cast<int>(&slot - g.pads) + 1);
            return;
        }
}

void close_pad(SDL_JoystickID id) {
    for (SDL_Gamepad *&slot : g.pads)
        if (slot && SDL_GetGamepadID(slot) == id) {
            SDL_CloseGamepad(slot);
            slot = nullptr;
        }
}

void poll_port(int port) {
    SDL_Gamepad *pad = g.pads[port];
    if (port > 0 && g.plugged[port] != (pad != nullptr)) {
        g.plugged[port] = pad != nullptr;
        ps2::set_pad_connected(port, g.plugged[port]);
        std::fprintf(stderr, "[host] port %d %s\n", port + 1, g.plugged[port] ? "connected" : "disconnected");
    }
    std::uint16_t pressed = 0;
    std::uint8_t l2 = 0xFF, r2 = 0xFF, lx = 0x80, ly = 0x80, rx = 0x80, ry = 0x80;
    bool virtual_keys[SDL_SCANCODE_COUNT] = {};
    if (port == 0 && !g.input_test.empty()) {
        // Self-test of the live path: the presses become held keys of the keyboard map below.
        const std::uint64_t f = ps2::frame_count();
        for (const ps2::Press &p : g.input_test)
            if (f >= p.frame && f < p.frame + p.frames)
                for (const KeyBinding &b : kKeys)
                    if (p.buttons & b.button) virtual_keys[b.key] = true;
    }
    const bool live_keys = port == 0 && g.window && (SDL_GetWindowFlags(g.window) & SDL_WINDOW_INPUT_FOCUS);
    if (port == 0 && (live_keys || !g.input_test.empty())) {
        const bool *keys = g.input_test.empty() ? SDL_GetKeyboardState(nullptr) : virtual_keys;
        for (const KeyBinding &b : kKeys)
            if (keys[b.key]) pressed |= b.button;
        if (keys[SDL_SCANCODE_J]) lx = 0x00;
        if (keys[SDL_SCANCODE_L]) lx = 0xFF;
        if (keys[SDL_SCANCODE_I]) ly = 0x00;
        if (keys[SDL_SCANCODE_K]) ly = 0xFF;
    }
    if (pad) {
        for (const PadBinding &b : kPadButtons)
            if (SDL_GetGamepadButton(pad, b.button)) pressed |= b.mask;
        const auto trigger = [&](SDL_GamepadAxis a, std::uint16_t bit, std::uint8_t &pressure) {
            const int v = SDL_GetGamepadAxis(pad, a);
            if (v <= 2000 || (pressed & bit)) return;
            pressed |= bit;
            pressure = static_cast<std::uint8_t>(std::max(1, v * 255 / 32767));
        };
        trigger(SDL_GAMEPAD_AXIS_LEFT_TRIGGER, kL2, l2);
        trigger(SDL_GAMEPAD_AXIS_RIGHT_TRIGGER, kR2, r2);
        if (lx == 0x80) lx = axis_value(pad, SDL_GAMEPAD_AXIS_LEFTX);
        if (ly == 0x80) ly = axis_value(pad, SDL_GAMEPAD_AXIS_LEFTY);
        rx = axis_value(pad, SDL_GAMEPAD_AXIS_RIGHTX);
        ry = axis_value(pad, SDL_GAMEPAD_AXIS_RIGHTY);
    }
    static std::uint64_t last[2] = {~0ull, ~0ull};
    const std::uint64_t state = pressed | (static_cast<std::uint64_t>(rx) << 16) | (static_cast<std::uint64_t>(ry) << 24) |
                                (static_cast<std::uint64_t>(lx) << 32) | (static_cast<std::uint64_t>(ly) << 40) |
                                (static_cast<std::uint64_t>(l2) << 48) | (static_cast<std::uint64_t>(r2) << 56);
    if (state == last[port]) return;
    last[port] = state;
    ps2::set_pad_pressure(8, l2, port);
    ps2::set_pad_pressure(9, r2, port);
    ps2::set_pad_buttons(pressed, port);
    ps2::set_pad_axis(0, rx, port);
    ps2::set_pad_axis(1, ry, port);
    ps2::set_pad_axis(2, lx, port);
    ps2::set_pad_axis(3, ly, port);
}

// v0.3.0: fullscreen at `output` uses that mode of the screen; without `output`, or on a screen without it, the desktop's own
// size without borders (the picture then fills the screen). Of several rates, a multiple of the game's shows every picture
// for the same time.
void choose_screen_mode() {
    const SDL_DisplayID display = SDL_GetDisplayForWindow(g.window);
    const SDL_DisplayMode *desktop = SDL_GetDesktopDisplayMode(display), *best = nullptr;
    int count = 0;
    SDL_DisplayMode **modes = g.output && desktop && desktop->h != g.output ? SDL_GetFullscreenDisplayModes(display, &count) : nullptr;
    const auto steady = [](const SDL_DisplayMode *m) {
        const float times = m->refresh_rate / static_cast<float>(g.refresh);
        return times > 0.99f && SDL_fabsf(times - SDL_roundf(times)) < 0.004f;
    };
    for (int i = 0; modes && i < count; ++i) {
        const SDL_DisplayMode *m = modes[i];
        if (m->h != g.output || m->w != g.output * 16 / 9) continue;
        if (!best || (steady(m) && !steady(best)) || (steady(m) == steady(best) && m->refresh_rate > best->refresh_rate)) best = m;
    }
    if (g.output && desktop && desktop->h != g.output && !best)
        std::fprintf(stderr, "[host] this screen has no %dx%d mode: its own size is used\n", g.output * 16 / 9, g.output);
    SDL_SetWindowFullscreenMode(g.window, best);  // null: the desktop as it is
    if (best) std::fprintf(stderr, "[host] screen mode %dx%d at %.2f Hz\n", best->w, best->h, static_cast<double>(best->refresh_rate));
    SDL_free(modes);
}

void toggle_fullscreen() {
    const bool full = SDL_GetWindowFlags(g.window) & SDL_WINDOW_FULLSCREEN;
    if (!full) choose_screen_mode();
    SDL_SetWindowFullscreen(g.window, !full);
    if (full) SDL_ShowCursor(); else SDL_HideCursor();
}

void poll_events() {
    SDL_Event e;
    while (SDL_PollEvent(&e)) {
        switch (e.type) {
        case SDL_EVENT_QUIT: ps2::halt("window closed"); break;
        case SDL_EVENT_KEY_DOWN:
            if (e.key.repeat) break;
            if (e.key.scancode == SDL_SCANCODE_F11) toggle_fullscreen();
            if (e.key.scancode == SDL_SCANCODE_ESCAPE) ps2::halt("window closed");
            break;
        case SDL_EVENT_GAMEPAD_ADDED: open_pad(e.gdevice.which); break;
        case SDL_EVENT_GAMEPAD_REMOVED: close_pad(e.gdevice.which); break;
        case SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED:
            if (g.gs_thread)  // IronGS belongs to the GS thread
                g.gs_resize.store((static_cast<std::uint64_t>(static_cast<std::uint32_t>(e.window.data1)) << 32) |
                                  static_cast<std::uint32_t>(e.window.data2));
            else if (g.gs && g.gs->has_window())
                g.gs->resize_window(static_cast<std::uint32_t>(e.window.data1), static_cast<std::uint32_t>(e.window.data2));
            break;
        default: break;
        }
    }
    // Scripted presses own the pad until the last one is over (deterministic runs); live input after.
    if (g.input && ps2::frame_count() > g.last_scripted) {
        poll_port(0);
        poll_port(1);
    }
}

void present_software() {
    std::uint32_t w = 0, h = 0;
    if (!ps2::display_frame(g.pixels, w, h) || !w || !h) return;
    if (!g.texture || w != g.tex_w || h != g.tex_h) {
        if (g.texture) SDL_DestroyTexture(g.texture);
        g.texture = SDL_CreateTexture(g.sdl_renderer, SDL_PIXELFORMAT_XBGR8888, SDL_TEXTUREACCESS_STREAMING, static_cast<int>(w), static_cast<int>(h));
        g.tex_w = w, g.tex_h = h;
    }
    SDL_UpdateTexture(g.texture, nullptr, g.pixels.data(), static_cast<int>(w * 4));
    SDL_SetRenderDrawColor(g.sdl_renderer, 0, 0, 0, 255);
    SDL_RenderClear(g.sdl_renderer);
    int ww = 0, wh = 0;
    SDL_GetCurrentRenderOutputSize(g.sdl_renderer, &ww, &wh);
    // 4:3 picture, centred
    const float sw = static_cast<float>(ww), sh = static_cast<float>(wh);
    const float fw = std::min(sw, sh * 4.0f / 3.0f), fh = fw * 3.0f / 4.0f;
    const SDL_FRect dst{(sw - fw) / 2, (sh - fh) / 2, fw, fh};
    SDL_RenderTexture(g.sdl_renderer, g.texture, nullptr, &dst);
    SDL_RenderPresent(g.sdl_renderer);
}

// F9.3: the pacer's wait up to g.due. sdl: SDL_DelayPrecise (as F6-F9.2). hr: one high-resolution sleep (SDL_DelayNS,
// a high-resolution waitable timer on Windows) to the due time minus a margin, then a spin with pause; the margin
// follows the largest recent overshoot of that sleep (decaying), between 50 us and 1.5 ms. sleep: the sleep alone.
void pace_wait(Clock::time_point now) {
    const auto left = std::chrono::duration_cast<std::chrono::nanoseconds>(g.due - now).count();
    if (g.pacer == 0) {
        SDL_DelayPrecise(static_cast<Uint64>(left));
        return;
    }
    const long long margin = g.pacer == 2 ? 0 : static_cast<long long>(g.pacer_margin_us * 1000.0);
    if (left > margin) {
        const auto target = g.due - std::chrono::nanoseconds(margin);
        SDL_DelayNS(static_cast<Uint64>(left - margin));
        ++g.pacer_sleeps;
        const double over_us = std::chrono::duration<double, std::micro>(Clock::now() - target).count();
        g.pacer_overshoot_max_us = std::max(g.pacer_overshoot_max_us, over_us);
        if (g.pacer == 1) g.pacer_margin_us = std::clamp(std::max(g.pacer_margin_us * 0.98, over_us + 50.0), 50.0, 1500.0);
    }
    if (g.pacer == 1) {
        const auto spin_from = Clock::now();
        while (Clock::now() < g.due) SDL_CPUPauseInstruction();
        g.pacer_spin_ms_total += std::chrono::duration<double, std::milli>(Clock::now() - spin_from).count();
    }
}

void poll_input() {
    const auto t0 = Clock::now();
    if (!g.headless) poll_events();
    else if (!g.input_test.empty() && ps2::frame_count() > g.last_scripted) poll_port(0);
    if (g.headless && !g.pad2_test.empty()) {
        if (!g.plugged[1]) ps2::set_pad_connected(1, g.plugged[1] = true);
        const std::uint64_t f = ps2::frame_count();
        std::uint16_t pressed = 0;
        for (const ps2::Press &p : g.pad2_test)
            if (f >= p.frame && f < p.frame + p.frames) pressed |= p.buttons;
        ps2::set_pad_buttons(pressed, 1);
    }
    g.poll_prev_ns = g.poll_ns;
    g.poll_ns = std::chrono::duration_cast<std::chrono::nanoseconds>(Clock::now().time_since_epoch()).count();
    g.poll_hist[2] = g.poll_hist[1], g.poll_hist[1] = g.poll_hist[0], g.poll_hist[0] = g.poll_ns;
    g.poll_ms_total += std::chrono::duration<double, std::milli>(Clock::now() - t0).count();
}

// F11 16:9 (v0.1.0): each picture drawn with the widened stage projection is shown at 16:9, every other one (menus,
// videos, character select, logos: drawn for 4:3) at 4:3 with bars, so nothing is squeezed or stretched. Decided per
// picture on the observer's thread right before it is presented (t4::wide_picture), so the aspect changes with the
// picture itself, never a frame early or late; screen changes go through black pictures in the game.
void apply_wide_aspect(std::uint64_t frame) {
    static int shown = -1;
    if (g.wide_log > 1) {  // diagnostics: GS packets of the frame just emulated and the decision, every VBlank
        static std::uint64_t gif_calls = 0;
        const std::uint64_t now = g.observer->times().gif_calls;
        std::fprintf(stderr, "[wide] vblank %llu gif %llu wide %d\n", static_cast<unsigned long long>(frame),
                     static_cast<unsigned long long>(now - gif_calls), t4::wide_picture(frame) ? 1 : 0);
        gif_calls = now;
    }
    const int wide = t4::wide_picture(frame) ? 1 : 0;
    if (wide == shown) return;
    shown = wide;
    g.gs->set_display_aspect(true, wide ? 16u * 1000000u / 9u : 4u * 1000000u / 3u);
    g.wide_switches++;
    if (g.wide_log)
        std::fprintf(stderr, "[wide] picture %llu: %s\n", static_cast<unsigned long long>(frame), wide ? "16:9" : "4:3");
}

// Called by the runtime once per guest VBlank (before the GS VBlank, so the present that follows in
// the observer happens after the pacing wait).
void on_vblank() {
    // F6.1: decided at the first VBlank, when a loaded snapshot (frame far from 0) can be told from a boot.
    static bool planned = false;
    if (!planned) {
        planned = true;
        if (ps2::frame_count() < 50) plan_video_mode();
        else if (!g.headless && g.video_mode != "selector")
            std::fprintf(stderr, "[host] video mode left to the snapshot (state loaded at frame %llu)\n",
                         static_cast<unsigned long long>(ps2::frame_count()));
        for (const ps2::Press &p : ps2::g_options.presses) g.last_scripted = std::max<std::uint64_t>(g.last_scripted, p.frame + p.frames);
    }
    check_video_mode();
    if (!g.poll_late) poll_input();
    const auto t1 = Clock::now();
    if (g.backend == Backend::software && g.sdl_renderer) {
        present_software();
        g.soft_present_ms_total += std::chrono::duration<double, std::milli>(Clock::now() - t1).count();
    }
    if (g.gs_thread) {
        // F7.5: at most one frame in flight on the GS thread: the VBlanks posted before this one must be presented.
        const auto lag = Clock::now();
        g.observer->wait_vblanks(g.vblanks_posted);
        g.frame_lag_ms = std::chrono::duration<double, std::milli>(Clock::now() - lag).count();
        g.gs_lag_wait_ms_total += g.frame_lag_ms;
        ++g.vblanks_posted;
    }
    if (g.timing && g.observer) {  // F7.6: the previous VBlank is presented by now (same thread, or waited for above)
        const std::int64_t done = g.observer->last_done_ns();
        const std::int64_t released = std::chrono::duration_cast<std::chrono::nanoseconds>(g.last.time_since_epoch()).count();
        g.frame_latency_ms = done > released ? static_cast<float>(done - released) / 1e6f : 0.0f;
        if (done > released) g.latency_ms.push_back(g.frame_latency_ms);
        // F9.3: from the input read for the frame just presented to its presentation. That frame was emulated after the
        // previous VBlank's pacer wait, with the input read at that VBlank: before its wait (two polls back, this
        // VBlank's poll included) or, with T4_POLL_LATE, after it (one poll back, this VBlank's late poll not done yet).
        const std::int64_t polled = g.poll_late ? g.poll_hist[1] : g.poll_hist[2];
        g.input_latency_ms = polled && done > polled ? static_cast<float>(done - polled) / 1e6f : 0.0f;
        if (g.input_latency_ms > 0) g.input_latency.push_back(g.input_latency_ms);
    }
    for (; g.emu_delay_at < g.emu_delays.size() && ps2::frame_count() >= g.emu_delays[g.emu_delay_at].first; ++g.emu_delay_at) {
        SDL_DelayPrecise(static_cast<Uint64>(g.emu_delays[g.emu_delay_at].second) * 1000000u);  // F7.6 pacer test
        ++g.delays_applied;
    }
    const auto before_wait = Clock::now();
    if (g.timing) g.work_ms.push_back(std::chrono::duration<float, std::milli>(before_wait - g.last).count());
    if (g.pace) {
        // F6.3: one guest frame per period of the guest's own mode (20 ms PAL50, 16.667 ms at 60 Hz), on the monotonic
        // clock, never the monitor's or the audio's. A frame is released at its due time; a late frame is released at
        // once, and the next is due one period (minus 0.5 ms of wake-up slack) after that release: the time lost is
        // dropped, never caught up with a burst above the guest rate.
        const auto period = std::chrono::nanoseconds(ps2::g_options.pal ? 20000000 : 16666667);
        const auto slack = std::chrono::microseconds(500);
        if (!g.timing) g.due = before_wait + period;
        else g.due = std::max(g.due + period, g.release + period - slack);
        g.ideal_ns += period.count();
        const auto now = Clock::now();
        if (g.due > now) pace_wait(now);
        else if (now - g.due > slack) {
            ++g.late_frames;
            g.lost_ms += std::chrono::duration<double, std::milli>(now - g.due).count();
        }
        if (g.poll_late) poll_input();  // F9.3: the input of the frame about to be released, read as late as possible
        g.release = Clock::now();
        if (!g.paced) g.first_release = g.release, g.ideal_ns = 0;
        g.paced = true;
    }
    if (g.poll_late && !g.pace) poll_input();
    // Guest rate: EE cycles per VBlank of the current mode (the runtime's model, F6.1), restarted at each SetGsCrt.
    if (g.observer && g.observer->times().crt_calls != g.rate_crt_calls) {
        g.rate_crt_calls = g.observer->times().crt_calls;
        g.rate_frame0 = ps2::frame_count(), g.rate_cycle0 = ps2::now();
    }
    const auto end = Clock::now();
    g.wait_ms_total += std::chrono::duration<double, std::milli>(end - before_wait).count();
    if (g.timing) g.frame_ms.push_back(std::chrono::duration<float, std::milli>(end - g.last).count());
    if (g.timing && g.frame_csv) {
        double gs_ms = 0, gs_wait_us = g.last_gs_wait_us, gpu_us = g.last_gpu_us;
        if (g.observer) {
            const t4::IronGsTimes t = g.observer->times();
            gs_ms = (t.gif_us + t.privileged_us + t.vblank_us + t.present_us + t.readback_us) / 1000;
            gs_wait_us = t.present_wait_us, gpu_us = t.gpu_busy_us;
        }
        const std::uint64_t gs_idle = g.gs_idle_ns.load(std::memory_order_relaxed);
        const std::uint64_t vu1 = ps2::vu1_interpreted_calls();
        double sub[4];  // F6.6: IOP (with SPU2), SPU2, VU0 and VU1 microprograms, this frame
        for (int i = 0; i < 4; ++i) {
            const double total = ps2::subsystem_ms(static_cast<ps2::Subsystem>(i));
            sub[i] = total - g.last_subsystem_ms[i];
            g.last_subsystem_ms[i] = total;
        }
        const std::uint64_t vu1c = ps2::vu::compiled_calls();  // F7.1: calls that ran an AOT program
        std::fprintf(g.frame_csv, "%llu,%.3f,%.3f,%.3f,%llu,%.3f,%.3f,%.3f,%.3f,%llu,%.3f,%.3f,%.3f,%.3f,%.3f", static_cast<unsigned long long>(ps2::frame_count()), g.frame_ms.back(),
                     g.work_ms.back(), gs_ms - g.last_gs_ms, static_cast<unsigned long long>(vu1 - g.last_vu1_calls), sub[0], sub[1], sub[2], sub[3],
                     static_cast<unsigned long long>(vu1c - g.last_vu1_compiled), g.frame_latency_ms, g.frame_lag_ms,
                     (gs_wait_us - g.last_gs_wait_us) / 1000, (gpu_us - g.last_gpu_us) / 1000,
                     static_cast<double>(gs_idle - g.last_gs_idle_ns) / 1e6);
        {  // F9.3: CPU actually used this frame by the emulation, GS and VU threads; input-to-present latency
            double c[3];
            for (int i = 0; i < 3; ++i) {
                const double v = t4::thread_cpu_ms(i);
                c[i] = v - g.last_cpu_ms[i];
                g.last_cpu_ms[i] = v;
            }
            std::fprintf(g.frame_csv, ",%.3f,%.3f,%.3f,%.3f", c[0], c[1], c[2], g.input_latency_ms);
        }
        if (g.vu_thread) {  // F9.2: VU thread idle and EE fence time this frame
            const double vi = ps2::vu_thread_idle_ms(), vs = ps2::vu_thread_stats().sync_ms;
            std::fprintf(g.frame_csv, ",%.3f,%.3f", vi - g.last_vu_idle_ms, vs - g.last_vu_sync_ms);
            g.last_vu_idle_ms = vi, g.last_vu_sync_ms = vs;
        }
        std::fputc('\n', g.frame_csv);
        g.last_gs_idle_ns = gs_idle;
        g.last_gs_wait_us = gs_wait_us, g.last_gpu_us = gpu_us;
        g.last_gs_ms = gs_ms;
        g.last_vu1_calls = vu1;
        g.last_vu1_compiled = vu1c;
    }
    g.last = end;
    g.timing = true;
}

double percentile(std::vector<float> v, double p) {
    if (v.empty()) return 0;
    std::sort(v.begin(), v.end());
    return v[std::min(v.size() - 1, static_cast<std::size_t>(p * static_cast<double>(v.size() - 1) + 0.5))];
}

void write_stats(int result) {
    const double wall = std::chrono::duration<double>(Clock::now() - g.start).count();
    const std::uint64_t frames = ps2::frame_count();
    std::string j = "{\n";
    auto num = [&](const char *k, double v, bool last = false) {
        char b[160];
        std::snprintf(b, sizeof b, "  \"%s\": %.6g%s\n", k, v, last ? "" : ",");
        j += b;
    };
    auto str = [&](const char *k, const std::string &v) { j += "  \"" + std::string(k) + "\": \"" + v + "\",\n"; };
    str("backend", g.backend == Backend::irongs ? "irongs" : g.backend == Backend::both ? "both" : "software");
    str("mode", g.headless ? "headless" : g.fullscreen ? "fullscreen" : "windowed");
    num("exit", result);
    num("frames", static_cast<double>(frames));
    num("wall_s", wall);
    num("fps_wall", wall > 0 ? frames / wall : 0);
    num("frame_ms_p50", percentile(g.frame_ms, 0.50));
    num("frame_ms_p95", percentile(g.frame_ms, 0.95));
    num("frame_ms_p99", percentile(g.frame_ms, 0.99));
    num("frame_ms_max", percentile(g.frame_ms, 1.0));
    num("work_ms_p50", percentile(g.work_ms, 0.50));
    num("work_ms_p95", percentile(g.work_ms, 0.95));
    num("work_ms_p99", percentile(g.work_ms, 0.99));
    num("work_ms_p999", percentile(g.work_ms, 0.999));
    num("work_ms_max", percentile(g.work_ms, 1.0));
    num("frame_ms_p999", percentile(g.frame_ms, 0.999));
    if (!g.latency_ms.empty()) {  // F7.6
        num("latency_ms_p50", percentile(g.latency_ms, 0.50));
        num("latency_ms_p99", percentile(g.latency_ms, 0.99));
        num("latency_ms_max", percentile(g.latency_ms, 1.0));
    }
    num("delays_applied", g.delays_applied.load());
    num("pace_wait_ms_total", g.wait_ms_total);
    num("pacer_mode", g.pacer);  // F9.3
    num("profile_compas", g.compas ? 1 : 0);  // v0.1.0
    num("physical_cores", g.physical_cores);
    num("poll_late", g.poll_late ? 1 : 0);
    num("pacer_sleeps", static_cast<double>(g.pacer_sleeps));
    num("pacer_spin_ms_total", g.pacer_spin_ms_total);
    num("pacer_margin_us_end", g.pacer_margin_us);
    num("pacer_overshoot_max_us", g.pacer_overshoot_max_us);
    num("gs_timeout_ms", g.gs_timeout_ms);
    num("gs_wake_events", g.gs_wake_events ? 1 : 0);
    num("vu_wake", g.vu_wake ? 1 : 0);
    {  // F11
        const t4::WideCounters &w = t4::wide_counters();
        num("aspect_wide", g.wide ? 1 : 0);
        num("refresh_setting", g.refresh);
        num("internal_scale", g.scale / 4.0);
        str("isa", t4::isa_name());
        num("wide_projection_builds", static_cast<double>(w.projections));
        num("wide_culling_builds", static_cast<double>(w.culling));
        num("wide_widened_builds", static_cast<double>(w.widened));
        num("wide_render_planes", static_cast<double>(w.render_planes));
        num("wide_render_planes_widened", static_cast<double>(w.render_planes_widened));
        num("wide_model_tests_widened", static_cast<double>(w.model_tests_widened));
        num("wide_hud_vertices", static_cast<double>(w.hud_vertices));
        num("wide_hud_glyphs", static_cast<double>(w.hud_glyphs));
        num("wide_hud_edge_vertices", static_cast<double>(w.hud_edge_vertices));
        num("wide_hud_anchored_glyphs", static_cast<double>(w.hud_anchored_glyphs));
        num("wide_hud_layout_vertices", static_cast<double>(w.hud_layout_vertices));
        num("wide_hud_icons", static_cast<double>(w.hud_icons));
        num("wide_hud_polygon_vertices", static_cast<double>(w.hud_polygon_vertices));
        num("wide_people_tests_widened", static_cast<double>(w.people_tests_widened));
        num("wide_people_extra_drawn", static_cast<double>(w.people_extra_drawn));
        num("wide_people_extra_effects", static_cast<double>(w.people_extra_effects));
        num("wide_people_slots_given", static_cast<double>(w.people_slots_given));
        num("wide_people_held", static_cast<double>(w.people_held));
        num("wide_people_poses_kept_apart", static_cast<double>(w.people_poses_kept_apart));
        num("wide_people_copy_runs", static_cast<double>(w.people_copy_runs));
        num("wide_people_over_quota", static_cast<double>(w.people_over_quota));
        num("wide_frozen_frames", static_cast<double>(w.frozen_frames));
        num("wide_aspect_switches", static_cast<double>(g.wide_switches));
    }
    if (!g.input_latency.empty()) {
        num("input_latency_ms_p50", percentile(g.input_latency, 0.50));
        num("input_latency_ms_p99", percentile(g.input_latency, 0.99));
    }
    for (int i = 0; i < 3; ++i) num(i == 0 ? "cpu_emulation_ms_total" : i == 1 ? "cpu_gs_ms_total" : "cpu_vu_ms_total", t4::thread_cpu_ms(i));
    if (g.ring_stats) {
        for (int v = 0; v < 2; ++v) {
            const ps2::RingWakeStats w = ps2::ring_wake_stats(v == 1);
            const std::string k = v ? "ring_vu_" : "ring_gs_";
            num((k + "waits").c_str(), static_cast<double>(w.waits));
            num((k + "sleeps_with_work").c_str(), static_cast<double>(w.sleeps_with_work));
            num((k + "sleeps_empty").c_str(), static_cast<double>(w.sleeps_empty));
            num((k + "spin_returns").c_str(), static_cast<double>(w.spin_returns));
            num((k + "aged").c_str(), static_cast<double>(w.aged));
            num((k + "age_mean_ms").c_str(), w.age_mean_ms);
            num((k + "age_max_ms").c_str(), w.age_max_ms);
            num((k + "age_over_1ms").c_str(), static_cast<double>(w.age_over_1ms));
            num((k + "age_over_2ms").c_str(), static_cast<double>(w.age_over_2ms));
            num((k + "age_over_4ms").c_str(), static_cast<double>(w.age_over_4ms));
        }
    }
    num("poll_ms_total", g.poll_ms_total);
    num("software_present_ms_total", g.soft_present_ms_total);
    if (g.paced) {  // F6.3
        const double paced_s = std::chrono::duration<double>(g.release - g.first_release).count();
        num("pace_frames_late", static_cast<double>(g.late_frames));
        num("pace_lost_ms_total", g.lost_ms);
        num("pace_drift_ms", paced_s * 1000.0 - static_cast<double>(g.ideal_ns) / 1e6);
        num("pace_seconds", paced_s);
    }
    {
        const std::uint64_t frames_now = ps2::frame_count(), cycles_now = ps2::now();
        if (frames_now > g.rate_frame0 && cycles_now > g.rate_cycle0) {
            num("guest_hz_current_mode", static_cast<double>(ps2::kEeClock) * static_cast<double>(frames_now - g.rate_frame0) /
                                             static_cast<double>(cycles_now - g.rate_cycle0));
            num("guest_hz_frames", static_cast<double>(frames_now - g.rate_frame0));
        }
        if (g.observer) num("guest_crt_mode", static_cast<double>(g.observer->times().crt_mode));
    }
    num("audio_queue_bytes_max", static_cast<double>(g.audio_queue_max));
    num("audio_queue_bytes_mean", g.audio_queue_samples ? static_cast<double>(g.audio_queue_sum) / static_cast<double>(g.audio_queue_samples) : 0);
    num("audio_frames", static_cast<double>(g.audio_frames));
    num("audio_frames_dropped", static_cast<double>(g.audio_drops));
    num("audio_underruns", static_cast<double>(g.audio_underruns));
    {
        std::string list;
        for (const std::uint64_t f : g.audio_underrun_frames) list += (list.empty() ? "" : ", ") + std::to_string(f);
        j += "  \"audio_underrun_frames\": [" + list + "],\n";
    }
    num("audio_drc", g.audio_drc ? 1 : 0);
    if (g.audio_ratio_n) {  // F7.8: playback speed chosen by the rate control
        num("audio_ratio_min", g.audio_ratio_min);
        num("audio_ratio_max", g.audio_ratio_max);
        num("audio_ratio_mean", g.audio_ratio_sum / static_cast<double>(g.audio_ratio_n));
    }
    num("vu1_interpreted_calls", static_cast<double>(ps2::vu1_interpreted_calls()));
    // F7.1: AOT VU1 programs (T4_VU1_AOT) and the differential checks against the interpreter (PS2_VU_CHECK)
    num("vu1_compiled_calls", static_cast<double>(ps2::vu::compiled_calls()));
    {
        const ps2::vu::CheckCounts c = ps2::vu::check_counts();
        num("vu1_check_calls", static_cast<double>(c.checked));
        num("vu1_check_mismatches", static_cast<double>(c.mismatches));
        num("vu1_check_escapes", static_cast<double>(c.escapes));
        num("vu1_check_xgkicks", static_cast<double>(c.kicks));
        num("vu1_check_chained", static_cast<double>(c.chained));
    }
    // F6.6: inclusive wall times on the emulation thread (t4native runs no VU thread): the IOP includes the SPU2;
    // VU0/VU1 are the microprograms (VU0 macro instructions are inline in the EE code and stay in the EE's share).
    num("time_iop_ms_total", ps2::subsystem_ms(ps2::Subsystem::iop));
    num("time_spu2_ms_total", ps2::subsystem_ms(ps2::Subsystem::spu2));
    num("time_vu0_micro_ms_total", ps2::subsystem_ms(ps2::Subsystem::vu0_micro));
    num("time_vu1_micro_ms_total", ps2::subsystem_ms(ps2::Subsystem::vu1_micro));
    num("time_emulation_waited_ms_total", ps2::thread_waited_ms(0));
    if (g.audio_hash_frames) {
        char h[24];
        std::snprintf(h, sizeof h, "%016llx", static_cast<unsigned long long>(g.audio_hash));
        j += std::string("  \"audio_hash\": \"") + h + "\",\n";
        num("audio_hash_frames", static_cast<double>(g.audio_hash_frames));
    }
    num("path1_signal_hits", static_cast<double>(ps2::path1_signal_hits()));  // F9.2: SIGNAL/FINISH/LABEL/transfer A+D in VU1 kicks
    num("vu_thread", g.vu_thread ? 1 : 0);
    num("gs_wake", g.gs_wake ? 1 : 0);
    if (g.vu_thread || g.gs_wake) {
        const ps2::VuThreadStats v = ps2::vu_thread_stats();
        num("vu_thread_idle_ms_total", ps2::vu_thread_idle_ms());
        num("vu_ring_posts", static_cast<double>(v.posts));
        num("vu_ring_depth_max_bytes", static_cast<double>(v.depth_max_bytes));
        num("vu_ring_spin_hits", static_cast<double>(v.spin_hits));
        num("vu_ring_sleeps", static_cast<double>(v.sleeps));
        num("vu_ring_full_waits", static_cast<double>(v.full_waits));
        num("vu_syncs", static_cast<double>(v.syncs));
        num("vu_sync_ms_total", v.sync_ms);
        num("vu1_memory_flushes", static_cast<double>(v.memory_flushes));
        num("render_ring_posts", static_cast<double>(v.render_posts));
        num("render_ring_depth_max_bytes", static_cast<double>(v.render_depth_max_bytes));
        num("render_ring_spin_hits", static_cast<double>(v.render_spin_hits));
        num("render_ring_sleeps", static_cast<double>(v.render_sleeps));
    }
    if (g.observer) {
        const t4::IronGsTimes t = g.observer->times();
        num("gs_gif_ms_total", t.gif_us / 1000);
        num("gs_privileged_ms_total", t.privileged_us / 1000);
        num("gs_vblank_flush_ms_total", t.vblank_us / 1000);
        num("gs_present_ms_total", t.present_us / 1000);
        num("gs_dump_ms_total", t.dump_us / 1000);
        num("gs_readback_ms_total", t.readback_us / 1000);
        num("gs_thread", g.gs_thread ? 1.0 : 0.0);
        num("gs_lag_wait_ms_total", g.gs_lag_wait_ms_total);
        num("gs_thread_idle_ms_total", static_cast<double>(g.gs_idle_ns.load()) / 1e6);
        num("gs_gif_calls", static_cast<double>(t.gif_calls));
        num("gs_gif_bytes", static_cast<double>(t.gif_bytes));
        num("gs_privileged_writes", static_cast<double>(t.privileged));
        num("gs_local_to_host_reads", static_cast<double>(t.downloads));
        num("gs_local_to_host_bytes", static_cast<double>(t.download_bytes));
        num("gs_setgscrt_calls", static_cast<double>(t.crt_calls));
        const coregs::Stats s = g.gs->stats();
        const coregs::RenderCounters c = g.gs->render_counters();
        num("irongs_presents", static_cast<double>(s.presents));
        num("irongs_presents_shown", static_cast<double>(s.presents_shown));
        num("irongs_presents_not_shown", static_cast<double>(s.presents_not_shown));
        num("irongs_black_presents", static_cast<double>(s.black_presents));
        num("irongs_faults", static_cast<double>(s.faults));
        num("irongs_swapchain_recreations", static_cast<double>(s.swapchain_recreations));
        num("irongs_gs_present_wait_ms_total", s.gs_present_wait_us / 1000);
        // F7.7B: the GS thread's presentation waits by call, and the presentation thread's wait for the display (COREGS_HW_PRESENT_THREAD)
        num("irongs_gs_fence_wait_ms_total", s.gs_fence_wait_us / 1000);
        num("irongs_gs_acquire_wait_ms_total", s.gs_acquire_wait_us / 1000);
        num("irongs_gs_submit_ms_total", s.gs_submit_us / 1000);
        num("irongs_gs_queue_present_ms_total", s.gs_queue_present_us / 1000);
        num("irongs_present_thread", s.present_thread ? 1 : 0);
        num("irongs_presenter_display_wait_ms_total", s.presenter_display_wait_us / 1000);
        num("irongs_translate_ms_total", c.translate_us / 1000);
        num("irongs_execute_ms_total", c.execute_us / 1000);
        num("irongs_gif_ms_total", c.gif_us / 1000);
        num("irongs_gpu_busy_ms_total", static_cast<double>(c.gpu_busy_ns) / 1e6);
        num("irongs_gpu_draw_pass_ms_total", static_cast<double>(c.gpu_draw_pass_ns) / 1e6);
        num("irongs_gpu_fence_wait_ms_total", static_cast<double>(c.gpu_fence_wait_ns) / 1e6);
        num("irongs_gpu_draws", static_cast<double>(c.gpu_draws));
        num("irongs_primitives", static_cast<double>(c.primitives));
        num("irongs_gpu_submissions", static_cast<double>(c.gpu_submissions));
        num("irongs_readback_bytes", static_cast<double>(c.gpu_readback_bytes));
        num("irongs_fifo_overruns", static_cast<double>(c.fifo_overruns));
        num("irongs_vblanks_interlaced", static_cast<double>(c.vblanks_interlaced));
        num("irongs_vblanks_progressive", static_cast<double>(c.vblanks_progressive));
        str("irongs_device", g.gs->device_report().device_name);
        str("irongs_api", g.gs->device_report().api);
        str("irongs_version", coregs::version());
        str("irongs_present_path", s.present_path ? s.present_path : "");
    }
    num("frames_timed", static_cast<double>(g.frame_ms.size()), true);
    j += "}\n";
    std::fputs(j.c_str(), stderr);
    if (!g.stats_path.empty())
        if (std::FILE *f = std::fopen(g.stats_path.c_str(), "wb")) {
            std::fputs(j.c_str(), f);
            std::fclose(f);
        }
}

}

// F8: T4_LIST_GAMEPADS=file writes the connected gamepads (one name per line, UTF-8) and ends the process
// before anything of the game is loaded; the launcher uses it to show and pick gamepads.
[[noreturn]] void list_gamepads(const char *path) {
    int result = 1;
    if (SDL_Init(SDL_INIT_GAMEPAD)) {
        SDL_Delay(300);  // let the drivers report the pads already plugged in
        int count = 0;
        SDL_JoystickID *ids = SDL_GetGamepads(&count);
        if (std::FILE *f = std::fopen(path, "wb")) {
            for (int i = 0; i < count; ++i)
                if (const char *name = SDL_GetGamepadNameForID(ids[i])) std::fprintf(f, "%s\n", name);
            std::fclose(f);
            result = 0;
        }
        SDL_free(ids);
        SDL_Quit();
    }
    std::exit(result);
}

// v0.3.0 F5: T4_SYSTEM_REPORT=file writes what the launcher's Graphics and System pages show (processor, translated code in
// use, what each graphics API offers here and which one "auto" takes) as JSON, and ends the process.
[[noreturn]] void write_system_report(const char *path) {
    const auto quoted = [](const std::string &text) {
        std::string out = "\"";
        for (const char c : text) {
            if (c == '"' || c == '\\') out += '\\';
            out += static_cast<unsigned char>(c) < 0x20 ? ' ' : c;
        }
        return out + "\"";
    };
    const t4::simd::CpuFeatures cpu = t4::simd::detect();
    const std::vector<coregs::caps::Report> reports = coregs::caps::probe_all();
    const coregs::caps::Choice choice = coregs::caps::choose(reports, "auto");
    std::string j = "{\n\"cpu\": " + quoted(trim(cpu.brand)) + ",\n\"simd\": " + quoted(t4::isa_name()) + ",\n\"physical_cores\": " +
                    std::to_string(t4::physical_cores()) + ",\n\"logical_cpus\": " + std::to_string(std::thread::hardware_concurrency()) +
                    ",\n\"irongs\": " + quoted(coregs::version()) + ",\n\"auto_api\": " + quoted(choice.ok ? coregs::caps::name(choice.api) : "") +
                    ",\n\"auto_adapter\": " + quoted(choice.adapter) + ",\n\"caps\": " + coregs::caps::json(reports) + "}\n";
    std::FILE *f = std::fopen(path, "wb");
    const bool ok = f && std::fwrite(j.data(), 1, j.size(), f) == j.size();
    std::exit(f && std::fclose(f) == 0 && ok ? 0 : 1);
}

bool open_window(bool fullscreen) {
    if (const char *v = std::getenv("T4_LIST_GAMEPADS"); v && *v) list_gamepads(v);
    if (const char *v = std::getenv("T4_SYSTEM_REPORT"); v && *v) write_system_report(v);
    // v0.3.0 F4: one order of IronCheats (docs/IRONCHEATS.md) and out, before anything of the game is loaded.
    if (const char *v = std::getenv("T4_CHEATS_DO"); v && *v) std::exit(t4::run_command(v, cheats_file(), ps2::g_options.memcard_path, std::getenv("T4_CHEATS_OUT")));
    g.fullscreen = fullscreen;
    const char *backend = std::getenv("T4_GS");
    if (!backend || !*backend || std::strcmp(backend, "irongs") == 0) g.backend = Backend::irongs;
    else if (std::strcmp(backend, "both") == 0) g.backend = Backend::both;
    else if (std::strcmp(backend, "software") == 0) g.backend = Backend::software;
    else {
        std::fprintf(stderr, "[host] T4_GS must be irongs, both or software\n");
        return false;
    }
    g.headless = env_on("T4_HEADLESS", false);
    if (!g.headless) load_config(fullscreen);
    g.fullscreen = fullscreen;
    g.pace = env_on("T4_PACE", !g.headless);
    g.input = env_on("T4_INPUT", !g.headless);
    g.audio = env_on("T4_AUDIO", g.audio);
    g.audio_drc = env_on("T4_AUDIO_DRC", g.audio_drc);
    g.vsync = env_on("T4_VSYNC", g.vsync);
    g.gs_thread = env_on("T4_GS_THREAD", g.gs_thread) && g.backend == Backend::irongs;
    g.gs_spread = env_on("T4_GS_SPREAD", true);
    // v0.1.0 profile: Compás (F9.2 VU1 thread + F9.3 GS wake on events, one-wait pacer, late input poll, VU wake on
    // every post) with >= 4 physical cores, where it was certified; sequential (the RC2 engine threads) below that,
    // where Compás measured worse (D-F9-3). profile = auto | compas | secuencial (ini) or T4_PROFILE; every T4_* switch
    // below still overrides its own default.
    if (const char *v = std::getenv("T4_PROFILE"); v && *v) g.profile = v;
    g.physical_cores = t4::physical_cores();
    if (g.profile == "compas") g.compas = true;
    else if (g.profile == "secuencial") g.compas = false;
    else g.compas = g.physical_cores >= 4;
    g.compas = g.compas && g.gs_thread;
    g.vu_thread = env_on("T4_VU_THREAD", g.compas) && g.gs_thread;  // F9.2: needs the GS thread (IronGS)
    g.gs_wake = env_on("T4_GS_WAKE", g.compas) && g.gs_thread;
    g.gs_wake_events = g.gs_wake && g.compas;
    if (const char *v = std::getenv("T4_GS_WAKE")) g.gs_wake_events = g.gs_wake && std::strcmp(v, "2") == 0;
    g.pacer = g.compas ? 1 : 0;
    if (const char *v = std::getenv("T4_PACER")) g.pacer = std::strcmp(v, "hr") == 0 ? 1 : std::strcmp(v, "sleep") == 0 ? 2 : 0;
    g.poll_late = env_on("T4_POLL_LATE", g.compas);
    g.vu_wake = env_on("T4_VU_WAKE", g.compas);
    g.ring_stats = env_on("T4_RING_STATS", false);
    if (const char *v = std::getenv("T4_GS_TIMEOUT_MS")) g.gs_timeout_ms = std::clamp(std::atoi(v), 1, 100);
    if (const char *v = std::getenv("T4_GS_SPIN_US")) g.gs_spin_us = static_cast<unsigned>(std::clamp(std::atoi(v), 0, 1000));
    if (const char *v = std::getenv("T4_DELAY_TEST")) {  // F7.6 pacer test: <frame>:<ms>[:gs],...
        for (const char *p = v; *p;) {
            char *end = nullptr;
            const unsigned long long frame = std::strtoull(p, &end, 10);
            unsigned ms = 0;
            if (*end == ':') ms = static_cast<unsigned>(std::strtoul(end + 1, &end, 10));
            const bool gs = std::strncmp(end, ":gs", 3) == 0;
            if (gs) end += 3;
            if (ms) (gs ? g.gs_delays : g.emu_delays).emplace_back(frame, ms);
            if (end == p) break;
            p = *end ? end + 1 : end;
        }
        std::sort(g.emu_delays.begin(), g.emu_delays.end());
        std::sort(g.gs_delays.begin(), g.gs_delays.end());
    }
    if (const char *v = std::getenv("T4_REFRESH"); v && *v) set_refresh(v);
    if (const char *v = std::getenv("T4_ASPECT"); v && *v) set_aspect(v);
    if (const char *v = std::getenv("T4_WIDE_LOG")) g.wide_log = std::atoi(v);
    if (const char *v = std::getenv("T4_VIDEO_MODE"); v && *v) g.video_mode = v, g.video_mode_env = g.video_mode_set = true;
    if (!g.video_mode_set) g.video_mode = g.refresh == 50 ? "pal50p" : "progressive";
    if (const char *v = std::getenv("T4_LANGUAGE"); v && *v) set_language(v);
    if (const char *v = std::getenv("T4_VOLUME"); v && *v) g.volume = std::atoi(v);
    if (const char *v = std::getenv("T4_GAMEPAD"); v && *v) g.gamepad = std::strcmp(v, "auto") == 0 ? std::string() : v;
    g.volume = std::clamp(g.volume, 0, 100);
    if (const char *v = std::getenv("T4_FRAMES_DIR")) g.frames_dir = v;
    if (const char *v = std::getenv("T4_STATS")) g.stats_path = v;
    const auto read_presses = [](const char *file, std::vector<ps2::Press> &out) {
        std::FILE *f = std::fopen(file, "r");
        if (!f) return false;
        char line[256];
        while (std::fgets(line, sizeof line, f)) {
            char spec[128];
            ps2::Press p;
            if (std::sscanf(line, " --press %127s", spec) == 1 && ps2::parse_press(spec, p)) out.push_back(p);
        }
        std::fclose(f);
        return true;
    };
    if (const char *v = std::getenv("T4_INPUT_TEST"); v && read_presses(v, g.input_test)) {
        g.input = true;
        std::fprintf(stderr, "[host] input self-test: %zu virtual key presses\n", g.input_test.size());
    }
    if (const char *v = std::getenv("T4_PAD2_TEST")) read_presses(v, g.pad2_test);
    if (const char *v = std::getenv("T4_FRAMETIMES"))
        if ((g.frame_csv = std::fopen(v, "w"))) std::fputs("frame,frame_ms,work_ms,gs_ms,vu1_interpreted_calls,iop_ms,spu2_ms,vu0_micro_ms,vu1_micro_ms,vu1_compiled_calls,latency_ms,lag_ms,gs_wait_ms,gpu_ms,gs_idle_ms", g.frame_csv);
        if (g.frame_csv) std::fputs(",emu_cpu_ms,gs_cpu_ms,vu_cpu_ms,input_latency_ms", g.frame_csv);  // F9.3
        if (g.frame_csv) std::fputs(g.vu_thread ? ",vu_idle_ms,vu_sync_ms\n" : "\n", g.frame_csv);
    if (const char *v = std::getenv("T4_GRAPHICS"); v && *v) set_graphics(v);
    if (const char *v = std::getenv("T4_SCALE"); v && *v) set_scale(v);
    if (const char *v = std::getenv("T4_API"); v && *v) set_api(v);
    if (const char *v = std::getenv("T4_OUTPUT"); v && *v) set_output(v);
    if (const char *v = std::getenv("T4_UPSCALE"); v && *v) set_upscale(v);
    g.hidden = env_on("T4_HIDDEN", false);
    SDL_InitFlags flags = 0;
    if (!g.headless) flags |= SDL_INIT_VIDEO | SDL_INIT_GAMEPAD;
    if (g.audio) flags |= SDL_INIT_AUDIO;
    if (flags && !SDL_Init(flags)) {
        std::fprintf(stderr, "[host] SDL_Init: %s\n", SDL_GetError());
        return false;
    }
    resolve_key_bindings();
    if (!g.headless) {
        // F11: the window takes the chosen picture format (16:9 → 1280x720), so the widescreen picture fills it; the
        // 4:3 screens of the 16:9 mode (menus, videos) get side bars in it. 4:3 keeps 1280x960.
        const int height = g.output ? g.output : g.wide ? 720 : 960, width = g.output && !g.wide ? height * 4 / 3 : g.wide ? height * 16 / 9 : 1280;
        g.window = SDL_CreateWindow("Tekken 4 Native Recomp", width, height, SDL_WINDOW_RESIZABLE | SDL_WINDOW_HIGH_PIXEL_DENSITY |
                                                                               (g.hidden ? SDL_WINDOW_HIDDEN : 0));
        if (!g.window) {
            std::fprintf(stderr, "[host] SDL_CreateWindow: %s\n", SDL_GetError());
            return false;
        }
        if (fullscreen) {
            choose_screen_mode();
            if (!g.hidden) {
                SDL_SetWindowFullscreen(g.window, true);
                SDL_SyncWindow(g.window);
                SDL_HideCursor();
            }
        }
    }
    return true;
}

int run_window(const std::function<int()> &emulate) {
    t4::start_cheats(cheats_file(), ps2::g_options.memcard_path);
    if (g.window && t4::cheats_active()) SDL_SetWindowTitle(g.window, "Tekken 4 Native Recomp (IronCheats: this session is not saved)");
    t4::install_wide(g.wide, env_on("T4_PROBE_TRACE", false));  // F11: the probes of games/tekken4/probes.txt
    std::fprintf(stderr, "[host] backend %s, %s, pacing %s, input %s, audio %s (volume %d %%), video mode %s, language %d, vsync %s, config %s\n",
                 g.backend == Backend::irongs ? "irongs" : g.backend == Backend::both ? "both" : "software",
                 g.headless ? "headless" : g.fullscreen ? "fullscreen" : "windowed", g.pace ? "guest rate" : "off",
                 g.input ? "on" : "off", g.audio ? "on" : "off", g.volume, g.headless ? "-" : g.video_mode.c_str(), ps2::g_options.osd_language, g.vsync ? "on" : "off",
                 g.config_path.empty() ? "none" : g.config_path.c_str());
    std::fprintf(stderr, "[host] profile %s (%s, %d physical cores): VU thread %s, GS wake %s, pacer %s, late input %s\n",
                 g.compas ? "compas" : "secuencial", g.profile.c_str(), g.physical_cores, g.vu_thread ? "on" : "off",
                 g.gs_wake_events ? "events" : g.gs_wake ? "on" : "off", g.pacer == 1 ? "hr" : g.pacer == 2 ? "sleep" : "sdl",
                 g.poll_late ? "on" : "off");
    if (g.backend != Backend::software) {
        // vsync off: mailbox (a present never waits for the monitor); on: fifo.
        irongs_default("COREGS_PRESENT_MODE", g.vsync ? "fifo" : "mailbox");
        // v0.1.0: F10 Núcleo (IN-546, IN-547: exact palette memos) on by default; COREGS_*=0 turns each off.
        // v0.3.0 F3: the direct decode and the fast key are cheaper than the memos; same palettes ("1" = the memos, "0" = neither).
        irongs_default("COREGS_CLUT_DECODE_MEMO", "direct");
        irongs_default("COREGS_CORE2_PALETTE_KEY_MEMO", "fast");
        // v0.3.0 F3: only the texels a batch can sample, uploads with partial blocks
        // remembered, and drawn pixels stored to GS memory only if something reads them. Exact; "0" turns each off.
        irongs_default("COREGS_CORE2_TEXTURE_TRIM", "1");
        irongs_default("COREGS_CORE2_UPLOAD_MEMO_EDGES", "1");
        irongs_default("COREGS_CORE2_STORE_LAZY", "1");
        // v0.3.0 F3: above x1 only: corners the game places 1/16 of a pixel apart are joined (airport floor line at x2).
        irongs_default("COREGS_CORE2_SEAM_WELD", g.seam_weld ? "1" : "0");
        // F11 (IN-548): pal50p shows PAL50's frames whole and progressive; the switch is IronGS's (environment, read once).
        if (g.video_mode == "pal50p") irongs_default("COREGS_CORE2_PROGRESSIVE_CAPTURE", "1");
        // v0.3.0: an API asked for by name is that one or an error; auto lets IronGS choose by what the card has.
        if (g.api != "auto") irongs_default("COREGS_HW_API", g.api);
        if (g.upscale != "auto") irongs_default("COREGS_CORE2_PRESENT_FILTER", g.upscale);
        // IronShaderCache: IronGS's own shaders, compiled once on this machine; the folder may be deleted at any time.
        // Runs without a configuration file (the reference tools) keep none.
        if (!g.config_path.empty()) irongs_default("COREGS_HW_SHADER_CACHE", (std::filesystem::path(reinterpret_cast<const char8_t *>(g.config_path.c_str())).parent_path() / "shaders").string());
        g.gs = std::make_unique<coregs::Renderer>();
        // COREGS_HW_* (IronGS chapter 12.8) apply, for diagnosis and bisection; T4_SCALE and T4_GPU_TIMING keep
        // their meaning when set.
        coregs::Options options;
        try {
            options = coregs::parse_options([](const char *name) { return std::getenv(name); });
        } catch (const coregs::OptionError &e) {
            std::fprintf(stderr, "[host] %s\n", e.what());
            return 1;
        }
        const char *t4_scale = std::getenv("T4_SCALE");
        if ((t4_scale && *t4_scale) || !std::getenv("COREGS_HW_SCALE")) {
            options.scale = (g.scale + 3) / 4;  // a fraction is given as the whole scale above it and its quarters
            options.scale_quarters = g.scale % 4 ? g.scale : 0;
        }
        options.gpu_timing = env_on("T4_GPU_TIMING", true);
        std::string error;
        if (!g.gs->init(options, error)) {
            std::fprintf(stderr, "[host] IronGS init failed: %s\n", error.c_str());
            return 1;
        }
        if (g.window) {
            void *native = nullptr;
#ifdef _WIN32
            native = SDL_GetPointerProperty(SDL_GetWindowProperties(g.window), SDL_PROP_WINDOW_WIN32_HWND_POINTER, nullptr);
#endif
            int w = 0, h = 0;
            SDL_GetWindowSizeInPixels(g.window, &w, &h);
            // IronGS creates its surface from a Win32 window today (docs/DECISIONES_TECNICAS.md D-F5-3).
            if (!native || !g.gs->attach_window(native, static_cast<std::uint32_t>(w), static_cast<std::uint32_t>(h), error)) {
                std::fprintf(stderr, "[host] IronGS attach_window failed: %s\n", native ? error.c_str() : "no native window handle on this platform");
                return 1;
            }
            // the game's 4:3 picture
            g.gs->set_display_aspect(true, 4u * 1000000u / 3u);  // F11 16:9: apply_wide_aspect() switches per picture
        }
        g.observer = std::make_unique<t4::IronGsObserver>(*g.gs);
        if (g.wide) g.observer->set_before_present(apply_wide_aspect);  // v0.1.0: 16:9 per picture, GS thread
        g.observer->set_dumps(g.frames_dir, ps2::g_options.frame_every);
        // F5.1 diagnostics: T4_HASHES=file, T4_HASH_RANGE=from-to, T4_HASH_VRAM=1, T4_RAW_FRAMES=a,b,c (into T4_FRAMES_DIR).
        if (const char *v = std::getenv("T4_HASHES")) {
            unsigned long long from = 0, to = ~0ull;
            if (const char *r = std::getenv("T4_HASH_RANGE")) std::sscanf(r, "%llu-%llu", &from, &to);
            g.observer->set_hashes(v, from, to, env_on("T4_HASH_VRAM", false));
        }
        if (const char *v = std::getenv("T4_RAW_FRAMES")) {
            std::set<std::uint64_t> frames;
            for (const char *p = v; *p;) {
                char *end = nullptr;
                const unsigned long long n = std::strtoull(p, &end, 10);
                if (end == p) break;
                frames.insert(n);
                p = *end ? end + 1 : end;
            }
            g.observer->set_raw(g.frames_dir.empty() ? std::string(".") : g.frames_dir, std::move(frames));
        }
        ps2::gs::set_observer(g.observer.get(), g.backend == Backend::irongs);
        std::fprintf(stderr, "[host] %s, %s on %s, scale %g, output %d, upscale %s, present %s, format %s, seam weld %s\n", coregs::version(), g.gs->device_report().api.c_str(),
                     g.gs->device_report().device_name.c_str(), options.scale_quarters ? options.scale_quarters / 4.0 : options.scale, g.output, g.upscale.c_str(),
                     std::getenv("COREGS_PRESENT_MODE"), g.wide ? "16:9" : "4:3", std::getenv("COREGS_CORE2_SEAM_WELD"));
    } else if (g.window) {
        g.sdl_renderer = SDL_CreateRenderer(g.window, nullptr);
        if (!g.sdl_renderer) {
            std::fprintf(stderr, "[host] SDL_CreateRenderer: %s\n", SDL_GetError());
            return 1;
        }
        SDL_SetRenderVSync(g.sdl_renderer, g.vsync ? 1 : 0);
    }
    if (!g.audio && env_on("T4_AUDIO_HASH", false)) {  // F9.2: FNV-1a of the guest's audio samples, no device
        ps2::set_audio_sink([](const std::int16_t *samples, std::size_t frames) {
            const auto *b = reinterpret_cast<const std::uint8_t *>(samples);
            for (std::size_t i = 0; i < frames * 4; ++i) g.audio_hash = (g.audio_hash ^ b[i]) * 0x100000001b3ull;
            g.audio_hash_frames += frames;
        });
    }
    if (g.audio) {
        const SDL_AudioSpec spec{SDL_AUDIO_S16, 2, 48000};
        g.audio_stream = SDL_OpenAudioDeviceStream(SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, &spec, nullptr, nullptr);
        if (!g.audio_stream) std::fprintf(stderr, "[host] audio unavailable: %s\n", SDL_GetError());
        else {
            SDL_SetAudioStreamGain(g.audio_stream, static_cast<float>(g.volume) / 100.0f);  // master volume (F6.5)
            // Audio follows the emulation, never the other way round. The SPU2 hands over 32 samples (0.67 ms of guest
            // time) at a time, but a whole frame's worth arrives in a burst before the pacer's wait, so the device
            // plays only once 40 ms are queued (and again after running dry: an underrun, counted, never hidden;
            // with the guest below real time that is F7 territory). A batch that would push the queue past 100 ms is
            // dropped whole instead of flushing the queue (F6.2: the old 250 ms flush was an audible cut).
            ps2::set_audio_sink([](const std::int16_t *samples, std::size_t frames) {
                constexpr std::uint64_t kPrime = 48000u * 4u * 40u / 1000u, kMax = 48000u * 4u / 10u;
                constexpr double kTargetMs = 50.0;
                g.audio_frames += frames;
                const int queued = SDL_GetAudioStreamQueued(g.audio_stream);
                const auto q = static_cast<std::uint64_t>(std::max(queued, 0));
                g.audio_queue_max = std::max(g.audio_queue_max, q);
                g.audio_queue_sum += q;
                ++g.audio_queue_samples;
                if (g.audio_playing && q == 0) {
                    ++g.audio_underruns;
                    if (g.audio_underrun_frames.size() < 32) g.audio_underrun_frames.push_back(ps2::frame_count());
                    SDL_PauseAudioStreamDevice(g.audio_stream);
                    g.audio_playing = false;
                }
                if (q + frames * 4 > kMax) {
                    g.audio_drops += frames;
                    return;
                }
                SDL_PutAudioStreamData(g.audio_stream, samples, static_cast<int>(frames * 4));
                if (!g.audio_playing && q + frames * 4 >= kPrime) {
                    SDL_ResumeAudioStreamDevice(g.audio_stream);
                    g.audio_playing = true;
                }
                // F7.8: dynamic rate control. The pacer drops lost time instead of catching up in bursts, so every
                // late frame takes its delay out of the queue for good, and an empty queue is an audible gap. Every
                // 100 ms of audio the playback speed follows the mean queue: 1 + 0.02 % per ms away from the target,
                // within +-0.5 %. Only how fast the device consumes the samples changes, never the samples or the
                // emulation (T4_AUDIO_DRC=0: fixed rate, as in F6).
                if (!g.audio_drc || !g.audio_playing) return;
                g.audio_win_sum += q + frames * 4;
                ++g.audio_win_n;
                g.audio_win_frames += frames;
                if (g.audio_win_frames < 4800) return;
                const double mean_ms = static_cast<double>(g.audio_win_sum) / static_cast<double>(g.audio_win_n) / 192.0;
                const double ratio = std::clamp(1.0 + 0.0002 * (mean_ms - kTargetMs), 0.995, 1.005);
                SDL_SetAudioStreamFrequencyRatio(g.audio_stream, static_cast<float>(ratio));
                g.audio_ratio_min = std::min(g.audio_ratio_min, ratio);
                g.audio_ratio_max = std::max(g.audio_ratio_max, ratio);
                g.audio_ratio_sum += ratio;
                ++g.audio_ratio_n;
                g.audio_win_sum = g.audio_win_n = g.audio_win_frames = 0;
            });
        }
    }
    for (const ps2::Press &p : ps2::g_options.presses) g.last_scripted = std::max<std::uint64_t>(g.last_scripted, p.frame + p.frames);
    for (const ps2::AxisPress &p : ps2::g_options.axis_presses) g.last_scripted = std::max<std::uint64_t>(g.last_scripted, p.frame + p.frames);
    if (!g.headless) {
        int count = 0;
        if (SDL_JoystickID *ids = SDL_GetGamepads(&count)) {
            for (int i = 0; i < count; ++i) open_pad(ids[i]);
            SDL_free(ids);
        }
    }
    ps2::g_options.on_vblank = on_vblank;
    if (g.gs_thread && g.observer) {
        ps2::start_render_thread();
        if (g.gs_wake) ps2::prompt_render_ring(g.gs_spin_us);
        if (g.gs_wake_events) ps2::render_ring_wake_on_events();  // F9.3: T4_GS_WAKE=2
        if (g.ring_stats) ps2::track_ring_wakes(true);
        g.gs_worker = std::thread([] {
            if (g.gs_spread) t4::place_on_distinct_cores("GS");
            t4::register_thread_cpu(1);
            t4::start_sampler(1);  // F7.9 diagnostic (T4_SAMPLE_GS)
            const auto drain = [] {
                if (const std::uint64_t wh = g.gs_resize.exchange(0); wh && g.gs->has_window())
                    g.gs->resize_window(static_cast<std::uint32_t>(wh >> 32), static_cast<std::uint32_t>(wh));
                return ps2::render_pending(false, nullptr, nullptr, 8.0);
            };
            while (!g.gs_stop.load(std::memory_order_acquire)) {
                if (drain() == ps2::Rendered::idle) {
                    const auto idle_from = Clock::now();
                    ps2::wait_render_work(g.gs_timeout_ms);
                    g.gs_idle_ns.fetch_add(static_cast<std::uint64_t>(std::chrono::duration_cast<std::chrono::nanoseconds>(Clock::now() - idle_from).count()),
                                           std::memory_order_relaxed);
                }
                for (; g.gs_delay_at < g.gs_delays.size() && ps2::gs::observed_frame() >= g.gs_delays[g.gs_delay_at].first; ++g.gs_delay_at) {
                    SDL_DelayPrecise(static_cast<Uint64>(g.gs_delays[g.gs_delay_at].second) * 1000000u);  // F7.6 pacer test
                    ++g.delays_applied;
                }
            }
            while (drain() != ps2::Rendered::idle) {}  // what the emulation posted before it stopped
            t4::stop_sampler(1);
        });
        std::fprintf(stderr, "[host] GS on its own thread (T4_GS_THREAD)\n");
        if (g.gs_spread) t4::place_on_distinct_cores("emulation");
        if (g.vu_thread) {  // F9.2: after the GS thread exists (the VU thread forwards to its ring)
            ps2::start_vu_thread();
            if (g.vu_wake) ps2::vu_ring_notify_always();  // F9.3: T4_VU_WAKE=1
            g.vu_worker = std::thread([] {
                if (g.gs_spread) t4::place_on_distinct_cores("VU1");
                t4::register_thread_cpu(2);
                ps2::run_vu_thread();
            });
            std::fprintf(stderr, "[host] VU1 on its own thread (T4_VU_THREAD, experimental)\n");
        }
    } else {
        g.gs_thread = false;
        g.vu_thread = g.gs_wake = false;
    }
    t4::register_thread_cpu(0);  // F9.3: the emulation thread
    g.start = g.last = Clock::now();
    t4::start_sampler();  // F7 diagnostic (T4_SAMPLE)
    const int result = emulate();
    t4::stop_sampler();
    if (g.vu_worker.joinable()) {  // F9.2: drain the VU ring (fence), then let the thread return
        ps2::stop_vu_thread();
        g.vu_worker.join();
    }
    if (g.gs_worker.joinable()) {
        g.gs_stop.store(true, std::memory_order_release);
        ps2::wake_render_thread();
        g.gs_worker.join();
    }
    ps2::g_options.on_vblank = nullptr;
    t4::report_cheats();
    ps2::gs::set_observer(nullptr, false);
    if (g.gs) g.gs->wait_idle();
    write_stats(result);
    if (g.frame_csv) std::fclose(g.frame_csv);
    if (g.audio_stream) {
        ps2::set_audio_sink(nullptr);
        SDL_DestroyAudioStream(g.audio_stream);
    }
    if (g.gs) {
        if (g.gs->has_window()) g.gs->detach_window();
        g.observer.reset();
        g.gs.reset();
    }
    for (SDL_Gamepad *pad : g.pads)
        if (pad) SDL_CloseGamepad(pad);
    if (g.texture) SDL_DestroyTexture(g.texture);
    if (g.sdl_renderer) SDL_DestroyRenderer(g.sdl_renderer);
    if (g.window) SDL_DestroyWindow(g.window);
    SDL_Quit();
    return result;
}
