// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
// IronCheats without the game: the switches and their file, SaveGuard's copies and restore, and the save file on a card
// made here (no game data). Build: clang++ -std=c++20 -I native tests/ironcheats/ironcheats_test.cpp native/ironcheats/core/*.cpp
// native/ironcheats/t4_save.cpp. An argument: a real card, read only, checked against its own ECC and checksum.
#include "ironcheats/core/cheats.hpp"
#include "ironcheats/core/saveguard.hpp"
#include "ironcheats/t4_save.hpp"

#include <cstdio>
#include <cstring>
#include <fstream>
#include <iterator>

namespace {
int g_failed = 0, g_checks = 0;
#define CHECK(x) (++g_checks, (x) ? void() : (++g_failed, void(std::fprintf(stderr, "%s:%d: %s\n", __FILE__, __LINE__, #x))))
using namespace ironcheats;
using namespace ironcheats::t4;
namespace fs = std::filesystem;
using Bytes = std::vector<std::uint8_t>;

void put32(Bytes &c, std::size_t at, std::uint32_t v) { for (int i = 0; i < 4; ++i) c[at + i] = static_cast<std::uint8_t>(v >> 8 * i); }
std::size_t at(std::uint32_t cluster, std::size_t offset) { return (cluster * 2ull + offset / 512) * 528 + offset % 512; }

// A card with the save in clusters that are not consecutive.
Bytes card() {
    Bytes c(kCardBytes, 0);
    std::memcpy(c.data(), "Sony PS2 Memory Card Format 1.2.0.0", 35);
    c[0x28] = 0, c[0x29] = 2, c[0x2A] = 2;
    put32(c, 0x30, 8192), put32(c, 0x34, 41), put32(c, 0x38, 8135), put32(c, 0x3C, 0), put32(c, 0x50, 8);
    for (std::uint32_t i = 0; i < 32; ++i) put32(c, at(8, 4 * i), 9 + i);
    const auto link = [&](std::uint32_t n, std::uint32_t next) { put32(c, at(9 + n / 256, 4 * (n % 256)), next); };
    const auto entry = [&](std::uint32_t cluster, int slot, unsigned mode, std::uint32_t length, std::uint32_t first, const char *name) {
        const std::size_t p = at(41 + cluster, slot * 512u);
        c[p] = mode & 0xFF, c[p + 1] = mode >> 8;
        put32(c, p + 4, length), put32(c, p + 0x10, first);
        std::memcpy(&c[p + 0x40], name, std::strlen(name));
    };
    entry(0, 0, 0x8427, 3, 0, "."), entry(0, 1, 0xA426, 0, 0, ".."), entry(1, 0, 0x8427, 3, 2, "BESCES-50878Tekken-4");
    link(0, 0x80000001u), link(1, 0xFFFFFFFFu);
    entry(2, 0, 0x8427, 0, 0, "."), entry(2, 1, 0xA426, 0, 0, ".."), entry(3, 0, 0x8497, kSaveBytes, 300, "BESCES-50878Tekken-4");
    link(2, 0x80000003u), link(3, 0xFFFFFFFFu);
    for (std::uint32_t i = 0; i < 49; ++i) link(300 + 3 * i, i == 48 ? 0xFFFFFFFFu : 0x80000000u | (303 + 3 * i));
    Bytes plain(kSaveBytes);
    for (std::size_t i = 5; i < plain.size(); ++i) plain[i] = static_cast<std::uint8_t>(i * 7 + i / 251);
    std::fill_n(plain.begin() + kProgressAt, kProgressBytes, std::uint8_t{0});
    plain[1] = kSaveBytes & 0xFF, plain[2] = kSaveBytes >> 8, plain[3] = plain[4] = 0;
    unsigned sum = 0;
    for (std::size_t i = 1; i < plain.size(); ++i) sum += plain[i];
    plain[0] = static_cast<std::uint8_t>(0u - sum);
    for (std::size_t i = 1; i < plain.size(); ++i) plain[i] = static_cast<std::uint8_t>(plain[i] + plain[i - 1] * 5 + 1);
    for (std::size_t i = 0; i < plain.size(); ++i) c[at(41 + 300 + 3 * static_cast<std::uint32_t>(i / 1024), i % 1024)] = plain[i];
    return c;
}

void saves() {
    Bytes c = card();
    Progress p{}, q{};
    CHECK(read_progress(c, p) == SaveError::none && p == Progress{} && unlocked(p) == 0);
    for (unsigned g : {kCharacters, kCostumes, kTheater, kStages}) {  // each group alone gives that group only
        q = {};
        add_unlocks(q, g);
        CHECK(unlocked(q) == g);
    }
    q = {};
    add_unlocks(q, kCostumes);
    CHECK(q[0x67] == 12 && q[0x68] == 4 && q[0x6F] == 0);  // the hidden character's costumes do not come without the character
    q[0x6F] = 3;
    CHECK(unlocked(q) == 0);
    add_unlocks(q, kCostumes);
    CHECK(q[0x6F] == 15 && unlocked(q) == kCostumes);
    p[0] = 0x55, p[0x6B] = 0x10, p[0x32] = 1;  // what the player had is kept
    add_unlocks(p, kAll);
    CHECK(unlocked(p) == kAll && p[0] == 0x55 && p[0x6B] == 0x13 && p[0x32] == 1 && p[0x50] == 0xFF && p[0x51] == 1 && p[0x59] == 4 && p[0x5A] == 1 && p[0x75] == 1);
    const Bytes before = c;
    CHECK(write_progress(c, p) == SaveError::none && read_progress(c, q) == SaveError::none && q == p);
    std::size_t outside = 0;  // only the save's own pages change
    for (std::size_t i = 0; i < c.size(); ++i) {
        const std::size_t cluster = i / 1056;
        if (c[i] != before[i] && (cluster < 341 || (cluster - 341) % 3 || cluster > 341 + 144)) ++outside;
    }
    CHECK(outside == 0);
    Bytes twice = c;
    CHECK(write_progress(twice, p) == SaveError::none && twice == c);
    Bytes bad = card();
    bad[at(341, 700)] ^= 1;
    const Bytes kept = bad;
    CHECK(read_progress(bad, q) == SaveError::bad_save && write_progress(bad, p) == SaveError::bad_save && bad == kept);
    bad = card(), bad[at(42, 0x40)] = 'X';
    CHECK(read_progress(bad, q) == SaveError::no_save);
    bad = card(), put32(bad, at(9 + 300 / 256, 4 * (300 % 256)), 0x8000012Cu);  // a chain that never ends
    CHECK(read_progress(bad, q) == SaveError::bad_save);
    bad = card(), put32(bad, 0x50, 0xFFFFFFFFu);
    CHECK(read_progress(bad, q) != SaveError::none);
    CHECK(read_progress({}, q) == SaveError::bad_card && read_progress(Bytes(kCardBytes, 0xFF), q) == SaveError::bad_card);
}

void switches(const fs::path &dir) {
    const std::vector<CheatInfo> list = {{"life", "", "", Kind::toggle, Scope::player1, 0, 1, 0, {}, false}, {"time", "", "", Kind::toggle, Scope::game, 0, 1, 0, {}, false}};
    Values v(list);
    CHECK(!v.enabled() && !v.any_active());
    CHECK(!load(dir / "none.ini", v).existed && !v.any_active());
    CHECK(v.set(0, 1) && !v.any_active() && !v.set(1, 2));  // one on, the general switch off: nothing
    v.set_enabled(true);
    CHECK(v.any_active() && save(dir / "a.ini", v));
    Values w(list);
    CHECK(load(dir / "a.ini", w).problems.empty() && w.enabled() && w.get(0) == 1 && w.get(1) == 0);
    CHECK(parse("enabled = 1\nlife = 7\nother = 1\ntime = 1\n", w).problems.size() == 2 && w.get(0) == 1 && w.get(1) == 1);
}

void guard(const fs::path &dir) {
    const auto write = [](const fs::path &p, const Bytes &b) { std::ofstream(p, std::ios::binary).write(reinterpret_cast<const char *>(b.data()), static_cast<std::streamsize>(b.size())); };
    const auto read = [](const fs::path &p) { std::ifstream in(p, std::ios::binary); return Bytes(std::istreambuf_iterator<char>(in), std::istreambuf_iterator<char>()); };
    const SaveGuard::Check whole = [&](const fs::path &p) { return whole_card(read(p)); };
    const Bytes one = card();
    Bytes two = one;
    Progress p{};
    add_unlocks(p, kAll);
    write_progress(two, p);
    SaveGuard g;
    std::string name, error, note;
    g.open(dir / "Card1.ps2", dir / "ironcheats", whole);
    CHECK(!g.backup(name, error));  // no card yet
    write(dir / "Card1.ps2", one);
    CHECK(g.backup(name, error) && read(dir / "ironcheats" / name) == one && g.backups().size() == 1);
    write(dir / "Card1.ps2", two);
    CHECK(!g.request_restore("../Card1.ps2", error) && g.request_restore(name, error) && read(dir / "Card1.ps2") == two);
    CHECK(SaveGuard::apply_pending(dir / "Card1.ps2", dir / "ironcheats", whole, note) && !note.empty() && read(dir / "Card1.ps2") == one);
    CHECK(g.backups().size() == 2);  // the replaced card is kept too
    CHECK(g.may_store());
    g.hold("cheats");
    CHECK(!g.may_store() && !g.may_store() && g.held() == 2);
}

void real_card(const char *path) {
    std::ifstream in(path, std::ios::binary);
    const Bytes c{std::istreambuf_iterator<char>(in), std::istreambuf_iterator<char>()};
    Bytes d = c;
    Progress p{};
    CHECK(read_progress(c, p) == SaveError::none);
    CHECK(write_progress(d, p) == SaveError::none && d == c);  // our cipher, checksum and ECC = the game's and the console's
}
}  // namespace

int main(int argc, char **argv) {
    const fs::path dir = fs::temp_directory_path() / "t4_ironcheats_test";
    fs::remove_all(dir);
    fs::create_directories(dir);
    saves();
    switches(dir);
    guard(dir);
    if (argc > 1) real_card(argv[1]);
    fs::remove_all(dir);
    std::printf("ironcheats: %d checks, %d failed\n", g_checks, g_failed);
    return g_failed != 0;
}
