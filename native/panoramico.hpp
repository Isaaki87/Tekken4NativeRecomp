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
    std::uint64_t stage_builds = 0;  // v0.1.0: builds by the stage camera (the only ones widened)
};

// Installs the probe handler. wide: 16:9 Hor+ on; trace (T4_PROBE_TRACE=1): each (probe, caller) is printed once with
// its float arguments. Without wide nothing in the guest changes.
void install_wide(bool wide, bool trace);
bool wide_enabled();
const WideCounters &wide_counters();

// v0.1.0: whether the picture presented at GS VBlank `vblank_frame` was drawn with the widened (Hor+) stage
// projection. Measured: the picture presented at VBlank v is the one the game drew during guest frame v - 2 (its own
// double buffering); the stage camera rebuilds its projection in every frame it draws, except that the last 3D picture
// before a screen change may be drawn once more with it (so v - 3 counts too). Safe to call from the GS thread.
bool wide_picture(std::uint64_t vblank_frame);

}
