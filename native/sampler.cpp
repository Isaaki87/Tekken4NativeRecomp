// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// F7 diagnostic: a sampling profiler of the emulation thread (T4_SAMPLE=file). About every millisecond a
// helper thread suspends the emulation thread, reads its instruction pointer and resumes it; at the end
// the histogram goes to the file as "<module> <rva hex> <count>" lines (tools/sample_report.py maps the
// addresses to functions with the linker map). T4_SAMPLE_FROM=n counts only guest frames >= n (e.g. the
// fight). It never feeds back into the emulation; with T4_SAMPLE unset nothing starts. Windows only.
#include "sampler.hpp"

#include "ps2/system.hpp"

#include <cstdio>
#include <cstdlib>

#ifdef _WIN32
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <timeapi.h>

#include <atomic>
#include <map>
#include <string>
#include <thread>
#include <unordered_map>

namespace t4 {

namespace {

struct State {
    HANDLE target = nullptr;
    std::thread thread;
    std::atomic<bool> stop{false};
    std::unordered_map<std::uint64_t, std::uint64_t> hits;
    std::uint64_t samples = 0, skipped = 0;
    std::uint64_t from = 0;
    std::string path;
};
State *g_state = nullptr;

void loop(State &s) {
    timeBeginPeriod(1);
    while (!s.stop.load(std::memory_order_relaxed)) {
        Sleep(1);
        if (ps2::frame_count() < s.from) {
            ++s.skipped;
            continue;
        }
        if (SuspendThread(s.target) == static_cast<DWORD>(-1)) break;
        CONTEXT c{};
        c.ContextFlags = CONTEXT_CONTROL;
        if (GetThreadContext(s.target, &c)) {
#if defined(_M_X64) || defined(__x86_64__)
            ++s.hits[c.Rip];
#elif defined(_M_ARM64) || defined(__aarch64__)
            ++s.hits[c.Pc];
#endif
            ++s.samples;
        }
        ResumeThread(s.target);
    }
    timeEndPeriod(1);
}

}

void start_sampler() {
    const char *path = std::getenv("T4_SAMPLE");
    if (!path || g_state) return;
    auto *s = new State;
    s->path = path;
    if (const char *f = std::getenv("T4_SAMPLE_FROM")) s->from = std::strtoull(f, nullptr, 10);
    if (!DuplicateHandle(GetCurrentProcess(), GetCurrentThread(), GetCurrentProcess(), &s->target,
                         THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | THREAD_QUERY_INFORMATION, FALSE, 0)) {
        std::fprintf(stderr, "[sampler] DuplicateHandle failed\n");
        delete s;
        return;
    }
    g_state = s;
    s->thread = std::thread(loop, std::ref(*s));
    std::fprintf(stderr, "[sampler] sampling the emulation thread into %s (from guest frame %llu)\n", path, static_cast<unsigned long long>(s->from));
}

void stop_sampler() {
    State *s = g_state;
    if (!s) return;
    s->stop = true;
    s->thread.join();
    std::map<std::string, std::uint64_t> per_module;
    if (std::FILE *f = std::fopen(s->path.c_str(), "w")) {
        std::fprintf(f, "# samples %llu, skipped before frame %llu: %llu\n", static_cast<unsigned long long>(s->samples),
                     static_cast<unsigned long long>(s->from), static_cast<unsigned long long>(s->skipped));
        for (const auto &[ip, n] : s->hits) {
            HMODULE m = nullptr;
            char name[MAX_PATH] = "?";
            std::uint64_t rva = ip;
            if (GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, reinterpret_cast<LPCSTR>(ip), &m) && m) {
                rva = ip - reinterpret_cast<std::uint64_t>(m);
                char full[MAX_PATH];
                if (GetModuleFileNameA(m, full, MAX_PATH)) {
                    const char *b = full;
                    for (const char *p = full; *p; ++p)
                        if (*p == '\\' || *p == '/') b = p + 1;
                    std::snprintf(name, sizeof name, "%s", b);
                }
            }
            std::fprintf(f, "%s %llx %llu\n", name, static_cast<unsigned long long>(rva), static_cast<unsigned long long>(n));
            per_module[name] += n;
        }
        std::fclose(f);
    }
    std::fprintf(stderr, "[sampler] %llu samples:", static_cast<unsigned long long>(s->samples));
    for (const auto &[m, n] : per_module) std::fprintf(stderr, " %s %llu", m.c_str(), static_cast<unsigned long long>(n));
    std::fprintf(stderr, "\n");
    CloseHandle(s->target);
    delete s;
    g_state = nullptr;
}

}

#else

namespace t4 {
void start_sampler() {
    if (std::getenv("T4_SAMPLE")) std::fprintf(stderr, "[sampler] T4_SAMPLE is only implemented on Windows\n");
}
void stop_sampler() {}
}

#endif
