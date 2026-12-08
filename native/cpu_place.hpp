// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// F7.5: keeps the emulation thread and the GS thread off the two logical processors of one physical core.
#pragma once

namespace t4 {

// Gives the calling thread one logical processor per physical core (a scheduler preference). Returns the number of
// processors it may use, 0 when nothing was changed (no SMT, one core, not Windows). `who` names it in the log.
int place_on_distinct_cores(const char *who);

// F9.3 (diagnostic): CPU time actually used by a thread, from its cycle count (Windows QueryThreadCycleTime, cycles at
// the TSC rate, calibrated once against the performance counter). slot: 0 emulation, 1 GS, 2 VU. register_thread_cpu
// is called by that thread; thread_cpu_ms by any thread (0 when the slot was never registered or not on Windows).
void register_thread_cpu(int slot);

// v0.1.0: physical cores this process may run on (its affinity mask counted per core; 0 when unknown).
int physical_cores();
double thread_cpu_ms(int slot);

}
