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
// v0.1.0: only the stage camera (caller 0x00217804: fights, stage intros, wins, the screens over the stage) is
// widened. The other callers (title 0x00248AD4, character select 0x001F706C, VS 0x001F8508) build their projection
// once per screen and keep drawing with it; widened, their 3D was shown squeezed in a 4:3 picture. They keep the
// game's 4:3 projection and are shown 4:3 with bars.
// v0.1.2 (ACERO PANORAMICO F1): the game has a second set of view-frustum planes, built by 0x002598A0 from a screen
// half-width f13 = 320, half-height f14 = 240 and the camera's focal length f12 (planes at 0x002DC260), called by
// 0x0018D3A0 (return address 0x0018D42C). Those planes cull the stage's objects; with the 4:3 half-width, objects in the
// 16:9 side bands were dropped (the side-band glitches). At its entry, for that caller and while the last projection
// built was the widened stage one, f13 is scaled by 4/3: the planes become the 16:9 frustum's, the rest is the game's.
// The camera's framing does not read them (it reads the 0x002015A8 set, which stays 4:3: D-F11-3).
// The model renderer also has an inlined copy of the 0x002015A8-set sphere test (0x00181230..0x00181380): it copies
// |x|, |y| of the object's view-space centre to its own stack slot and, at 0x001812FC, dots them with the side planes.
// There, under the same conditions, the private |x| is scaled by 3/4 (exact 16:9 side plane up to the plane-normal
// change: permissive by at most 1.25 radii, never fewer objects); the planes, the object data and the camera's own
// test (0x00201790) are untouched. T4_WIDE_RFIX=0 turns both off (diagnostics).
#include "panoramico.hpp"

#include "ps2/generated.hpp"
#include "ps2/memory.hpp"
#include "ps2/system.hpp"

#include <atomic>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <set>
#include <utility>

namespace t4 {
namespace {

constexpr std::uint32_t kProjection = 0x001D6268u, kCulling = 0x002015A8u;
constexpr std::uint32_t kStageCamera = 0x00217804u;  // return address of the stage camera's projection build
constexpr std::uint32_t kRenderPlanes = 0x002598A0u, kRenderPlanesCaller = 0x0018D42Cu;  // v0.1.2 render frustum
constexpr std::uint32_t kModelSideTest = 0x001812FCu;  // v0.1.2: the model renderer's inlined side-plane test
// v0.1.2 Phase 1.2 (HUD): 2D sprite-queue flush (entry, single exit), its GIF A+D register writer, font glyph edges
constexpr std::uint32_t kSpriteFlush = 0x001F2320u, kSpriteFlushEnd = 0x001F24C8u, kGifAD = 0x00292BD0u;
constexpr std::uint32_t kGlyphEdges = 0x001EFA20u, kBigGlyphEdges = 0x001EFC74u;
// v0.1.2 Phase 1.3: rect-font glyph edges (s4 / s1, GS X 12.4 after the shifts), the text-list string start (s2 = entry,
// anchor x in pixels at +2), the printf-style text call and the Tekken Force enemy-label call site (projected anchor),
// and the 2D pass camera setup (0x235F90, a1 = projection: the 2D layout camera 0x1CE7820 or a 3D camera).
constexpr std::uint32_t kRectGlyphEdges = 0x001ECD44u, kTextString = 0x0022D028u, kTextPrintf = 0x0022C478u;
constexpr std::uint32_t kForceLabelCall = 0x00261F04u;
// Inline button icons of the text lists (SELECT / START ...): 0x1DCB70 (from the text dispatcher 0x22CFA8) queues them with
// 0x1DCA40, whose entry holds the two corners X/Y as GS 12.4 (s0 and s2+0x10 once 0x1DCB38 is reached).
constexpr std::uint32_t kIconQueued = 0x001DCB38u, kIconCallA = 0x001DCCF4u, kIconCallB = 0x001DCD80u;
constexpr std::uint32_t kLayoutPass = 0x00235F90u, kLayoutCamera = 0x01CE7820u;
// 2D layout objects (DAMAGE, Tekken Force SCORE / bars, ...): 0x2363D0 transforms the two corners of each sprite (VU0, GS
// X/Y 12.4); 0x236B88 then splits a sprite wider than 64 px into 64 px strips (records of 0x50 bytes, X at +0x20 / +0x40)
// emitted by 0x1D9798 (called from 0x236CAC), and emits a narrower one with 0x1D9638 (called from 0x236BC4). The game's
// own buffers and decisions keep the original X: only the copies in the GIF packet are compressed, once each emitter has
// filled it (0x1D9768: s0 = packet, corners at +0x40 / +0x60; 0x1D9870: s2 = packet, s3 strips from +0x20).
constexpr std::uint32_t kLayoutSpriteOut = 0x001D9768u, kLayoutSpriteRa = 0x00236BCCu;
constexpr std::uint32_t kLayoutStripsOut = 0x001D9870u, kLayoutStripsRa = 0x00236CB4u;
constexpr std::size_t kRing = 256;
std::atomic<std::uint64_t> g_stage_built[kRing];  // [f % kRing] = f + 1 when the stage camera built in guest frame f
bool g_wide = false, g_trace = false, g_builds = false;
bool g_rfix = true;          // v0.1.2: T4_WIDE_RFIX (default on in 16:9): render frustum widened (see the header)
bool g_last_widened = false; // the last projection built was the widened stage camera's
bool g_hud = true;            // v0.1.2: T4_WIDE_HUD (default on in 16:9): 2D overlay compressed to 4:3 proportions
bool g_in_flush = false;      // inside the sprite-queue flush of a picture shown at 16:9
std::atomic<std::uint64_t> g_label_built[kRing];  // [f % kRing] = f + 1 when Tekken Force queued an enemy label in frame f
std::int32_t g_text_anchor = 0;  // GS X (12.4) of the start of the string being drawn
bool g_layout_pass = false;      // the current 2D pass draws with the layout camera (not a 3D camera)
int g_parts = 1;  // T4_WIDE_PARTS (diagnostics): 1 projection only (default), 2 culling only, 3 both; culling feeds the camera: NO-GO (D-F11-3)
WideCounters g_counters;
std::set<std::pair<std::uint32_t, std::uint32_t>> g_seen;

float get(const ps2::Cpu &c, int r) {
    float v;
    std::memcpy(&v, &c.f[r], 4);
    return v;
}

void set(ps2::Cpu &c, int r, float v) { std::memcpy(&c.f[r], &v, 4); }

// Whether the picture being drawn now will be shown at 16:9: the stage camera built in this guest frame or the
// previous one (wide_picture() looks at v - 2 and v - 3 for the picture presented at VBlank v, drawn in v - 2).
// v0.1.2 Phase 1.3: GIF A+D call sites of the 2D sprite library (0x24FF40 / 0x250578 / 0x250830 / 0x250B38): their
// XYZ2 are overlay vertices also when drawn outside the queue flush (Time Attack ranking rows).
bool sprite_site(std::uint32_t ra) {
    switch (ra) {
    case 0x00250194u: case 0x002501D0u: case 0x0025077Cu: case 0x002507B8u: case 0x00250A80u: case 0x00250ABCu:
    case 0x00250DECu: case 0x00250E2Cu: case 0x00250E6Cu: case 0x00250EB0u: return true;
    default: return false;
    }
}

bool built_recently(const std::atomic<std::uint64_t> *ring) {
    const std::uint64_t f = ps2::frame_count();
    return ring[f % kRing].load(std::memory_order_relaxed) == f + 1 ||
           (f >= 1 && ring[(f - 1) % kRing].load(std::memory_order_relaxed) == f);
}

bool stage_now() {
    const std::uint64_t f = ps2::frame_count();
    return g_stage_built[f % kRing].load(std::memory_order_relaxed) == f + 1 ||
           (f >= 1 && g_stage_built[(f - 1) % kRing].load(std::memory_order_relaxed) == f);
}

// GS window X (12.4 fixed point, screen centre 2048 = 0x8000) compressed by 3/4 around the centre: the 4:3 overlay keeps
// its proportions once the anamorphic 640-wide frame is shown at 16:9. Exact in 1/16 pixel, rounded to nearest.
std::int32_t compress_x(std::int32_t x) {
    const std::int32_t d = x - 0x8000;
    return 0x8000 + (d >= 0 ? (3 * d + 2) / 4 : -((-3 * d + 2) / 4));
}

// v0.1.2 Phase 1.3: the same 3/4 compression around another point (a projected anchor), for overlays attached to 3D positions.
std::int32_t compress_about(std::int32_t x, std::int32_t a) {
    const std::int32_t d = x - a;
    return a + (d >= 0 ? (3 * d + 2) / 4 : -((-3 * d + 2) / 4));
}

bool handler(ps2::Cpu &c, std::uint32_t pc) {
    const std::uint32_t ra = c.r[31].w[0];
    if (g_trace && g_seen.insert({pc, ra}).second) {
        std::fprintf(stderr, "[wide] probe 0x%08X ra 0x%08X a0 %08X f12 %g f13 %g f14 %g f15 %g f16 %g frame %llu\n", pc, ra,
                     c.r[4].w[0], get(c, 12), get(c, 13), get(c, 14), get(c, 15), get(c, 16),
                     static_cast<unsigned long long>(ps2::frame_count()));
    }
    if (pc == kProjection) {
        if (g_builds) std::fprintf(stderr, "[wide] build frame %llu ra 0x%08X\n", static_cast<unsigned long long>(ps2::frame_count()), ra);
        g_counters.projections++;
        g_counters.last_projection_frame = ps2::frame_count();
        g_last_widened = false;
        if (ra != kStageCamera) return true;  // v0.1.0: other screens keep the game's 4:3 projection
        g_counters.stage_builds++;
        const std::uint64_t f = ps2::frame_count();
        g_stage_built[f % kRing].store(f + 1, std::memory_order_release);
        if (g_wide && (g_parts & 1)) {
            set(c, 13, get(c, 13) * 0.75f);
            g_counters.widened++;
            g_last_widened = true;
        }
        return true;
    }
    if (pc == kSpriteFlush) {
        g_in_flush = g_wide && g_hud && stage_now();
        return true;
    }
    if (pc == kSpriteFlushEnd) {
        g_in_flush = false;
        return true;
    }
    if (pc == kGifAD) {
        if (c.r[5].w[0] == 5u && (g_in_flush || (g_wide && g_hud && sprite_site(ra) && stage_now()))) {  // XYZ2 of a 2D sprite
            std::uint64_t v = c.r[6].d[0];
            const std::int32_t x0 = static_cast<std::int32_t>(v & 0xFFFFu);
            if (x0 <= 0x6C00 || x0 >= 0x9400) g_counters.hud_edge_vertices++;  // at/over the 640 frame's edge (fades would)
            const std::int32_t x = compress_x(x0);
            v = (v & ~0xFFFFull) | (static_cast<std::uint64_t>(x) & 0xFFFFu);
            c.r[6].d[0] = v;
            g_counters.hud_vertices++;
        }
        return true;
    }
    if (pc == kGlyphEdges) {
        if (g_wide && g_hud && stage_now()) {  // t3 / t2: left / right edge of the glyph, GS window X (12.4)
            for (int r : {10, 11}) {
                const std::int32_t x0 = static_cast<std::int32_t>(c.r[r].w[0]);
                if (x0 <= 0x6C00 || x0 >= 0x9400) g_counters.hud_edge_vertices++;
                c.r[r].sd[0] = compress_x(x0);
            }
            g_counters.hud_glyphs++;
        }
        return true;
    }
    if (pc == kBigGlyphEdges) {
        if (g_wide && g_hud && stage_now()) {  // t3 / a0: left / right edge of a large glyph (READY, FIGHT, KO...), 12.4
            for (int r : {11, 4}) {
                const std::int32_t x0 = static_cast<std::int32_t>(c.r[r].w[0]);
                if (x0 <= 0x6C00 || x0 >= 0x9400) g_counters.hud_edge_vertices++;
                c.r[r].sd[0] = compress_x(x0);
            }
            g_counters.hud_glyphs++;
        }
        return true;
    }
    if (pc == kTextPrintf) {
        if (ra == kForceLabelCall) {  // Tekken Force enemy label: its anchor is a projected (Hor+ correct) position
            const std::uint64_t f = ps2::frame_count();
            g_label_built[f % kRing].store(f + 1, std::memory_order_relaxed);
        }
        return true;
    }
    if (pc == kTextString) {
        const std::uint32_t e = c.r[18].w[0];  // s2: string entry, anchor x (pixels) in the halfword at +2
        const std::uint32_t a = e + 2;  // entries are halfword aligned
        const std::int32_t x = static_cast<std::int16_t>((ps2::ld32(a & ~3u) >> (8 * (a & 3u))) & 0xFFFFu);
        g_text_anchor = (x + 0x6C0) << 4;
        return true;
    }
    if (pc == kRectGlyphEdges) {
        if (g_wide && g_hud && stage_now()) {  // s4 / s1: left / right edge of a rect-font glyph, GS X (12.4)
            const bool anchored = built_recently(g_label_built);
            for (int r : {20, 17}) {
                const std::int32_t x0 = static_cast<std::int32_t>(c.r[r].w[0]);
                c.r[r].sd[0] = anchored ? compress_about(x0, g_text_anchor) : compress_x(x0);
            }
            (anchored ? g_counters.hud_anchored_glyphs : g_counters.hud_glyphs)++;
        }
        return true;
    }
    if (pc == kIconQueued) {
        if (g_wide && g_hud && stage_now()) {  // same mapping as the rect-font glyphs around them
            const std::uint32_t caller = ps2::ld32(c.r[29].w[0] + 0x50u);  // saved ra
            if (caller == kIconCallA || caller == kIconCallB) {
                const bool anchored = built_recently(g_label_built);
                for (std::uint32_t a : {c.r[16].w[0], c.r[18].w[0] + 0x10u}) {
                    const std::int32_t x = static_cast<std::int32_t>(ps2::ld32(a));
                    ps2::st32(a, static_cast<std::uint32_t>(anchored ? compress_about(x, g_text_anchor) : compress_x(x)));
                }
                g_counters.hud_icons++;
            }
        }
        return true;
    }
    if (pc == kLayoutPass) {  // a1: the pass camera's projection
        g_layout_pass = c.r[5].w[0] == kLayoutCamera;
        return true;
    }
    if (pc == kLayoutSpriteOut || pc == kLayoutStripsOut) {
        if (g_wide && g_hud && g_layout_pass && stage_now()) {
            const std::uint32_t sp = c.r[29].w[0];
            auto squeeze = [](std::uint32_t a) {  // PACKED XYZ: X in the low 16 bits of the first word
                const std::uint32_t v = ps2::ld32(a);
                ps2::st32(a, (v & 0xFFFF0000u) | static_cast<std::uint32_t>(compress_x(static_cast<std::int32_t>(v & 0xFFFFu)) & 0xFFFF));
            };
            if (pc == kLayoutSpriteOut && ps2::ld32(sp + 0x60u) == kLayoutSpriteRa) {
                const std::uint32_t pk = c.r[16].w[0];
                squeeze(pk + 0x40u);
                squeeze(pk + 0x60u);
                g_counters.hud_layout_vertices += 2;
            } else if (pc == kLayoutStripsOut && ps2::ld32(sp + 0x90u) == kLayoutStripsRa) {
                const std::uint32_t pk = c.r[18].w[0] + 0x20u, n = c.r[19].w[0];
                for (std::uint32_t k = 0; k < n; ++k) {
                    squeeze(pk + k * 0x50u + 0x20u);
                    squeeze(pk + k * 0x50u + 0x40u);
                }
                g_counters.hud_layout_vertices += 2 * n;
            }
        }
        return true;
    }
    if (pc == kModelSideTest) {
        if (g_wide && g_rfix && g_last_widened) {
            const std::uint32_t a = c.r[29].w[0];  // the renderer's own stack copy: |x| at +0
            std::uint32_t bits = ps2::ld32(a);
            float x;
            std::memcpy(&x, &bits, 4);
            x *= 0.75f;
            std::memcpy(&bits, &x, 4);
            ps2::st32(a, bits);
            g_counters.model_tests_widened++;
        }
        return true;
    }
    if (pc == kRenderPlanes) {
        g_counters.render_planes++;
        if (g_wide && g_rfix && g_last_widened && ra == kRenderPlanesCaller) {
            set(c, 13, get(c, 13) * (4.0f / 3.0f));
            g_counters.render_planes_widened++;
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
    g_builds = std::getenv("T4_WIDE_BUILDS") != nullptr;
    if (const char *v = std::getenv("T4_WIDE_RFIX")) g_rfix = std::atoi(v) != 0;
    if (const char *v = std::getenv("T4_WIDE_HUD")) g_hud = std::atoi(v) != 0;
    ps2::set_probe_handler(handler);
}

bool wide_enabled() { return g_wide; }

bool wide_picture(std::uint64_t v) {
    if (!g_wide || v < 3) return false;
    for (std::uint64_t f : {v - 2, v - 3})
        if (g_stage_built[f % kRing].load(std::memory_order_acquire) == f + 1) return true;
    return false;
}
const WideCounters &wide_counters() { return g_counters; }

}  // namespace t4
