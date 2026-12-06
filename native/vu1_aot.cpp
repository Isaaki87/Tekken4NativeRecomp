// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// F7: the switch for the ahead-of-time VU1 programs (generated/vu1, tools/vu_aot.py).
// host/main.cpp calls register_generated_vu() at start-up; the runtime's weak default registers nothing.
// The generated programs are on by default since the F7.2 certification (D-F7-5: 0 differences from the
// interpreter in every call of the references); T4_VU1_AOT=0 runs the interpreter, the reference.
// The generated table's own register function is renamed at compile time (native/CMakeLists.txt) so it
// can be called from here. Without generated code (T4_VU1_AOT_LINKED undefined) the interpreter runs.
#include <cstdio>
#include <cstdlib>
#include <cstring>

#ifdef T4_VU1_AOT_LINKED
void t4_register_vu1_aot();
#endif

void register_generated_vu() {
    const char *v = std::getenv("T4_VU1_AOT");
    const bool on = !v || (std::strcmp(v, "0") != 0 && std::strcmp(v, "off") != 0);
#ifdef T4_VU1_AOT_LINKED
    if (on) t4_register_vu1_aot();
    std::fprintf(stderr, "[host] VU1 %s\n", on ? "AOT programs" : "interpreter (T4_VU1_AOT=0)");
#else
    std::fprintf(stderr, "[host] VU1 interpreter: this build has no generated VU1 code (tools/vu_aot.py)%s\n", on && v ? "; T4_VU1_AOT ignored" : "");
#endif
}
