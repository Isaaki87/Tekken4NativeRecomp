// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// F11: see panoramico.hpp. Addresses of the Tekken 4 PAL boot executable (SCES-508.78, docs/DECISIONES_TECNICAS.md
// D-F11-3):
//   0x001D6268  projection builder: M[0] = f13 * f12 (horizontal), M[5] = f14 * f12 (vertical), screen centre f15/f16;
//               f12 is the focal length in pixels (320 / tan(fov / 2)), f13 the horizontal factor (1.0 from every caller)
//   0x002015A8  culling planes: f12 = width (640 or 4096), f13 = height (448 or 4096), f14 = the projection distance;
//               the planes are normalised from (0.5 f12 / f14, 0.5 f13 / f14 / 0.9333)
// 16:9 Hor+: the horizontal factor of the projection times 3/4 (a point at the old 4:3 edge lands at 3/4 of the half
// width), and the culling half-width times 4/3 (the frustum widens as much as the picture). Vertical values untouched.
#include "panoramico.hpp"

#include "ps2/generated.hpp"
#include "ps2/system.hpp"

#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <set>
#include <utility>

namespace t4 {
namespace {

constexpr std::uint32_t kProjection = 0x001D6268u, kCulling = 0x002015A8u;
bool g_wide = false, g_trace = false;
int g_parts = 1;  // T4_WIDE_PARTS (diagnostics): 1 projection only (default), 2 culling only, 3 both; culling feeds the camera: NO-GO (D-F11-3)
WideCounters g_counters;
std::set<std::pair<std::uint32_t, std::uint32_t>> g_seen;

float get(const ps2::Cpu &c, int r) {
    float v;
    std::memcpy(&v, &c.f[r], 4);
    return v;
}

void set(ps2::Cpu &c, int r, float v) { std::memcpy(&c.f[r], &v, 4); }

bool handler(ps2::Cpu &c, std::uint32_t pc) {
    const std::uint32_t ra = c.r[31].w[0];
    if (g_trace && g_seen.insert({pc, ra}).second) {
        std::fprintf(stderr, "[wide] probe 0x%08X ra 0x%08X a0 %08X f12 %g f13 %g f14 %g f15 %g f16 %g frame %llu\n", pc, ra,
                     c.r[4].w[0], get(c, 12), get(c, 13), get(c, 14), get(c, 15), get(c, 16),
                     static_cast<unsigned long long>(ps2::frame_count()));
    }
    if (pc == kProjection) {
        g_counters.projections++;
        g_counters.last_projection_frame = ps2::frame_count();
        if (g_wide && (g_parts & 1)) {
            set(c, 13, get(c, 13) * 0.75f);
            g_counters.widened++;
        }
        return true;
    }
    if (pc == kCulling) {
        g_counters.culling++;
        if (g_wide && (g_parts & 2)) {
            set(c, 12, get(c, 12) * (4.0f / 3.0f));
            g_counters.widened++;
        }
        return true;
    }
    return false;
}

}  // namespace

void install_wide(bool wide, bool trace) {
    g_wide = wide;
    g_trace = trace;
    if (const char *v = std::getenv("T4_WIDE_PARTS")) g_parts = std::atoi(v);
    ps2::set_probe_handler(handler);
}

bool wide_enabled() { return g_wide; }
const WideCounters &wide_counters() { return g_counters; }

}  // namespace t4
