// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// v0.3.0: the translated code is in the executable once per instruction set (native/CMakeLists.txt); which copy runs is
// decided once, at start-up. T4_ISA = auto (default: the best this processor and Windows can run) | sse2 | sse41 | avx2.
// The three give the same results bit for bit: only the speed changes.
#include "isa.hpp"

#include "cpu_features.hpp"

#include <cstdio>
#include <cstdlib>
#include <cstring>

#ifdef T4_VU1_AOT_LINKED
void t4_register_vu1_aot();
#endif
#ifdef T4_EE_LINKED
void t4_register_ee_sse2();
#endif
#ifdef T4_ISA_VARIANTS
void t4_register_ee_sse41();
void t4_register_ee_avx2();
void t4_register_vu1_sse41();
void t4_register_vu1_avx2();
#endif

namespace t4 {

namespace {

constexpr const char *kNames[] = {"sse2", "sse41", "avx2"};

int choose() {
    int best = 0;
#ifdef T4_ISA_VARIANTS
    const simd::CpuFeatures cpu = simd::detect();
    best = cpu.usable(simd::Isa::Avx2) ? 2 : cpu.usable(simd::Isa::Sse41) ? 1 : 0;
#endif
    const char *v = std::getenv("T4_ISA");
    if (!v || !*v || std::strcmp(v, "auto") == 0) return best;
    for (int i = 0; i < 3; ++i)
        if (std::strcmp(v, kNames[i]) == 0) {
            if (i <= best) return i;
            std::fprintf(stderr, "[host] T4_ISA=%s: not usable on this processor or not in this build\n", v);
            std::exit(1);  // asked for by name: never something else in silence
        }
    std::fprintf(stderr, "[host] T4_ISA \"%s\" unknown (auto, sse2, sse41, avx2)\n", v);
    std::exit(1);
}

int chosen() {
    static const int isa = choose();
    return isa;
}

}  // namespace

const char *isa_name() { return kNames[chosen()]; }

#ifdef T4_VU1_AOT_LINKED
void register_vu1_programs() {
#ifdef T4_ISA_VARIANTS
    if (chosen() == 2) return t4_register_vu1_avx2();
    if (chosen() == 1) return t4_register_vu1_sse41();
#endif
    t4_register_vu1_aot();
}
#endif

}  // namespace t4

#ifdef T4_EE_LINKED
// Called by the runtime's host/main.cpp.
void register_generated_code() {
    std::fprintf(stderr, "[host] translated code: %s\n", t4::isa_name());
#ifdef T4_ISA_VARIANTS
    if (t4::chosen() == 2) return t4_register_ee_avx2();
    if (t4::chosen() == 1) return t4_register_ee_sse41();
#endif
    t4_register_ee_sse2();
}
#endif
