// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// F7 diagnostic: a sampling profiler of the emulation thread (T4_SAMPLE=file). About every millisecond a
// helper thread suspends the emulation thread, reads its instruction pointer and resumes it; at the end
// the histogram goes to the file as "<module> <rva hex> <count>" lines (tools/sample_report.py maps the
// addresses to functions with the linker map). T4_SAMPLE_FROM=n counts only guest frames >= n (e.g. the
// fight). When the thread is outside t4native.exe (a wait, the driver, the C library) the stack is unwound
// to its first four t4native frames, written as "@caller <rva>,<rva>,... <count>" lines, so waits get callers. It never
// feeds back into the emulation; with T4_SAMPLE unset nothing starts. Windows only.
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
    std::map<std::string, std::uint64_t> callers;  // "rva,rva,rva,rva" of the first t4native frames, outermost last
    std::uint64_t exe_begin = 0, exe_end = 0;
    std::uint64_t samples = 0, skipped = 0;
    std::uint64_t from = 0;
    std::string path;
};
State *g_state[2] = {nullptr, nullptr};  // [0] emulation thread (T4_SAMPLE), [1] GS thread (T4_SAMPLE_GS, F7.9)

#if defined(_M_X64) || defined(__x86_64__)
// From a sample outside t4native.exe, the first kCallerDepth t4native frames (x64 unwind data; a frame without
// it ends the walk rather than guessing).
constexpr int kCallerDepth = 4;
void record_callers(State &s, CONTEXT c) {
    std::string key;
    int found = 0;
    for (int depth = 0; depth < 48 && found < kCallerDepth; ++depth) {
        const std::uint64_t pc = c.Rip;
        if (depth && pc >= s.exe_begin && pc < s.exe_end) {
            char buf[24];
            std::snprintf(buf, sizeof buf, "%s%llx", found ? "," : "", static_cast<unsigned long long>(pc - s.exe_begin));
            key += buf;
            ++found;
        }
        DWORD64 base = 0;
        PRUNTIME_FUNCTION f = RtlLookupFunctionEntry(pc, &base, nullptr);
        if (!f) break;
        void *handler = nullptr;
        DWORD64 frame = 0;
        RtlVirtualUnwind(UNW_FLAG_NHANDLER, base, pc, f, &c, &handler, &frame, nullptr);
        if (!c.Rip) break;
    }
    if (found) ++s.callers[key];
}
#endif

void loop(State &s) {
    // A high-resolution waitable timer keeps about 1 ms between samples; Sleep(1) follows the system timer, which
    // Windows 11 leaves at 15.6 ms for a process without a visible window (the perf runs).
    HANDLE timer = CreateWaitableTimerExW(nullptr, nullptr, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS);
    if (!timer) timeBeginPeriod(1);
    while (!s.stop.load(std::memory_order_relaxed)) {
        if (timer) {
            LARGE_INTEGER due;
            due.QuadPart = -10000;  // 1 ms, relative
            SetWaitableTimer(timer, &due, 0, nullptr, nullptr, FALSE);
            WaitForSingleObject(timer, INFINITE);
        } else {
            Sleep(1);
        }
        if (ps2::frame_count() < s.from) {
            ++s.skipped;
            continue;
        }
        if (SuspendThread(s.target) == static_cast<DWORD>(-1)) break;
        CONTEXT c{};
        c.ContextFlags = CONTEXT_FULL;
        if (GetThreadContext(s.target, &c)) {
#if defined(_M_X64) || defined(__x86_64__)
            const std::uint64_t ip = c.Rip;
            ++s.hits[ip];
            if (ip < s.exe_begin || ip >= s.exe_end) record_callers(s, c);
#elif defined(_M_ARM64) || defined(__aarch64__)
            ++s.hits[c.Pc];
#endif
            ++s.samples;
        }
        ResumeThread(s.target);
    }
    if (timer) CloseHandle(timer);
    else timeEndPeriod(1);
}

}

void start_sampler(int which) {
    const char *path = std::getenv(which ? "T4_SAMPLE_GS" : "T4_SAMPLE");
    if (!path || g_state[which]) return;
    auto *s = new State;
    s->path = path;
    if (const char *f = std::getenv("T4_SAMPLE_FROM")) s->from = std::strtoull(f, nullptr, 10);
    if (!DuplicateHandle(GetCurrentProcess(), GetCurrentThread(), GetCurrentProcess(), &s->target,
                         THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | THREAD_QUERY_INFORMATION, FALSE, 0)) {
        std::fprintf(stderr, "[sampler] DuplicateHandle failed\n");
        delete s;
        return;
    }
    if (HMODULE exe = GetModuleHandleA(nullptr)) {
        const auto *dos = reinterpret_cast<const IMAGE_DOS_HEADER *>(exe);
        const auto *nt = reinterpret_cast<const IMAGE_NT_HEADERS *>(reinterpret_cast<const std::uint8_t *>(exe) + dos->e_lfanew);
        s->exe_begin = reinterpret_cast<std::uint64_t>(exe);
        s->exe_end = s->exe_begin + nt->OptionalHeader.SizeOfImage;
    }
    g_state[which] = s;
    s->thread = std::thread(loop, std::ref(*s));
    std::fprintf(stderr, "[sampler] sampling the %s thread into %s (from guest frame %llu)\n", which ? "GS" : "emulation", path, static_cast<unsigned long long>(s->from));
}

void stop_sampler(int which) {
    State *s = g_state[which];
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
        for (const auto &[chain, n] : s->callers) std::fprintf(f, "@caller %s %llu\n", chain.c_str(), static_cast<unsigned long long>(n));
        std::fclose(f);
    }
    std::fprintf(stderr, "[sampler] %llu samples:", static_cast<unsigned long long>(s->samples));
    for (const auto &[m, n] : per_module) std::fprintf(stderr, " %s %llu", m.c_str(), static_cast<unsigned long long>(n));
    std::fprintf(stderr, "\n");
    CloseHandle(s->target);
    delete s;
    g_state[which] = nullptr;
}

}

#else

namespace t4 {
void start_sampler(int which) {
    if (std::getenv(which ? "T4_SAMPLE_GS" : "T4_SAMPLE")) std::fprintf(stderr, "[sampler] T4_SAMPLE is only implemented on Windows\n");
}
void stop_sampler(int) {}
}

#endif
