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
// T4_AUDIO=1 (experimental SPU2 output), T4_FRAMES_DIR=dir (IronGS frame dumps every --frame-every),
// T4_STATS=file.json (timings and counters at exit), T4_SCALE=n (IronGS internal scale, default 1).
//
// The emulation runs single-threaded on the main thread (the mode the reference runs certify); the
// host acts once per guest VBlank. Pacing follows the guest's own rate (50 Hz PAL, 60 Hz NTSC/480p as
// the runtime counts it), never the monitor: presentation uses mailbox (or immediate), so a present
// never blocks on the display, and a frame that is late is not caught up in a burst.

#include "window.hpp"

#include "irongs_observer.hpp"
#include "ps2/gs_observer.hpp"
#include "ps2/system.hpp"

#include <SDL3/SDL.h>

#include <algorithm>
#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <memory>
#include <string>
#include <vector>

namespace {

enum Button : std::uint16_t {
    kSelect = 1u << 0, kL3 = 1u << 1, kR3 = 1u << 2, kStart = 1u << 3,
    kUp = 1u << 4, kRight = 1u << 5, kDown = 1u << 6, kLeft = 1u << 7,
    kL2 = 1u << 8, kR2 = 1u << 9, kL1 = 1u << 10, kR1 = 1u << 11,
    kTriangle = 1u << 12, kCircle = 1u << 13, kCross = 1u << 14, kSquare = 1u << 15,
};

struct KeyBinding { SDL_Scancode key; std::uint16_t button; };
constexpr KeyBinding kKeys[] = {
    {SDL_SCANCODE_UP, kUp},        {SDL_SCANCODE_DOWN, kDown},     {SDL_SCANCODE_LEFT, kLeft},
    {SDL_SCANCODE_RIGHT, kRight},  {SDL_SCANCODE_Z, kCross},       {SDL_SCANCODE_X, kCircle},
    {SDL_SCANCODE_A, kSquare},     {SDL_SCANCODE_S, kTriangle},    {SDL_SCANCODE_Q, kL1},
    {SDL_SCANCODE_W, kR1},         {SDL_SCANCODE_1, kL2},          {SDL_SCANCODE_2, kR2},
    {SDL_SCANCODE_RETURN, kStart}, {SDL_SCANCODE_BACKSPACE, kSelect},
};

struct PadBinding { SDL_GamepadButton button; std::uint16_t mask; };
constexpr PadBinding kPadButtons[] = {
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
    bool headless = false, fullscreen = false, pace = true, input = true, audio = false;
    std::string frames_dir, stats_path;
    std::uint32_t scale = 1;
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
    std::uint64_t late_resets = 0;
    std::vector<ps2::Press> input_test;  // T4_INPUT_TEST: virtual key presses fed through the live-input path
    std::FILE *frame_csv = nullptr;  // T4_FRAMETIMES: one line per guest frame
    double last_gs_ms = 0;
    std::uint64_t last_vu1_calls = 0;
};

Host g;

bool env_on(const char *name, bool fallback) {
    const char *v = std::getenv(name);
    if (!v || !*v) return fallback;
    return std::strcmp(v, "0") != 0 && std::strcmp(v, "off") != 0 && std::strcmp(v, "false") != 0;
}

std::uint8_t axis_value(SDL_Gamepad *pad, SDL_GamepadAxis a) {
    const int v = SDL_GetGamepadAxis(pad, a);
    return static_cast<std::uint8_t>(std::clamp((v + 32768) >> 8, 0, 255));
}

void open_pad(SDL_JoystickID id) {
    for (SDL_Gamepad *pad : g.pads)
        if (pad && SDL_GetGamepadID(pad) == id) return;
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

void toggle_fullscreen() {
    const bool full = SDL_GetWindowFlags(g.window) & SDL_WINDOW_FULLSCREEN;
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
            if (g.gs && g.gs->has_window())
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

// Called by the runtime once per guest VBlank (before the GS VBlank, so the present that follows in
// the observer happens after the pacing wait).
void on_vblank() {
    const auto t0 = Clock::now();
    if (!g.headless) poll_events();
    else if (!g.input_test.empty() && ps2::frame_count() > g.last_scripted) poll_port(0);
    const auto t1 = Clock::now();
    g.poll_ms_total += std::chrono::duration<double, std::milli>(t1 - t0).count();
    if (g.backend == Backend::software && g.sdl_renderer) {
        present_software();
        g.soft_present_ms_total += std::chrono::duration<double, std::milli>(Clock::now() - t1).count();
    }
    const auto before_wait = Clock::now();
    if (g.timing) g.work_ms.push_back(std::chrono::duration<float, std::milli>(before_wait - g.last).count());
    if (g.pace) {
        const auto period = std::chrono::nanoseconds(ps2::g_options.pal ? 20000000 : 16666667);
        if (!g.timing) g.due = before_wait;
        g.due += period;
        const auto now = Clock::now();
        if (g.due > now) SDL_DelayPrecise(static_cast<Uint64>(std::chrono::duration_cast<std::chrono::nanoseconds>(g.due - now).count()));
        else if (now - g.due > period * 3) { g.due = now; ++g.late_resets; }  // late: no catch-up burst
    }
    const auto end = Clock::now();
    g.wait_ms_total += std::chrono::duration<double, std::milli>(end - before_wait).count();
    if (g.timing) g.frame_ms.push_back(std::chrono::duration<float, std::milli>(end - g.last).count());
    if (g.timing && g.frame_csv) {
        double gs_ms = 0;
        if (g.observer) {
            const t4::IronGsTimes &t = g.observer->times();
            gs_ms = (t.gif_us + t.privileged_us + t.vblank_us + t.present_us + t.readback_us) / 1000;
        }
        const std::uint64_t vu1 = ps2::vu1_interpreted_calls();
        std::fprintf(g.frame_csv, "%llu,%.3f,%.3f,%.3f,%llu\n", static_cast<unsigned long long>(ps2::frame_count()), g.frame_ms.back(),
                     g.work_ms.back(), gs_ms - g.last_gs_ms, static_cast<unsigned long long>(vu1 - g.last_vu1_calls));
        g.last_gs_ms = gs_ms;
        g.last_vu1_calls = vu1;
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
    num("pace_wait_ms_total", g.wait_ms_total);
    num("poll_ms_total", g.poll_ms_total);
    num("software_present_ms_total", g.soft_present_ms_total);
    num("late_resets", static_cast<double>(g.late_resets));
    num("audio_frames", static_cast<double>(g.audio_frames));
    num("audio_drops", static_cast<double>(g.audio_drops));
    num("vu1_interpreted_calls", static_cast<double>(ps2::vu1_interpreted_calls()));
    if (g.observer) {
        const t4::IronGsTimes &t = g.observer->times();
        num("gs_gif_ms_total", t.gif_us / 1000);
        num("gs_privileged_ms_total", t.privileged_us / 1000);
        num("gs_vblank_flush_ms_total", t.vblank_us / 1000);
        num("gs_present_ms_total", t.present_us / 1000);
        num("gs_dump_ms_total", t.dump_us / 1000);
        num("gs_readback_ms_total", t.readback_us / 1000);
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
        num("irongs_translate_ms_total", c.translate_us / 1000);
        num("irongs_execute_ms_total", c.execute_us / 1000);
        num("irongs_gif_ms_total", c.gif_us / 1000);
        num("irongs_gpu_busy_ms_total", static_cast<double>(c.gpu_busy_ns) / 1e6);
        num("irongs_gpu_draws", static_cast<double>(c.gpu_draws));
        num("irongs_primitives", static_cast<double>(c.primitives));
        num("irongs_gpu_submissions", static_cast<double>(c.gpu_submissions));
        num("irongs_readback_bytes", static_cast<double>(c.gpu_readback_bytes));
        num("irongs_fifo_overruns", static_cast<double>(c.fifo_overruns));
        num("irongs_vblanks_interlaced", static_cast<double>(c.vblanks_interlaced));
        num("irongs_vblanks_progressive", static_cast<double>(c.vblanks_progressive));
        str("irongs_device", g.gs->device_report().device_name);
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

bool open_window(bool fullscreen) {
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
    g.pace = env_on("T4_PACE", !g.headless);
    g.input = env_on("T4_INPUT", !g.headless);
    g.audio = env_on("T4_AUDIO", false);
    if (const char *v = std::getenv("T4_FRAMES_DIR")) g.frames_dir = v;
    if (const char *v = std::getenv("T4_STATS")) g.stats_path = v;
    if (const char *v = std::getenv("T4_INPUT_TEST"))
        if (std::FILE *f = std::fopen(v, "r")) {
            char line[256];
            while (std::fgets(line, sizeof line, f)) {
                char spec[128];
                ps2::Press p;
                if (std::sscanf(line, " --press %127s", spec) == 1 && ps2::parse_press(spec, p)) g.input_test.push_back(p);
            }
            std::fclose(f);
            g.input = true;
            std::fprintf(stderr, "[host] input self-test: %zu virtual key presses\n", g.input_test.size());
        }
    if (const char *v = std::getenv("T4_FRAMETIMES"))
        if ((g.frame_csv = std::fopen(v, "w"))) std::fputs("frame,frame_ms,work_ms,gs_ms,vu1_interpreted_calls\n", g.frame_csv);
    if (const char *v = std::getenv("T4_SCALE")) g.scale = static_cast<std::uint32_t>(std::strtoul(v, nullptr, 10));
    SDL_InitFlags flags = 0;
    if (!g.headless) flags |= SDL_INIT_VIDEO | SDL_INIT_GAMEPAD;
    if (g.audio) flags |= SDL_INIT_AUDIO;
    if (flags && !SDL_Init(flags)) {
        std::fprintf(stderr, "[host] SDL_Init: %s\n", SDL_GetError());
        return false;
    }
    if (!g.headless) {
        g.window = SDL_CreateWindow("Tekken 4 Native Recomp", 1280, 960, SDL_WINDOW_RESIZABLE | SDL_WINDOW_HIGH_PIXEL_DENSITY |
                                                                         (fullscreen ? SDL_WINDOW_FULLSCREEN : 0));
        if (!g.window) {
            std::fprintf(stderr, "[host] SDL_CreateWindow: %s\n", SDL_GetError());
            return false;
        }
        if (fullscreen) SDL_HideCursor();
    }
    return true;
}

int run_window(const std::function<int()> &emulate) {
    std::fprintf(stderr, "[host] backend %s, %s, pacing %s, input %s, audio %s\n",
                 g.backend == Backend::irongs ? "irongs" : g.backend == Backend::both ? "both" : "software",
                 g.headless ? "headless" : g.fullscreen ? "fullscreen" : "windowed", g.pace ? "guest rate" : "off",
                 g.input ? "on" : "off", g.audio ? "on (experimental)" : "off");
    if (g.backend != Backend::software) {
        // IronGS reads its present mode from the process environment (SDL_setenv only changes SDL's copy).
        if (!std::getenv("COREGS_PRESENT_MODE")) {
#ifdef _WIN32
            _putenv_s("COREGS_PRESENT_MODE", "mailbox");
#else
            setenv("COREGS_PRESENT_MODE", "mailbox", 1);
#endif
        }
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
        if (std::getenv("T4_SCALE") || !std::getenv("COREGS_HW_SCALE")) options.scale = std::max(1u, g.scale);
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
            g.gs->set_display_aspect(true, 4u * 1000000u / 3u);  // the game's 4:3 picture
        }
        g.observer = std::make_unique<t4::IronGsObserver>(*g.gs);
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
        std::fprintf(stderr, "[host] IronGS on %s, scale %u, present %s\n", g.gs->device_report().device_name.c_str(),
                     options.scale, std::getenv("COREGS_PRESENT_MODE"));
    } else if (g.window) {
        g.sdl_renderer = SDL_CreateRenderer(g.window, nullptr);
        if (!g.sdl_renderer) {
            std::fprintf(stderr, "[host] SDL_CreateRenderer: %s\n", SDL_GetError());
            return 1;
        }
        SDL_SetRenderVSync(g.sdl_renderer, 0);
    }
    if (g.audio) {
        const SDL_AudioSpec spec{SDL_AUDIO_S16, 2, 48000};
        g.audio_stream = SDL_OpenAudioDeviceStream(SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, &spec, nullptr, nullptr);
        if (!g.audio_stream) std::fprintf(stderr, "[host] audio unavailable: %s\n", SDL_GetError());
        else {
            SDL_ResumeAudioStreamDevice(g.audio_stream);
            // Audio follows the emulation: what is too far ahead is dropped, never waited for.
            ps2::set_audio_sink([](const std::int16_t *samples, std::size_t frames) {
                g.audio_frames += frames;
                if (SDL_GetAudioStreamQueued(g.audio_stream) > 48000 * 4 / 4) {
                    SDL_ClearAudioStream(g.audio_stream);
                    ++g.audio_drops;
                }
                SDL_PutAudioStreamData(g.audio_stream, samples, static_cast<int>(frames * 4));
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
    g.start = g.last = Clock::now();
    const int result = emulate();
    ps2::g_options.on_vblank = nullptr;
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
