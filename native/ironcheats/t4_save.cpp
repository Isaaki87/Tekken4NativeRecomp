// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
#include "ironcheats/t4_save.hpp"

#include <algorithm>
#include <cstring>

namespace ironcheats::t4 {
namespace {

constexpr std::size_t kPage = 512, kRaw = 528, kCluster = 1024;
constexpr const char *kName = "BESCES-50878Tekken-4";

std::uint32_t u32(const std::uint8_t *p) { return p[0] | p[1] << 8 | p[2] << 16 | static_cast<std::uint32_t>(p[3]) << 24; }
std::uint16_t u16(const std::uint8_t *p) { return static_cast<std::uint16_t>(p[0] | p[1] << 8); }

unsigned parity(unsigned v) {
    v ^= v >> 4, v ^= v >> 2, v ^= v >> 1;
    return v & 1u;
}

// The console's ECC of 128 bytes: column parity, line parity, inverted line parity.
void ecc(const std::uint8_t *data, std::uint8_t *out) {
    static constexpr unsigned kMask[7] = {0x55, 0x33, 0x0F, 0, 0xAA, 0xCC, 0xF0};
    unsigned column = 0x77, line0 = 0x7F, line1 = 0x7F;
    for (unsigned i = 0; i < 128; ++i) {
        for (unsigned b = 0; b < 7; ++b) column ^= parity(data[i] & kMask[b]) << b;
        if (parity(data[i])) line0 ^= ~i, line1 ^= i;
    }
    out[0] = static_cast<std::uint8_t>(column), out[1] = line0 & 0x7F, out[2] = line1 & 0x7F;
}

struct Card {
    const std::vector<std::uint8_t> &raw;
    std::uint32_t clusters = 0, first = 0, root = 0;

    bool cluster(std::uint32_t n, std::uint8_t *out) const {
        if (n >= raw.size() / kRaw / 2) return false;
        for (std::size_t k = 0; k < 2; ++k) std::memcpy(out + k * kPage, raw.data() + (n * 2ull + k) * kRaw, kPage);
        return true;
    }
    bool open() {
        clusters = u32(&raw[0x30]), first = u32(&raw[0x34]), root = u32(&raw[0x3C]);
        return u16(&raw[0x28]) == kPage && u16(&raw[0x2A]) == 2 && clusters <= raw.size() / kRaw / 2;
    }
    // The clusters (absolute) of a chain; empty if it is broken.
    std::vector<std::uint32_t> chain(std::uint32_t at) const {
        std::vector<std::uint32_t> out;
        std::uint8_t page[kCluster];
        while (at != 0x7FFFFFFFu) {
            if (at >= clusters || out.size() > clusters) return {};
            out.push_back(first + at);
            const std::uint32_t fat = at / 256, table = fat / 256;
            if (table >= 32 || !cluster(u32(&raw[0x50 + 4 * table]), page) || !cluster(u32(page + 4 * (fat % 256)), page)) return {};
            const std::uint32_t next = u32(page + 4 * (at % 256));
            if (next == 0xFFFFFFFFu) break;
            if (!(next & 0x80000000u)) return {};
            at = next & 0x7FFFFFFFu;
        }
        return out;
    }
    // The entry `name` of the directory at `at` (`count` entries): its kind bit, length and first cluster.
    bool find(std::uint32_t at, std::uint32_t count, unsigned kind, std::uint32_t &length, std::uint32_t &where) const {
        const auto list = chain(at);
        std::uint8_t page[kCluster];
        for (std::uint32_t i = 0; i < count && i / 2 < list.size(); ++i) {
            if (!cluster(list[i / 2], page)) return false;
            const std::uint8_t *e = page + (i % 2) * 512;
            const unsigned mode = u16(e);
            if ((mode & 0x8000u) && (mode & kind) && std::strncmp(reinterpret_cast<const char *>(e + 0x40), kName, 32) == 0) {
                length = u32(e + 4), where = u32(e + 0x10);
                return true;
            }
        }
        return false;
    }
};

SaveError load(const std::vector<std::uint8_t> &raw, std::vector<std::uint32_t> &list, std::vector<std::uint8_t> &plain) {
    if (!whole_card(raw)) return SaveError::bad_card;
    Card card{raw};
    std::uint8_t page[kCluster];
    if (!card.open() || !card.cluster(card.first + card.root, page)) return SaveError::bad_card;
    std::uint32_t length = 0, at = 0;
    if (!card.find(card.root, u32(page + 4), 0x20, length, at) || !card.find(at, length, 0x10, length, at)) return SaveError::no_save;
    if (length != kSaveBytes) return SaveError::bad_save;
    list = card.chain(at);
    if (list.size() != (kSaveBytes + kCluster - 1) / kCluster) return SaveError::bad_save;
    plain.resize(list.size() * kCluster);
    for (std::size_t i = 0; i < list.size(); ++i)
        if (!card.cluster(list[i], plain.data() + i * kCluster)) return SaveError::bad_save;
    plain.resize(kSaveBytes);
    std::uint8_t before = plain[0], sum = plain[0];
    for (std::size_t i = 1; i < kSaveBytes; ++i) {
        const std::uint8_t stored = plain[i];
        plain[i] = static_cast<std::uint8_t>(stored - (before * 5 + 1));
        before = stored, sum = static_cast<std::uint8_t>(sum + plain[i]);
    }
    return sum == 0 && u32(&plain[1]) == kSaveBytes ? SaveError::none : SaveError::bad_save;
}

// Costumes each character earns: the game's own table of steps (0x0036E9B8 + 0x60 + character, one bit per costume).
struct Mask { std::uint8_t character, bits; };
constexpr Mask kStep[] = {{9, 3}, {15, 3}, {5, 3}, {2, 3}, {12, 3}, {10, 3}, {11, 3}, {13, 3}, {15, 12}, {18, 3}};  // the ninth goes with the eighth step
constexpr Mask kExtra[] = {{7, 12}, {8, 4}};
constexpr Mask kHidden = {15, 12};  // extra costumes of a hidden character: alone they would make the character available
constexpr std::size_t kEndings = 0x48, kSteps = 0x50, kExtras = 0x58, kMasks = 0x60, kTheaterOpen = 0x75;
constexpr std::uint8_t kEndingBits[] = {0xFF, 0xFF, 0x1F}, kStepBits[] = {0xFF, 0x01}, kStageBits[] = {0x00, 0x04, 0x01};  // endings 0..20, steps 0..8, stages 10 and 16

template <class F> void each(unsigned group, F f) {  // f(offset, bits)
    if (group == kCharacters) {
        for (const Mask &m : kStep) f(kMasks + m.character, m.bits);
        for (std::size_t i = 0; i < 2; ++i) f(kSteps + i, kStepBits[i]);
    } else if (group == kCostumes) {
        for (const Mask &m : kExtra) f(kMasks + m.character, m.bits);
    } else if (group == kTheater) {
        f(kTheaterOpen, 1);
        for (std::size_t i = 0; i < 3; ++i) f(kEndings + i, kEndingBits[i]);
    } else if (group == kStages) {
        for (std::size_t i = 1; i < 3; ++i) f(kExtras + i, kStageBits[i]);
    }
}

}  // namespace

const char *code(SaveError e) {
    switch (e) {
    case SaveError::none: return "ok";
    case SaveError::bad_card: return "bad_card";
    case SaveError::no_save: return "no_save";
    default: return "bad_save";
    }
}

const char *message(SaveError e) {
    switch (e) {
    case SaveError::none: return "";
    case SaveError::bad_card: return "no hay una tarjeta de memoria válida";
    case SaveError::no_save: return "la tarjeta no tiene partida de Tekken 4: guarda una vez desde el juego (Options, Memory Card, Save Data)";
    default: return "la partida guardada de Tekken 4 no se reconoce o está dañada";
    }
}

bool whole_card(const std::vector<std::uint8_t> &card) {
    return card.size() == kCardBytes && std::memcmp(card.data(), "Sony PS2 Memory Card Format ", 28) == 0;
}

SaveError read_progress(const std::vector<std::uint8_t> &card, Progress &out) {
    std::vector<std::uint32_t> list;
    std::vector<std::uint8_t> plain;
    const SaveError e = load(card, list, plain);
    if (e == SaveError::none) std::copy_n(plain.begin() + kProgressAt, kProgressBytes, out.begin());
    return e;
}

SaveError write_progress(std::vector<std::uint8_t> &card, const Progress &progress) {
    std::vector<std::uint32_t> list;
    std::vector<std::uint8_t> plain;
    const SaveError e = load(card, list, plain);
    if (e != SaveError::none) return e;
    std::copy(progress.begin(), progress.end(), plain.begin() + kProgressAt);
    unsigned sum = 0;
    for (std::size_t i = 1; i < kSaveBytes; ++i) sum += plain[i];
    plain[0] = static_cast<std::uint8_t>(0u - sum);
    for (std::size_t i = 1; i < kSaveBytes; ++i) plain[i] = static_cast<std::uint8_t>(plain[i] + plain[i - 1] * 5 + 1);
    for (std::size_t at = 0; at < kSaveBytes; at += kPage) {
        std::uint8_t *raw = card.data() + (list[at / kCluster] * 2ull + at / kPage % 2) * kRaw;
        std::memcpy(raw, plain.data() + at, kPage);
        for (std::size_t k = 0; k < 4; ++k) ecc(raw + k * 128, raw + kPage + k * 3);
    }
    return SaveError::none;
}

void add_unlocks(Progress &p, unsigned unlocks) {
    for (unsigned g = 1; g < kAll; g <<= 1)
        if (unlocks & g) each(g, [&](std::size_t at, std::uint8_t bits) { p[at] |= bits; });
    if ((unlocks & kCostumes) && (p[kMasks + kHidden.character] & 3)) p[kMasks + kHidden.character] |= kHidden.bits;
}

unsigned unlocked(const Progress &p) {
    unsigned out = 0;
    for (unsigned g = 1; g < kAll; g <<= 1) {
        bool all = true;
        each(g, [&](std::size_t at, std::uint8_t bits) { all = all && (p[at] & bits) == bits; });
        if (g == kCostumes && (p[kMasks + kHidden.character] & 3)) all = all && (p[kMasks + kHidden.character] & kHidden.bits) == kHidden.bits;
        if (all) out |= g;
    }
    return out;
}

}  // namespace ironcheats::t4
