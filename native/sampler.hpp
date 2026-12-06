// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// F7 diagnostic sampling profiler of the emulation thread (T4_SAMPLE=file, T4_SAMPLE_FROM=frame).
#pragma once

namespace t4 {

// Starts sampling the calling thread when T4_SAMPLE (which = 0, the emulation thread) or T4_SAMPLE_GS (which = 1, the
// GS thread, F7.9) is set; otherwise does nothing.
void start_sampler(int which = 0);
// Stops and writes the histogram.
void stop_sampler(int which = 0);

}
