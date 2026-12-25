// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
// Which copy of the translated code runs (isa.cpp).
#pragma once

namespace t4 {

const char *isa_name();  // sse2 | sse41 | avx2
void register_vu1_programs();

}  // namespace t4
