// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
// IronCheats for Tekken 4 PAL (SCES-50878): the game's save file on a memory card image, and the permanent unlocks.
// Works on a copy of the card in memory; nothing here writes to disk or knows the running game.
//   card    8 MB image, 16384 pages of 512 + 16 bytes (the last 16: ECC of each 128, as the console writes it)
//   file    BESCES-50878Tekken-4/BESCES-50878Tekken-4, 0xC400 bytes. Byte 0 makes the sum of all bytes 0, bytes 1..4 hold
//           the length, 5..0x8C the progress block (guest 0x0036E9B8), then records and statistics, never touched here.
//           From byte 1 on each byte is stored plus 5 times the stored byte before it plus 1 (game: 0x0022DA88 / 0x0022DF40).
#pragma once

#include <array>
#include <cstddef>
#include <cstdint>
#include <string>
#include <vector>

namespace ironcheats::t4 {

inline constexpr std::size_t kCardBytes = 16384u * 528u, kSaveBytes = 0xC400u, kProgressAt = 5u, kProgressBytes = 0x88u;
using Progress = std::array<std::uint8_t, kProgressBytes>;

enum Unlock : unsigned { kCharacters = 1, kCostumes = 2, kTheater = 4, kStages = 8, kAll = 15 };

enum class SaveError { none, bad_card, no_save, bad_save };
const char *code(SaveError e);     // stable word for the launcher
const char *message(SaveError e);  // for a person (Spanish, as the rest of IronCheats)

bool whole_card(const std::vector<std::uint8_t> &card);
SaveError read_progress(const std::vector<std::uint8_t> &card, Progress &out);
// Changes the progress block and nothing else of the save; the card is left as it was on any error.
SaveError write_progress(std::vector<std::uint8_t> &card, const Progress &progress);

// What the game itself records when each thing is earned; only ever adds.
void add_unlocks(Progress &p, unsigned unlocks);
unsigned unlocked(const Progress &p);  // the groups that are complete

}  // namespace ironcheats::t4
