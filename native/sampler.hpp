// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// F7 diagnostic sampling profiler of the emulation thread (T4_SAMPLE=file, T4_SAMPLE_FROM=frame).
#pragma once

namespace t4 {

// Starts sampling the calling thread when T4_SAMPLE is set; otherwise does nothing.
void start_sampler();
// Stops and writes the histogram.
void stop_sampler();

}
