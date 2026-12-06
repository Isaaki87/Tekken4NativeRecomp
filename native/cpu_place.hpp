// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// F7.5: keeps the emulation thread and the GS thread off the two logical processors of one physical core.
#pragma once

namespace t4 {

// Gives the calling thread one logical processor per physical core (a scheduler preference). Returns the number of
// processors it may use, 0 when nothing was changed (no SMT, one core, not Windows). `who` names it in the log.
int place_on_distinct_cores(const char *who);

}
