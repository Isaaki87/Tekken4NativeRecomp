// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// Addresses of the Tekken 4 PAL boot executable (SCES-508.78), found in this game's own code (none comes from Tekken 5):
//   fighters   0x002AA0D0 -> {side 1, side 2}; +0x19D: 0 = played by a person, 1 = by the game (0x00198E00, from "has
//              nobody joined this side", 0x00197CF0; the game's own test for the Tekken Force player, 0x0025CB58).
//   0x001A6138 damage routine: s1 = who is hit, v0 = the game's own "no damage" flag (0x00358774, as in Training). Only the
//              subtraction from life (+0x6BC) depends on it; the hit, its reaction and its animation go on.
//   0x001BCDC0 round clock: v0 = the game's own "clock stopped" flag (0x00358780). The match's elapsed time goes on.
//   0x001BE228 Tekken Force clock (0x00358764): v1 = the value about to be stored, one less.
//   0x001EC728 end of 0x001EC6E0, "is this character / costume earned?": s0 = entry of 0x0030F080, s1 = character, v0 = answer.
//              Entries the game never offers have another function (0x001E3010) and are left alone.
//   0x001E0D50 Mode Select: v0 = is Theater open. 0x00210288, 0x00210298 Theater: v0 = is this item open.
//   0x001EC7D4, 0x001EC784 stage select: v0 = are stages 10 / 16 earned.
#include "ironcheats/t4_cheats.hpp"

#include "ironcheats/core/cheats.hpp"
#include "ironcheats/core/saveguard.hpp"
#include "ironcheats/t4_save.hpp"
#include "ps2/memory.hpp"
#include "ps2/system.hpp"

#include <cstdio>
#include <filesystem>
#include <fstream>
#include <iterator>
#include <sstream>

#ifdef _WIN32
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#endif

namespace t4 {
namespace {

namespace fs = std::filesystem;
namespace ic = ironcheats;
namespace save = ironcheats::t4;

constexpr std::uint32_t kDamage = 0x001A6138u, kClock = 0x001BCDC0u, kForceClock = 0x001BE228u, kEarned = 0x001EC728u,
                        kTheaterMode = 0x001E0D50u, kTheaterItem = 0x00210288u, kTheaterEnding = 0x00210298u,
                        kStage10 = 0x001EC7D4u, kStage16 = 0x001EC784u;
constexpr std::uint32_t kFighters = 0x002AA0D0u, kGameMode = 0x002A9878u, kCostumes = 0x0030F080u, kProgress = 0x0036E9B8u;
constexpr std::uint32_t kTekkenForce = 9;

enum Cheat { kLife, kForceLife, kTime, kCharacters, kExtraCostumes, kTheater, kStages, kCheats };
struct Words { const char *es, *en; };
constexpr Words kLabels[kCheats] = {
    {"Vida infinita", "Infinite health"}, {"Vida infinita en Tekken Force", "Infinite health in Tekken Force"}, {"Tiempo infinito", "Infinite time"},
    {"Todos los personajes", "All characters"}, {"Trajes extra", "Extra costumes"}, {"Theater completo", "Full Theater"}, {"Escenarios extra", "Extra stages"}};
constexpr Words kHelp[kCheats] = {
    {"Los golpes no te quitan vida. El rival no cambia; con dos personas, solo protege al jugador 1.", "Hits take no health from you. The rival is unchanged; with two people, only player 1 is protected."},
    {"Los golpes no te quitan vida en Tekken Force. Los enemigos no cambian.", "Hits take no health from you in Tekken Force. Enemies are unchanged."},
    {"El reloj del combate y el de Tekken Force no bajan.", "The fight clock and the Tekken Force clock do not run down."},
    {"Los nueve personajes ocultos se pueden elegir mientras esté activado.", "The nine hidden characters can be chosen while this is on."},
    {"Los trajes extra que da el juego se pueden elegir mientras esté activado.", "The extra costumes the game awards can be chosen while this is on."},
    {"El modo Theater y sus vídeos, mientras esté activado. Los de personajes ocultos necesitan también «Todos los personajes».", "Theater mode and its videos, while this is on. Those of hidden characters also need \"All characters\"."},
    {"Los dos escenarios que se ganan se pueden elegir mientras esté activado.", "The two stages that are earned can be chosen while this is on."}};

ic::CheatInfo info(int i, const char *id, ic::Scope scope) { return {id, kLabels[i].es, kHelp[i].es, ic::Kind::toggle, scope, 0, 1, 0, {}, false}; }
const std::vector<ic::CheatInfo> &cheats() {
    using ic::Scope;
    static const std::vector<ic::CheatInfo> list = {
        info(kLife, "life", Scope::player1), info(kForceLife, "force_life", Scope::player1), info(kTime, "time", Scope::game),
        info(kCharacters, "characters", Scope::game), info(kExtraCostumes, "costumes", Scope::game), info(kTheater, "theater", Scope::game), info(kStages, "stages", Scope::game)};
    return list;
}

struct Group { const char *id; unsigned bit; Words label; };
constexpr Group kGroups[] = {{"characters", save::kCharacters, {"Todos los personajes", "All characters"}}, {"costumes", save::kCostumes, {"Trajes extra", "Extra costumes"}},
                             {"theater", save::kTheater, {"Theater completo", "Full Theater"}}, {"stages", save::kStages, {"Escenarios extra", "Extra stages"}}};

bool g_on[kCheats] = {};
std::uint64_t g_acted[kCheats] = {};
bool g_active = false;
ic::SaveGuard g_guard;

std::vector<std::uint8_t> bytes_of(const fs::path &p) {
    std::ifstream in(p, std::ios::binary);
    return {std::istreambuf_iterator<char>(in), std::istreambuf_iterator<char>()};
}
bool whole(const fs::path &p) {
    std::error_code ec;
    return fs::file_size(p, ec) == save::kCardBytes && !ec && save::whole_card(bytes_of(p));
}
// Beside the card, apart from the launcher's own copies (cards/backups, of which it keeps the last few).
fs::path copies_of(const fs::path &card) { return fs::absolute(card).parent_path() / "ironcheats"; }

// One owner per card: the running game (it writes its whole image back) or an order that changes the file.
bool own_card(const fs::path &card) {
#ifdef _WIN32
    std::error_code ec;
    std::wstring name = fs::weakly_canonical(card, ec).wstring();
    CharLowerBuffW(name.data(), static_cast<DWORD>(name.size()));
    std::uint64_t h = 0xcbf29ce484222325ull;
    for (wchar_t w : name) h = (h ^ w) * 0x100000001b3ull;
    wchar_t text[48];
    std::swprintf(text, 48, L"Local\\T4Card-%016llx", static_cast<unsigned long long>(h));
    const HANDLE m = CreateMutexW(nullptr, FALSE, text);  // held until the process ends
    if (m && GetLastError() == ERROR_ALREADY_EXISTS) {
        CloseHandle(m);
        return false;
    }
#else
    (void)card;
#endif
    return true;
}

std::uint32_t protected_fighter() {
    for (int side = 0; side < 2; ++side) {
        const std::uint32_t f = ps2::ld32(kFighters + 4 * side);
        if (f && (ps2::ld32(f + 0x19C) >> 8 & 0xFFu) == 0) return f;  // +0x19D; two people: side 1
    }
    return 0;
}

void answer(ps2::Cpu &c, int cheat, std::uint64_t value) {
    if (c.r[2].d[0] == value) return;
    c.r[2].d[0] = value;
    g_acted[cheat]++;
}

// ---- answers for the launcher -------------------------------------------------------------------------------
std::string json(const std::string &s) {
    std::string out = "\"";
    for (char ch : s) {
        if (ch == '"' || ch == '\\') out += '\\', out += ch;
        else if (static_cast<unsigned char>(ch) < 0x20) out += ' ';
        else out += ch;
    }
    return out + "\"";
}
std::string utf8(const fs::path &p) {
    const auto s = p.u8string();
    return std::string(s.begin(), s.end());
}
std::string words(const Words &w) { return "{\"es\": " + json(w.es) + ", \"en\": " + json(w.en) + "}"; }

std::string describe(const ic::Values &values, const fs::path &file, const fs::path &card) {
    std::string j = "  \"version\": 1,\n  \"file\": " + json(utf8(file)) + ",\n  \"enabled\": " + (values.enabled() ? "true" : "false") + ",\n  \"temporary\": [\n";
    for (int i = 0; i < kCheats; ++i)
        j += "    {\"id\": " + json(cheats()[i].id) + ", \"on\": " + (values.get(i) ? "true" : "false") + ", \"label\": " + words(kLabels[i]) + ", \"help\": " + words(kHelp[i]) + (i + 1 < kCheats ? "},\n" : "}\n");
    save::Progress p{};
    const std::vector<std::uint8_t> raw = bytes_of(card);
    const save::SaveError e = save::read_progress(raw, p);
    const unsigned have = e == save::SaveError::none ? save::unlocked(p) : 0;
    j += "  ],\n  \"permanent\": [\n";
    for (const Group &g : kGroups)
        j += "    {\"id\": " + json(g.id) + ", \"done\": " + (have & g.bit ? "true" : "false") + ", \"label\": " + words(g.label) + (&g + 1 < std::end(kGroups) ? "},\n" : "}\n");
    ic::SaveGuard guard;
    guard.open(card, copies_of(card), whole);
    j += "  ],\n  \"card\": {\"path\": " + json(utf8(card)) + ", \"save\": " + json(save::code(e)) + ", \"message\": " + json(save::message(e)) + "},\n  \"copies\": [";
    bool comma = false;
    for (const std::string &n : guard.backups()) j += std::string(comma ? ", " : "") + json(n), comma = true;
    std::string pending;
    j += "],\n  \"restore_pending\": " + (guard.restore_pending(pending) ? json(pending) : std::string("null")) + "\n";
    return j;
}

std::vector<std::string> split(const std::string &s) {
    std::vector<std::string> out;
    std::istringstream in(s);
    for (std::string part; std::getline(in, part, ',');) out.push_back(part);
    return out;
}

// Copy of the card, change in memory, new file beside it, read back and compared, renamed over the card.
bool unlock(const fs::path &card, unsigned bits, std::string &copy, std::string &code, std::string &error) {
    std::vector<std::uint8_t> raw = bytes_of(card);
    save::Progress p{};
    save::SaveError e = save::read_progress(raw, p);
    if (e != save::SaveError::none) return code = save::code(e), error = save::message(e), false;
    if ((save::unlocked(p) & bits) == bits) return code = "already", true;
    ic::SaveGuard guard;
    guard.open(card, copies_of(card), whole);
    if (!guard.backup(copy, error)) return code = "no_copy", false;
    save::add_unlocks(p, bits);
    if ((e = save::write_progress(raw, p)) != save::SaveError::none) return code = save::code(e), error = save::message(e), false;
    const fs::path next = card.string() + ".unlock";
    std::error_code ec;
    {
        std::ofstream out(next, std::ios::binary | std::ios::trunc);
        out.write(reinterpret_cast<const char *>(raw.data()), static_cast<std::streamsize>(raw.size()));
    }
    save::Progress back{};
    const std::vector<std::uint8_t> written = bytes_of(next);
    bool ok = written == raw && save::read_progress(written, back) == save::SaveError::none && back == p;
    if (ok) fs::rename(next, card, ec), ok = !ec;
    if (!ok) {
        fs::remove(next, ec);
        return code = "write_failed", error = "no se pudo escribir la tarjeta; sigue como estaba", false;
    }
    return code = "ok", true;
}

}  // namespace

void start_cheats(const std::string &file, const std::string &card) {
    if (!card.empty()) {
        std::string note;
        if (own_card(card)) ic::SaveGuard::apply_pending(card, copies_of(card), whole, note);
        else note = "otra copia del juego tiene abierta esta tarjeta";
        if (!note.empty()) std::fprintf(stderr, "[cheats] %s\n", note.c_str());
    }
    if (file.empty()) return;
    ic::Values values(cheats());
    for (const std::string &p : ic::load(file, values).problems) std::fprintf(stderr, "[cheats] %s: %s\n", file.c_str(), p.c_str());
    if (!values.any_active()) return;
    g_active = true;
    std::string on;
    for (int i : values.active()) g_on[i] = true, on += std::string(on.empty() ? "" : ", ") + cheats()[i].id;
    g_guard.hold("cheats");
    ps2::g_options.may_store_memcard = [] { return g_guard.may_store(); };
    std::fprintf(stderr, "[cheats] on: %s. The memory card file is not written in this session\n", on.c_str());
}

bool cheats_active() { return g_active; }

void report_cheats() {
    if (!g_active) return;
    for (int i = 0; i < kCheats; ++i)
        if (g_on[i]) std::fprintf(stderr, "[cheats] %s acted %llu times\n", cheats()[i].id, static_cast<unsigned long long>(g_acted[i]));
    std::fprintf(stderr, "[cheats] card images kept off the disk: %llu\n", static_cast<unsigned long long>(g_guard.held()));
}

bool cheat_probe(ps2::Cpu &c, std::uint32_t pc) {
    switch (pc) {
    case kDamage: {
        const int cheat = ps2::ld32(kGameMode) == kTekkenForce ? kForceLife : kLife;
        if (g_on[cheat] && c.r[17].w[0] == protected_fighter()) answer(c, cheat, 1);
        return true;
    }
    case kClock:
        if (g_on[kTime]) answer(c, kTime, 1);
        return true;
    case kForceClock:
        if (g_on[kTime]) c.r[3].sd[0] = static_cast<std::int32_t>(c.r[3].w[0] + 1u), g_acted[kTime]++;
        return true;
    case kEarned: {
        // The costume's number (0 and 1: the character itself; the rest: extra costumes) is in the entry, at +2.
        const int cheat = (ps2::ld32(kCostumes + 0x1Cu * c.r[16].w[0]) >> 16) < 2 ? kCharacters : kExtraCostumes;
        // An extra costume of a hidden character must not make the character available by itself: the character first.
        const std::uint32_t who = c.r[17].w[0], earned = kProgress + 0x60 + who;
        const bool available = who == 7 || who == 8 || g_on[kCharacters] || (ps2::ld32(earned & ~3u) >> 8 * (earned & 3u) & 3u);
        if (g_on[cheat] && (cheat == kCharacters || available)) answer(c, cheat, 1);
        return true;
    }
    case kTheaterMode:
    case kTheaterItem:
    case kTheaterEnding:
        if (g_on[kTheater]) answer(c, kTheater, 1);
        return true;
    case kStage10:
    case kStage16:
        if (g_on[kStages]) answer(c, kStages, 1);
        return true;
    default: return false;
    }
}

int run_command(const std::string &order, const std::string &file, const std::string &card, const char *out) {
    const auto colon = order.find(':');
    const std::string verb = order.substr(0, colon), rest = colon == std::string::npos ? std::string() : order.substr(colon + 1);
    ic::Values values(cheats());
    if (!file.empty()) ic::load(file, values);
    ic::SaveGuard guard;
    guard.open(card, copies_of(card), whole);
    std::string code = "ok", error, copy;
    int result = 0;
    const auto refuse = [&](int r, const char *what, const std::string &text) { result = r, code = what, error = text; };
    const bool touches = verb == "unlock" || verb == "backup" || verb == "restore" || verb == "cancel-restore";
    if (verb == "status") {
    } else if (verb == "set") {
        for (const std::string &part : split(rest)) {
            const auto eq = part.find('=');
            const std::string id = part.substr(0, eq), v = eq == std::string::npos ? std::string() : part.substr(eq + 1);
            const int i = values.index(id.c_str());
            if ((v != "0" && v != "1") || (i < 0 && id != "enabled")) refuse(2, "bad_value", "no se entiende " + part);
            else if (i < 0) values.set_enabled(v == "1");
            else values.set(i, v == "1");
        }
        if (!result && (file.empty() || !ic::save(file, values))) refuse(1, "write_failed", "no se pudo escribir el archivo de trucos");
        if (result) values.reset(), values.set_enabled(false), ic::load(file, values);
    } else if (!touches) {
        refuse(2, "bad_order", "orden desconocida: " + verb);
    } else if (card.empty()) {
        refuse(1, "bad_card", save::message(save::SaveError::bad_card));
    } else if (!own_card(card)) {
        refuse(1, "in_use", "el juego está abierto con esta tarjeta: ciérralo antes");
    } else if (verb == "backup") {
        if (!guard.backup(copy, error)) result = 1, code = "no_copy";
    } else if (verb == "restore") {
        if (!guard.request_restore(rest, error)) result = 1, code = "bad_copy";
    } else if (verb == "cancel-restore") {
        guard.cancel_restore();
    } else {
        unsigned bits = 0;
        for (const std::string &id : split(rest)) {
            unsigned bit = id == "all" ? static_cast<unsigned>(save::kAll) : 0u;
            for (const Group &g : kGroups)
                if (id == g.id) bit = g.bit;
            if (!bit) refuse(2, "bad_value", "no se entiende " + id);
            bits |= bit;
        }
        std::string pending;
        if (!result && !bits) refuse(2, "bad_value", "falta qué desbloquear");
        else if (!result && guard.restore_pending(pending)) refuse(1, "restore_pending", "hay una restauración pendiente: abre el juego una vez o cancélala");
        else if (!result && !unlock(card, bits, copy, code, error)) result = 1;
    }
    std::string j = "{\n  \"ok\": " + std::string(result ? "false" : "true") + ",\n  \"code\": " + json(code) + ",\n  \"error\": " + json(error) + ",\n  \"copy\": " + (copy.empty() ? "null" : json(copy)) + ",\n";
    j += describe(values, file, card) + "}\n";
    if (out && *out) {
        std::ofstream f(out, std::ios::binary | std::ios::trunc);
        f << j;
        if (!f.flush()) result = result ? result : 1;
    } else {
        std::fwrite(j.data(), 1, j.size(), stdout);
        std::fflush(stdout);
    }
    return result;
}

}  // namespace t4
