// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// F7.5: thread placement for the GS thread (T4_GS_THREAD). The emulation thread and the GS thread each run flat out
// and hand work to each other every frame; when the scheduler puts them on the two logical processors of one physical
// core (SMT) both slow down (measured on the 5700X3D: 59 instead of 79 fps in one run of three). Each of the two threads
// is given the CPU sets of one logical processor per physical core, so they can never share a core. Windows CPU Sets
// are a preference of the scheduler, not a hard affinity, and every other thread of the process keeps all processors.
// Other platforms: nothing (yet).
#include "cpu_place.hpp"

#include <cstdio>

#ifdef _WIN32
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>

#include <intrin.h>
#include <map>
#include <vector>

namespace t4 {

int place_on_distinct_cores(const char *who) {
    ULONG bytes = 0;
    GetSystemCpuSetInformation(nullptr, 0, &bytes, GetCurrentProcess(), 0);
    if (!bytes) return 0;
    std::vector<unsigned char> buffer(bytes);
    auto *info = reinterpret_cast<PSYSTEM_CPU_SET_INFORMATION>(buffer.data());
    if (!GetSystemCpuSetInformation(info, bytes, &bytes, GetCurrentProcess(), 0)) return 0;
    std::map<std::pair<WORD, BYTE>, ULONG> first;  // (group, core) -> its first CPU set
    std::size_t logical = 0;
    for (ULONG at = 0; at < bytes;) {
        const auto *e = reinterpret_cast<const SYSTEM_CPU_SET_INFORMATION *>(buffer.data() + at);
        if (e->Type == CpuSetInformation) {
            ++logical;
            const auto key = std::make_pair(e->CpuSet.Group, e->CpuSet.CoreIndex);
            if (!first.count(key)) first[key] = e->CpuSet.Id;
        }
        at += e->Size;
    }
    if (first.size() < 2 || first.size() == logical) return 0;  // one core, or no SMT: nothing to separate
    std::vector<ULONG> ids;
    for (const auto &[key, id] : first) ids.push_back(id);
    if (!SetThreadSelectedCpuSets(GetCurrentThread(), ids.data(), static_cast<ULONG>(ids.size()))) return 0;
    std::fprintf(stderr, "[host] %s thread: one logical processor per core (%zu of %zu)\n", who, ids.size(), logical);
    return static_cast<int>(ids.size());
}

int physical_cores() {
    DWORD_PTR process = 0, system = 0;
    if (!GetProcessAffinityMask(GetCurrentProcess(), &process, &system)) return 0;
    DWORD bytes = 0;
    GetLogicalProcessorInformationEx(RelationProcessorCore, nullptr, &bytes);
    if (!bytes) return 0;
    std::vector<unsigned char> buffer(bytes);
    auto *info = reinterpret_cast<PSYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX>(buffer.data());
    if (!GetLogicalProcessorInformationEx(RelationProcessorCore, info, &bytes)) return 0;
    int cores = 0;
    for (DWORD at = 0; at < bytes;) {
        const auto *e = reinterpret_cast<const SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX *>(buffer.data() + at);
        if (e->Relationship == RelationProcessorCore && e->Processor.GroupCount > 0 && e->Processor.GroupMask[0].Group == 0 &&
            (e->Processor.GroupMask[0].Mask & process) != 0)
            ++cores;
        at += e->Size;
    }
    return cores;
}

namespace {
HANDLE g_threads[3] = {};
double tsc_per_ms() {  // invariant TSC: calibrated once (20 ms) against QueryPerformanceCounter
    static const double rate = [] {
        LARGE_INTEGER f, a, b;
        QueryPerformanceFrequency(&f);
        QueryPerformanceCounter(&a);
        const unsigned long long t0 = __rdtsc();
        do QueryPerformanceCounter(&b); while (b.QuadPart - a.QuadPart < f.QuadPart / 50);
        const unsigned long long t1 = __rdtsc();
        return static_cast<double>(t1 - t0) / (static_cast<double>(b.QuadPart - a.QuadPart) * 1000.0 / static_cast<double>(f.QuadPart));
    }();
    return rate;
}
}

void register_thread_cpu(int slot) {
    if (slot < 0 || slot > 2) return;
    HANDLE h = nullptr;
    if (DuplicateHandle(GetCurrentProcess(), GetCurrentThread(), GetCurrentProcess(), &h, THREAD_QUERY_LIMITED_INFORMATION, FALSE, 0)) {
        tsc_per_ms();
        g_threads[slot] = h;
    }
}

double thread_cpu_ms(int slot) {
    if (slot < 0 || slot > 2 || !g_threads[slot]) return 0;
    ULONG64 cycles = 0;
    if (!QueryThreadCycleTime(g_threads[slot], &cycles)) return 0;
    return static_cast<double>(cycles) / tsc_per_ms();
}

}

#else

namespace t4 {
int place_on_distinct_cores(const char *) { return 0; }
void register_thread_cpu(int) {}
double thread_cpu_ms(int) { return 0; }
int physical_cores() { return 0; }
}

#endif
