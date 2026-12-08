// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// F11 «Acero Panorámico 50»: native 16:9 (Hor+) through the translator's probes (games/tekken4/probes.txt).
// The game builds every perspective projection in one routine and its view-frustum culling planes in another; at
// their entries the probes scale the horizontal factor only, so the vertical field of view stays the game's own and
// the horizontal one widens from 4:3 to 16:9 (anamorphic in the game's own 640-wide frame, shown at 16:9).
#pragma once

#include <cstdint>

namespace t4 {

struct WideCounters {
    std::uint64_t projections = 0;  // projection builds seen (all modes)
    std::uint64_t culling = 0;      // culling-plane builds seen
    std::uint64_t widened = 0;      // builds whose horizontal factor was changed (16:9 only)
    std::uint64_t last_projection_frame = 0;
};

// Installs the probe handler. wide: 16:9 Hor+ on; trace (T4_PROBE_TRACE=1): each (probe, caller) is printed once with
// its float arguments. Without wide nothing in the guest changes.
void install_wide(bool wide, bool trace);
bool wide_enabled();
const WideCounters &wide_counters();

}
