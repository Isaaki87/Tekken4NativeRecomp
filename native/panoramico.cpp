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
// v0.3.0 (RENACIMIENTO DE ACERO F1):
//   - spectators: 0x00201980 (only callers: 0x001BA1FC, 0x001BA27C, 0x001BAB68, 0x001BAE74, all of them deciding which
//     people of the stage are visible) tests a sphere against the 4:3 planes in 0x00201790 (its only callee use). At
//     0x002017FC the |x| in that routine's own stack copy is scaled by 3/4, as in 0x001812FC. The planes stay 4:3.
//   - the same test of the model renderer (0x001812FC) gets a margin (kModelSideScale), 16:9 only.
//   - polygon 2D layout objects (the fill of the Tekken Force life bar): their GIF packet X is compressed like the sprites'.
//   - frozen stage pictures: when the game stops drawing the stage and fades the last picture out (0x002515B0 draws only
//     its fade rectangle), the picture is still the 16:9 one and stays shown at 16:9 until the fade ends (wide_picture()).
#include "panoramico.hpp"

#include "ironcheats/t4_cheats.hpp"

#include "ps2/generated.hpp"
#include "ps2/memory.hpp"
#include "ps2/system.hpp"

#include <vector>
#include <algorithm>
#include <deque>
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
// v0.3.0: the other seven emitters of the 2D layout dispatcher 0x236998 (triangles and quads, flat / shaded / textured).
// Each is probed once its packet (s0) is filled and before it is sent; `ra` = its call site, read from the saved ra at
// sp + ra_at; `x` = offsets of the vertices' XYZ in the packet.
struct LayoutPoly {
    std::uint32_t pc, ra, ra_at;
    std::uint32_t x[4];
    int n;
};
constexpr LayoutPoly kLayoutPolys[] = {
    {0x001D7C68u, 0x00236D54u, 80, {0x30, 0x40, 0x50, 0}, 3},     {0x001D7F98u, 0x00236F2Cu, 128, {0x40, 0x60, 0x80, 0}, 3},
    {0x001D82B8u, 0x00236D90u, 112, {0x30, 0x50, 0x70, 0}, 3},    {0x001D8604u, 0x00236F80u, 144, {0x40, 0x70, 0xA0, 0}, 3},
    {0x001D8978u, 0x00236E34u, 96, {0x30, 0x40, 0x50, 0x60}, 4},  {0x001D8D1Cu, 0x00237040u, 144, {0x40, 0x60, 0x80, 0xA0}, 4},
    {0x001D90C0u, 0x00236E78u, 144, {0x30, 0x50, 0x70, 0x90}, 4},
};
// v0.3.0: 3/4 for 16:9 and another 3/4 of margin: some wall pieces have a bounding sphere smaller than themselves and
// dropped out while still in view (Laboratory; the game does the same at its own 4:3 edge, left as it is).
constexpr float kModelSideScale = 0.5625f;
constexpr std::uint32_t kPeopleSideTest = 0x002017FCu;  // v0.3.0: sphere test of the stage's people, |x| at sp + 0
// v0.3.0: the game's full-screen fade rectangle (opacity, 0..128, as a float at 0x01CE8D94)
constexpr std::uint32_t kFade = 0x002515B0u, kFadeOpacity = 0x01CE8D94u;
constexpr std::size_t kRing = 256;
std::atomic<std::uint64_t> g_stage_built[kRing];  // [f % kRing] = f + 1 when the stage camera built in guest frame f
std::atomic<std::uint64_t> g_frozen[kRing];  // v0.3.0: [f % kRing] = f + 1: frame f only faded out the last stage picture
float g_fade_opacity = 0.0f;                 // opacity of the last fade rectangle drawn
std::uint64_t g_fade_frame = ~0ull;          // and its frame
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

bool stage_now() { return built_recently(g_stage_built) || built_recently(g_frozen); }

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

// v0.3.0: the simulation must not notice the people that only 16:9 shows. Drawing a person starts particle effects
// (0x0025C974 -> 0x0023CAF8), and those, run later by 0x002340E8 and able to start others, take numbers from rand(), the
// generator the fighters use too: one more person in view would change the fight. So the 4:3 outcome is kept beside the game's own: the same sphere test with the original
// |x|, the same hand-out of detailed-model slots (0x001BAA18) and the same on-screen test of the joints (0x0025B690, which
// works on the widened projection). What a person outside that outcome draws from the
// generator is given back afterwards, its effects stay out of the round's recording (the replay would run them as its own) and everyone inside it has the slot 4:3 would have given.
constexpr std::uint32_t kPeopleSetup = 0x001BA300;     // people of a stage created
constexpr std::uint32_t kPersonFlag = 0x001BA0C8;      // a0: person whose in-view flag is about to be worked out
constexpr std::uint32_t kPersonFade = 0x0025C7E8;      // s1: person, their fade by distance is done
constexpr std::uint32_t kPosedWithFade = 0x0025C6E0;   // return address of 0x0025B690 in that loop
constexpr std::uint32_t kPersonAnim = 0x001A6508;      // a0: person, animation it goes on with (end of the step)
constexpr std::uint32_t kPersonSeenA = 0x0026163C;     // a0: person; v0: out of view? asked by the simulation
constexpr std::uint32_t kPersonSeenB = 0x00261648;     // a0: person; v0: has a slot? asked by the simulation
constexpr std::uint32_t kPersonSeenC = 0x00254B60;     // a1: person; v0: joints on screen? asked by their AI
constexpr std::uint32_t kPersonSeenD = 0x0025667C;     // s0+C0: person; v1: the same
constexpr std::uint32_t kPersonEffects = 0x0025C8DC;   // s0: person; f20: their fade, effects of the drawing if it is 1
constexpr std::uint32_t kPersonUpdate = 0x001A2740;    // a0: person (or fighter), entry of its update
constexpr std::uint32_t kPersonFlagDone = 0x001BA2B0;  // s0: person, v0: leave out this frame's update
constexpr std::uint32_t kPersonPose = 0x0025B690;      // a0: person whose pose is about to be worked out (it also moves them)
constexpr std::uint32_t kPersonPosed = 0x0025BB48;
constexpr std::uint32_t kSimulate = 0x00196D04;        // main loop: the simulation step runs between these two
constexpr std::uint32_t kSimulated = 0x00196DF0;
constexpr std::uint32_t kPersonJoints = 0x0025BB1C;    // s2: person, v0: some joint is on screen
constexpr std::uint32_t kPeopleSlotsDone = 0x001BB09C; // end of the slot hand-out
constexpr std::uint32_t kPersonDraw = 0x0025C898;      // s0: person about to be drawn
constexpr std::uint32_t kPersonDrawn = 0x0025C984;
constexpr std::uint32_t kEffectQueued = 0x00234004;    // a2: effect just allocated
constexpr std::uint32_t kEffectRun = 0x002342A8;       // s0: effect
constexpr std::uint32_t kEffectDone = 0x002342B0;
constexpr std::uint32_t kEffectRecord = 0x00269D78;    // recorder of effects for the replay: branch on "recording" (v1 == v0)
constexpr std::uint32_t kRandState = 0x003059D4;       // -> C library state, seed at +88
struct Person {
    std::uint32_t p;
    bool narrow = true;       // last test for the slots
    bool tested = false;      // in this hand-out
    bool prev = false, cur = false, slot = false;  // as in the game's +4, +8, +12
    bool known = false;
    bool flag_out = false;    // 4:3 would have flagged it out of view
    bool held = false;        // and would not have updated it either
    bool joints_out = false;  // 4:3 would have found all its joints off screen
    bool joints_known = false, joints_in = false;  // last on-screen result 4:3 would have
    // Second copy of the person, for the screen: from the moment 16:9 sees them and 4:3 does not, until 16:9 loses them.
    bool copy = false, on_screen = false;  // on_screen: the copy is the one in guest memory (never while the game simulates)
    bool posed = false;                    // in this step
    std::uint32_t copy_flag = 0, copy_joints = 0;
    std::vector<std::uint8_t> narrow_state, wide_state;
};
std::deque<Person> g_people;
std::vector<std::uint32_t> g_extra_effects;
bool g_drawing_extra = false;
std::uint32_t g_seed_draw = 0, g_seed_effect = 0;
bool g_effect_extra = false;
constexpr std::uint32_t kPersonBytes = 0xF0Cu;
std::uint32_t g_effects_of = 0;
bool g_copy_run = false;  // the game's own routine is working on a copy
std::uint32_t g_posing = 0;
bool g_poses_ran = false;

Person &person(std::uint32_t p) {
    for (Person &q : g_people)
        if (q.p == p) return q;
    g_people.push_back({p});
    return g_people.back();
}
std::uint32_t rand_seed() { return ps2::ld32(ps2::ld32(kRandState) + 88u); }
void set_rand_seed(std::uint32_t v) { ps2::st32(ps2::ld32(kRandState) + 88u, v); }

// The side test the game is about to do, with |x| as it is now.
bool side_visible(ps2::Cpu &c) {
    auto ld = [](std::uint32_t a) { const std::uint32_t b = ps2::ld32(a); float f; std::memcpy(&f, &b, 4); return f; };
    const std::uint32_t planes = c.r[3].w[0], sp = c.r[29].w[0];
    volatile float d = ld(planes + 0x150u) * ld(sp);
    d = d + ld(planes + 0x154u) * ld(sp + 4u);
    d = d + ld(planes + 0x158u) * ld(sp + 8u);
    return !(d < -get(c, 12));
}

void people_test(ps2::Cpu &c, bool narrow) {
    const std::uint32_t from = ps2::ld32(c.r[29].w[0] + 0x20u);  // return address of 0x00201980
    const std::uint32_t p = c.r[16].w[0];
    if (from == 0x001BA204u || from == 0x001BA284u) {
        Person &q = person(p);
        q.flag_out = !narrow;
        q.held = !narrow && from == 0x001BA204u && ps2::ld32(p + 0x4Cu) != 5;
    } else if (from == 0x001BAB70u || from == 0x001BAE7Cu) {
        const std::uint32_t d = ps2::ld32(p + 0xF0Cu);  // +4 already holds the previous +8; slots not touched yet
        Person &q = person(p);
        q.prev = ps2::ld32(d + 4u) != 0 && (!q.known || q.cur);
        q.slot = ps2::ld32(d + 12u) != 0 && (!q.known || q.slot);
        q.narrow = narrow;
        q.tested = q.known = true;
    }
}

void people_slots(ps2::Cpu &c) {
    const std::uint32_t gp = c.r[28].w[0];
    for (const bool second : {false, true}) {
        const std::int32_t quota = static_cast<std::int32_t>(ps2::ld32(gp - (second ? 0x6A84u : 0x6A88u)));
        std::vector<Person *> in;
        for (Person &q : g_people) {
            const std::uint32_t kind = ps2::ld32(q.p + 0x4Cu);
            if (q.tested && (kind == 1 || kind == 2) == second) in.push_back(&q);
        }
        std::sort(in.begin(), in.end(), [](const Person *a, const Person *b) { return a->p < b->p; });
        std::int32_t n = 0;
        for (Person *q : in) {
            q->cur = q->narrow && ps2::ld32(ps2::ld32(q->p + 0xF0Cu) + 8u) != 0;
            if (n < quota && q->prev && q->cur && q->slot) ++n;
            if (!q->cur) q->slot = false;
        }
        for (Person *q : in) {
            if (n >= quota) break;
            if (!q->prev && q->cur && !q->slot) q->slot = true, ++n;
        }
        std::int32_t used = 0;
        for (Person *q : in) {
            const std::uint32_t a = ps2::ld32(q->p + 0xF0Cu) + 12u;
            if (q->slot && !ps2::ld32(a)) {
                ps2::st32(a, 1u);
                g_counters.people_slots_given++;
            }
            used += ps2::ld32(a) != 0;
        }
        if (!in.empty() && used > quota) g_counters.people_over_quota++;
    }
    for (Person &q : g_people) {
        if (!q.tested) q.known = false;
        q.tested = false;
    }
}

bool stage_underground() { return ps2::ld32(0x0035A45Cu) == 8; }  // what 0x00197B98 returns

// The joint loop of 0x0025B690 with the horizontal position 4:3 would give (screen centre 2048).
bool joints_visible(ps2::Cpu &c) {
    auto ld = [](std::uint32_t a) { const std::uint32_t b = ps2::ld32(a); float f; std::memcpy(&f, &b, 4); return f; };
    const std::uint32_t m = ps2::ld32(c.r[16].w[0] + 0x28u);
    for (std::uint32_t k = 2; k < 18; ++k) {
        if (ps2::ld32(0x0032CEE0u + 4u * (k - 2u)) != 0x0025BA90u) continue;  // joints the game leaves out
        const std::uint32_t j = m + k * 0x70u;
        const float w = ld(j + 0x3Cu);
        if (w + get(c, 5) < 0.0f) continue;
        const float x = 2048.0f + (ld(j + 0x30u) / w - 2048.0f) * (4.0f / 3.0f), y = ld(j + 0x34u) / w;
        if (x > get(c, 9) && x < get(c, 8) && y > get(c, 7) && y < get(c, 6)) return true;
    }
    return false;
}

// 4:3 would not have worked out this person's pose (nor moved them with it).
bool pose_extra(const Person &q) { return (q.flag_out || (q.known && !q.slot)) && !stage_underground(); }

// What updating and posing a person writes: the person, and their joints (the fighters are tested against them) with the
// last root position in the block at +F0C behind them. Not that block's flags and pointers.
template <class G> void person_state(std::uint32_t p, G g) {
    const std::uint32_t d = ps2::ld32(p + 0xF0Cu), joints = ps2::ld32(d + 0x1Cu);
    if (p + kPersonBytes > ps2::kRamSize || d + 0x80u > ps2::kRamSize) return;
    g(p, kPersonBytes);
    if (joints < d && d - joints <= 0x2000u) g(joints, d - joints);
    g(d + 0x40u, 0x40u);
}
void grab(std::uint32_t p, std::vector<std::uint8_t> &v) {
    v.clear();
    person_state(p, [&](std::uint32_t a, std::uint32_t n) { v.insert(v.end(), ps2::g_ram + a, ps2::g_ram + a + n); });
}
void put(std::uint32_t p, const std::vector<std::uint8_t> &v) {
    std::size_t at = 0;
    person_state(p, [&](std::uint32_t a, std::uint32_t n) {
        if (at + n <= v.size()) std::memcpy(ps2::g_ram + a, v.data() + at, n);
        at += n;
    });
}
void copy_in(Person &q) {
    grab(q.p, q.narrow_state);
    put(q.p, q.wide_state);
}
void copy_out(Person &q) {
    grab(q.p, q.wide_state);
    put(q.p, q.narrow_state);
}

// Runs the routine at `pc` with the arguments in `c` on the person's copy. It costs the guest no cycles, and the random
// numbers it takes are given back.
void run_copy(const ps2::Cpu &c, std::uint32_t pc, Person &q) {
    static ps2::Cpu t;
    t = c;
    t.budget = 0x3FFFFFFF;
    const std::uint32_t d = ps2::ld32(q.p + 0xF0Cu), seed = rand_seed(), near_fade = ps2::ld32(d + 0x4Cu);
    static std::uint8_t stack[0x4000], scratchpad[ps2::kScratchpadSize];  // what the routine leaves behind is not to be seen
    const std::uint32_t below = c.r[29].w[0] - sizeof stack;
    if (below >= ps2::kRamSize) return;
    std::memcpy(stack, ps2::g_ram + below, sizeof stack);
    std::memcpy(scratchpad, ps2::g_spr, sizeof scratchpad);
    // Its global variables: the small ones around gp, and the last result of the ground test.
    constexpr std::uint32_t kGlobals = 0x00357270u, kGround = 0x002D9D90u;
    static std::uint8_t globals[0x9000], ground[0x20];
    std::memcpy(globals, ps2::g_ram + kGlobals, sizeof globals);
    std::memcpy(ground, ps2::g_ram + kGround, sizeof ground);
    std::uint32_t flags[16];
    for (std::uint32_t k = 0; k < 16; ++k) flags[k] = ps2::ld32(d + 4u * k);
    copy_in(q);
    if (pc == kPersonPose && c.r[31].w[0] != kPosedWithFade) ps2::st32(d + 0x4Cu, near_fade);
    if (pc == kPersonAnim) {  // as the callers of that routine do: last frame and last animation
        const std::uint32_t f = ps2::ld32(q.p + 0x94u);
        ps2::st32(q.p + 0x94u, (f & 0xFFFFu) | f << 16);
        ps2::st32(q.p + 0x5Cu, ps2::ld32(q.p + 0xB8u));
    }
    g_copy_run = true;
    ps2::call(t, pc, 0);
    while (t.pc != c.r[31].w[0] && !(t.pc & ps2::kUnwind)) ps2::call(t, t.pc, 0);
    g_copy_run = false;
    if (pc == kPersonUpdate) q.copy_flag = ps2::ld32(d);
    if (pc == kPersonPose) q.copy_joints = ps2::ld32(d + 0x10u);
    copy_out(q);
    for (std::uint32_t k = 0; k < 16; ++k) ps2::st32(d + 4u * k, flags[k]);
    set_rand_seed(seed);
    std::memcpy(ps2::g_ram + kGlobals, globals, sizeof globals);
    std::memcpy(ps2::g_ram + kGround, ground, sizeof ground);
    std::memcpy(ps2::g_ram + below, stack, sizeof stack);
    std::memcpy(ps2::g_spr, scratchpad, sizeof scratchpad);
    g_counters.people_copy_runs++;
}

bool person_extra(std::uint32_t p) {
    for (const Person &q : g_people)
        if (q.p == p) return q.flag_out || q.joints_out || (q.known && !q.slot);
    return false;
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
    for (const LayoutPoly &p : kLayoutPolys) {
        if (pc != p.pc) continue;
        if (g_wide && g_hud && g_layout_pass && stage_now() && ps2::ld32(c.r[29].w[0] + p.ra_at) == p.ra) {
            for (int k = 0; k < p.n; ++k) {
                const std::uint32_t a = c.r[16].w[0] + p.x[k];
                const std::uint32_t v = ps2::ld32(a);
                ps2::st32(a, (v & 0xFFFF0000u) | static_cast<std::uint32_t>(compress_x(static_cast<std::int32_t>(v & 0xFFFFu)) & 0xFFFF));
                g_counters.hud_polygon_vertices++;
            }
        }
        return true;
    }
    if (pc == kFade) {
        // A frame that draws the fade but not the stage, right after a stage picture (or another such frame), leaves that
        // picture on screen while the opacity rises; at full opacity nothing of it is left and the hold ends.
        const std::uint64_t f = ps2::frame_count();
        const std::uint32_t bits = ps2::ld32(kFadeOpacity);
        float o;
        std::memcpy(&o, &bits, 4);
        const bool rising = g_fade_frame + 1 != f || o >= g_fade_opacity;
        if (f >= 1 && rising && o < 128.0f && g_stage_built[f % kRing].load(std::memory_order_relaxed) != f + 1 &&
            (g_stage_built[(f - 1) % kRing].load(std::memory_order_relaxed) == f ||
             g_frozen[(f - 1) % kRing].load(std::memory_order_relaxed) == f)) {
            g_frozen[f % kRing].store(f + 1, std::memory_order_release);
            g_counters.frozen_frames++;
        }
        if (g_builds) std::fprintf(stderr, "[wide] fade frame %llu opacity %g\n", static_cast<unsigned long long>(f), o);
        g_fade_opacity = o;
        g_fade_frame = f;
        return true;
    }
    if (pc == kModelSideTest || pc == kPeopleSideTest) {
        if (g_wide && g_rfix && g_last_widened) {
            if (pc == kPeopleSideTest && !g_copy_run) people_test(c, side_visible(c));
            const std::uint32_t a = c.r[29].w[0];  // the renderer's own stack copy: |x| at +0
            std::uint32_t bits = ps2::ld32(a);
            float x;
            std::memcpy(&x, &bits, 4);
            x *= pc == kModelSideTest ? kModelSideScale : 0.75f;
            std::memcpy(&bits, &x, 4);
            ps2::st32(a, bits);
            (pc == kModelSideTest ? g_counters.model_tests_widened : g_counters.people_tests_widened)++;
        }
        return true;
    }
    if (pc == kPeopleSetup) {
        g_people.clear();
        return true;
    }
    if (pc == kPersonUpdate || pc == kPersonAnim) {
        if (!g_wide || !g_rfix || g_copy_run) return true;
        for (Person &q : g_people)
            if (q.copy && q.p == c.r[4].w[0]) {
                run_copy(c, pc, q);
                break;
            }
        return true;
    }
    if (pc == kPersonFlag) {
        if (!g_copy_run && g_wide && g_rfix) person(c.r[4].w[0]).flag_out = person(c.r[4].w[0]).held = false;
        return true;
    }
    if (pc == kPersonFlagDone) {
        // The game does not update the people it finds out of view. Neither does this one, so that they are where 4:3 has
        // them when it finds them again; what is drawn meanwhile is their copy. The Underground's people stay put and
        // start no effects: they need none of this.
        if (g_wide && g_rfix && !g_copy_run && !stage_underground()) {
            Person &q = person(c.r[16].w[0]);
            if (q.flag_out && q.copy) ps2::st32(ps2::ld32(q.p + 0xF0Cu), q.copy_flag);
            if (q.held) {
                c.r[2].sd[0] = 1;
                g_counters.people_held++;
            }
        }
        return true;
    }
    if (pc == kPersonJoints) {
        if (!g_copy_run && g_wide && g_rfix) {
            Person &q = person(c.r[18].w[0]);
            const bool in = c.r[2].w[0] != 0;
            if (!pose_extra(q) || !q.joints_known) q.joints_in = in && (!g_last_widened || joints_visible(c));
            q.joints_known = true;
            q.joints_out = in && !q.joints_in;
        }
        return true;
    }
    if (pc == kPersonPose) {
        if (g_copy_run) return true;
        g_posing = 0;
        if (!g_wide || !g_rfix) return true;
        g_poses_ran = true;
        Person &q = person(c.r[4].w[0]);
        const bool extra = pose_extra(q);
        if (extra && !q.copy) {
            q.copy = true;
            grab(q.p, q.wide_state);
        }
        if (!q.copy) return true;
        q.posed = true;
        if (extra) {  // the pose the game is about to work out is only for the copy
            const std::uint32_t d = ps2::ld32(q.p + 0xF0Cu), near_fade = ps2::ld32(d + 0x4Cu);
            copy_in(q);
            if (ra != kPosedWithFade) ps2::st32(d + 0x4Cu, near_fade);
            g_posing = q.p;
        } else {
            run_copy(c, pc, q);
        }
        return true;
    }
    if (pc == kPersonPosed) {
        if (!g_posing || g_copy_run) return true;
        Person &q = person(g_posing);
        q.copy_joints = ps2::ld32(ps2::ld32(q.p + 0xF0Cu) + 0x10u);
        copy_out(q);
        g_posing = 0;
        g_counters.people_poses_kept_apart++;
        return true;
    }
    if (pc == kPersonFade) {
        // The game fades out who stands between the camera and the fighters, or far away, by the depth of their joints: it
        // has just done it with the 4:3 ones. The same, 0x0025C6E0, for the copy.
        if (!g_wide || !g_rfix) return true;
        for (Person &q : g_people) {
            if (q.p != c.r[17].w[0] || !q.copy || !q.posed) continue;
            copy_in(q);
            auto ld = [](std::uint32_t a) { const std::uint32_t b = ps2::ld32(a); float f; std::memcpy(&f, &b, 4); return f; };
            const std::uint32_t d = ps2::ld32(q.p + 0xF0Cu);
            const float w = ld(ps2::ld32(d + 0x28u) + 0x50Cu), from = get(c, 20), nearest = get(c, 21), to = get(c, 22);
            float v = 1.0f;
            if (w < nearest) {
                const float goal = w < 4000.0f ? 0.0f : 0.5f, now = ld(d + 0x4Cu);
                v = c.r[21].w[0] ? goal : now + std::clamp(goal - now, -0.0625f, 0.0625f);
            } else if (from < w) {
                v = std::clamp(1.0f - (w - from) / (to - from), 0.0f, 1.0f);
            }
            std::uint32_t bits;
            std::memcpy(&bits, &v, 4);
            ps2::st32(d + 0x4Cu, bits);
            copy_out(q);
            if (pose_extra(q)) ps2::st32(d + 0x10u, v < 0.0078125f ? 0u : q.copy_joints);
            break;
        }
        return true;
    }
    if (pc == kSimulate) {
        g_poses_ran = false;
        for (Person &q : g_people) {
            q.posed = false;
            if (q.on_screen) copy_out(q);
            q.on_screen = false;
        }
        return true;
    }
    if (pc == kSimulated) {
        for (Person &q : g_people) {
            // Paused, the stage is still drawn and the copies wait; once it is not, that memory may be somebody else's.
            if (!g_wide || !g_rfix || !stage_now() || (g_poses_ran && !q.posed)) q.copy = false;
            if (!q.copy) continue;
            copy_in(q);
            q.on_screen = true;
        }
        return true;
    }
    if (pc == kPeopleSlotsDone) {
        if (g_wide && g_rfix) people_slots(c);
        return true;
    }
    if (pc == kPersonSeenA || pc == kPersonSeenB) {
        if (g_wide && g_rfix)
            for (const Person &q : g_people) {
                if (q.p != c.r[4].w[0]) continue;
                if (pc == kPersonSeenA && q.flag_out && c.r[2].w[0] == 0) c.r[2].sd[0] = 2;
                if (pc == kPersonSeenB && q.known) c.r[2].sd[0] = q.slot;
                break;
            }
        return true;
    }
    if (pc == kPersonSeenC) {
        if (g_wide && g_rfix && person_extra(c.r[5].w[0])) c.r[2].sd[0] = 0;
        return true;
    }
    if (pc == kPersonSeenD) {
        if (g_wide && g_rfix && person_extra(ps2::ld32(c.r[16].w[0] + 0xC0u))) c.r[3].sd[0] = 0;
        return true;
    }
    if (pc == kPersonEffects) {  // of someone 4:3 sees too: those 4:3 starts
        for (Person &q : g_people)
            if (q.p == c.r[16].w[0] && q.on_screen && !g_drawing_extra) {
                copy_out(q);
                g_effects_of = q.p;
                const std::uint32_t fade = ps2::ld32(ps2::ld32(q.p + 0xF0Cu) + 0x4Cu);
                float v;
                std::memcpy(&v, &fade, 4);
                set(c, 20, v);
            }
        return true;
    }
    if (pc == kPersonDraw) {
        g_drawing_extra = g_wide && g_rfix && person_extra(c.r[16].w[0]);
        if (g_drawing_extra) g_seed_draw = rand_seed();
        return true;
    }
    if (pc == kPersonDrawn) {
        if (g_effects_of) copy_in(person(g_effects_of));
        g_effects_of = 0;
        if (g_drawing_extra) set_rand_seed(g_seed_draw), g_counters.people_extra_drawn++;
        g_drawing_extra = false;
        return true;
    }
    if (pc == kEffectQueued) {
        if (!g_wide) return true;
        std::erase(g_extra_effects, c.r[6].w[0]);  // reused slot
        if (g_drawing_extra || g_effect_extra || g_copy_run) g_extra_effects.push_back(c.r[6].w[0]);
        return true;
    }
    if (pc == kEffectRecord) {
        if (g_drawing_extra || g_effect_extra) c.r[3].sd[0] = 0;
        return true;
    }
    if (pc == kEffectRun) {
        g_effect_extra = std::find(g_extra_effects.begin(), g_extra_effects.end(), c.r[16].w[0]) != g_extra_effects.end();
        if (g_effect_extra) g_seed_effect = rand_seed();
        return true;
    }
    if (pc == kEffectDone) {
        if (g_effect_extra) set_rand_seed(g_seed_effect), g_counters.people_extra_effects++;
        g_effect_extra = false;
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
    return cheat_probe(c, pc);  // v0.3.0 F4: the points of IronCheats, or not ours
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
        if (g_stage_built[f % kRing].load(std::memory_order_acquire) == f + 1 ||
            g_frozen[f % kRing].load(std::memory_order_acquire) == f + 1)
            return true;
    return false;
}
const WideCounters &wide_counters() { return g_counters; }

}  // namespace t4
