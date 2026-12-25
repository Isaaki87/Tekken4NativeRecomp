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
    std::uint64_t render_planes = 0;          // v0.1.2: render-frustum builds seen (0x002598A0)
    std::uint64_t render_planes_widened = 0;  // v0.1.2: render-frustum builds widened to 16:9
    std::uint64_t model_tests_widened = 0;    // v0.1.2: model-renderer side-plane tests widened to 16:9
    std::uint64_t hud_vertices = 0;           // v0.1.2 Phase 1.2: queued 2D sprite vertices compressed to 4:3 proportions
    std::uint64_t hud_glyphs = 0;             // v0.1.2 Phase 1.2: font glyphs compressed to 4:3 proportions
    std::uint64_t hud_edge_vertices = 0;      // v0.1.2 Phase 1.2: compressed X at/over the frame edge (0 expected: no fades)
    std::uint64_t hud_anchored_glyphs = 0;    // v0.1.2 Phase 1.3: rect-font glyphs compressed around their string's projected anchor
    std::uint64_t hud_icons = 0;              // v0.1.2 Phase 1.3: inline text-list button icons compressed
    std::uint64_t hud_layout_vertices = 0;    // v0.1.2 Phase 1.3: 2D layout object vertices compressed (DAMAGE, Tekken Force HUD)
    std::uint64_t hud_polygon_vertices = 0;   // v0.3.0: 2D layout polygon vertices compressed (Tekken Force life bar fill)
    std::uint64_t people_tests_widened = 0;   // v0.3.0: visibility tests of the stage's people widened to 16:9
    std::uint64_t people_extra_drawn = 0;     // v0.3.0: people drawn that 4:3 would not show (their random numbers given back)
    std::uint64_t people_extra_effects = 0;   // v0.3.0: effects of those people
    std::uint64_t people_slots_given = 0;     // v0.3.0: detailed-model slots given because 4:3 gives them
    std::uint64_t people_held = 0;            // v0.3.0: updates left out because 4:3 leaves them out
    std::uint64_t people_poses_kept_apart = 0;  // v0.3.0: poses used only for drawing
    std::uint64_t people_copy_runs = 0;  // v0.3.0: poses used only for drawing
    std::uint64_t people_over_quota = 0;      // v0.3.0: hand-outs that ended above the stage's quota
    std::uint64_t frozen_frames = 0;          // v0.3.0: frames that only faded out the last stage picture (kept at 16:9)
};

// Installs the probe handler. wide: 16:9 Hor+ on; trace (T4_PROBE_TRACE=1): each (probe, caller) is printed once with
// its float arguments. Without wide nothing in the guest changes.
void install_wide(bool wide, bool trace);
bool wide_enabled();
const WideCounters &wide_counters();

// v0.1.0: whether the picture presented at GS VBlank `vblank_frame` was drawn with the widened (Hor+) stage
// projection. Measured: the picture presented at VBlank v is the one the game drew during guest frame v - 2 (its own
// double buffering); the stage camera rebuilds its projection in every frame it draws, except that the last 3D picture
// before a screen change may be drawn once more with it (so v - 3 counts too). v0.3.0: also true while the game fades out
// a frozen stage picture. Safe to call from the GS thread.
bool wide_picture(std::uint64_t vblank_frame);

}
