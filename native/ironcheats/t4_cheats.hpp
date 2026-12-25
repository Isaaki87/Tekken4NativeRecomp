// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
// IronCheats for Tekken 4 PAL (SCES-50878). Two kinds, never mixed:
//   temporary  the switches of ironcheats.ini, all off by default. They act while the game runs, at points of the game's own
//              code (games/tekken4/probes.txt), and that session never writes the memory card file.
//   permanent  unlocks written into the game's save, on request, with the game closed and after a checked copy of the card.
// Interface for a launcher: run_command() below (docs/IRONCHEATS.md).
#pragma once

#include "ps2/cpu.hpp"

#include <cstdint>
#include <string>

namespace t4 {

// Start of a session, before the card is opened: a pending restore is carried out, the switches are read from `file`
// (empty: none) and, if any is on, the card file is closed to writing for the whole session.
void start_cheats(const std::string &file, const std::string &card);
bool cheats_active();
void report_cheats();  // to the log at the end: what acted and how many times; nothing when none was on

// The cheats' probes; false if pc is not one of them. With every cheat off it changes nothing.
bool cheat_probe(ps2::Cpu &c, std::uint32_t pc);

// T4_CHEATS_DO: one order without starting the game; the answer is JSON (UTF-8) in `out`, or on the standard output.
// Returns the process's exit code: 0 done, 1 refused (the answer says why), 2 not understood.
int run_command(const std::string &order, const std::string &file, const std::string &card, const char *out);

}  // namespace t4
