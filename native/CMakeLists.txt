# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
#
# One build of the translated game for both executables (tools/build_runtime.py):
#   ps2run     the runtime's headless diagnostic executable (software GS), as in F3/F4
#   t4native   the native host: SDL3 window and input, IronGS (Vulkan) or software GS (native/host_sdl3.cpp)
# Every source comes from a pin: deps/ps2-web-recomp (+ patches), irongs (submodule), deps/SDL3.
cmake_minimum_required(VERSION 3.24)
project(t4native C CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
if(NOT CMAKE_BUILD_TYPE)
    set(CMAKE_BUILD_TYPE Release CACHE STRING "Build type" FORCE)
endif()

set(CMAKE_RUNTIME_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}")
get_filename_component(T4_ROOT "${CMAKE_CURRENT_SOURCE_DIR}/.." ABSOLUTE)
set(T4_PS2 "${T4_ROOT}/deps/ps2-web-recomp")

# v0.3.0 (F6B): clang names what is in an anonymous namespace after the full path of the source, so the folder of the checkout
# changed the engine. The compiler sees neutral names instead; diagnostics keep the real ones.
add_compile_options("$<$<COMPILE_LANGUAGE:C,CXX>:-ffile-prefix-map=${T4_ROOT}=/t4>" "$<$<COMPILE_LANGUAGE:C,CXX>:-ffile-prefix-map=${CMAKE_BINARY_DIR}=/t4-build>")

# The runtime, the translated game (PS2_GENERATED) and ps2run.
add_subdirectory("${T4_PS2}" ps2-web-recomp)

# IronGS: the libraries only (its tests run from tools/build_irongs.py).
set(COREGS_BUILD_TESTS OFF CACHE BOOL "" FORCE)
set(COREGS_BUILD_EXAMPLES OFF CACHE BOOL "" FORCE)
set(COREGS_BUILD_TOOLS OFF CACHE BOOL "" FORCE)
set(IRONGS_BUILD_PROFILE_GT4 OFF CACHE BOOL "" FORCE)
add_subdirectory("${T4_ROOT}/irongs" irongs EXCLUDE_FROM_ALL)
# v0.3.0 (F6B): IronGS writes "git describe" of its checkout into the engine, so a commit, or building from a folder without
# .git, changed the file. The text is pinned here instead: the revision of IronGS the certified engine was built from.
set(T4_IRONGS_COMMIT "b57fd3463585-dirty" CACHE STRING "IronGS revision text in the engine")
set_source_files_properties("${T4_ROOT}/irongs/src/ironversion.cpp" DIRECTORY "${T4_ROOT}/irongs/src" PROPERTIES
    COMPILE_DEFINITIONS "IRONGS_CORE_COMMIT=\"${T4_IRONGS_COMMIT}\"")

# SDL3, static, without the parts the host does not use.
set(SDL_SHARED OFF CACHE BOOL "" FORCE)
set(SDL_STATIC ON CACHE BOOL "" FORCE)
set(SDL_TEST_LIBRARY OFF CACHE BOOL "" FORCE)
set(SDL_TESTS OFF CACHE BOOL "" FORCE)
set(SDL_EXAMPLES OFF CACHE BOOL "" FORCE)
set(SDL_INSTALL OFF CACHE BOOL "" FORCE)
set(SDL_CAMERA OFF CACHE BOOL "" FORCE)
set(SDL_GPU OFF CACHE BOOL "" FORCE)
add_subdirectory("${T4_ROOT}/deps/SDL3" sdl3 EXCLUDE_FROM_ALL)

# F7.1: ahead-of-time VU1 programs (generated/vu1 from tools/vu_aot.py, never versioned), linked into both
# executables and registered only when T4_VU1_AOT=1 (native/vu1_aot.cpp). The generated table's
# register_generated_vu is renamed so the switch can call it.
set(T4_VU1_GENERATED "" CACHE PATH "Folder with the generated VU1 programs (tools/vu_aot.py); empty = interpreter only")
add_library(t4vu1 STATIC vu1_aot.cpp isa.cpp cpu_features.cpp)
if(T4_VU1_GENERATED)
    file(GLOB T4_VU1_UNITS CONFIGURE_DEPENDS "${T4_VU1_GENERATED}/vu1_*.cpp")
    target_sources(t4vu1 PRIVATE ${T4_VU1_UNITS})
    set_source_files_properties(${T4_VU1_UNITS} PROPERTIES COMPILE_DEFINITIONS "register_generated_vu=$<IF:$<BOOL:$<TARGET_PROPERTY:T4_VU1_NAME>>,$<TARGET_PROPERTY:T4_VU1_NAME>,t4_register_vu1_aot>")
    target_compile_definitions(t4vu1 PRIVATE T4_VU1_AOT_LINKED)
    target_compile_options(t4vu1 PRIVATE -Wno-unused-label -Wno-unused-variable -Wno-unused-but-set-variable)
endif()
target_link_libraries(t4vu1 PUBLIC ps2runtime)

# v0.3.0: the translated code (EE and VU1) three times in one executable, for SSE2 (the base every x86-64 has), SSE4.1 and
# AVX2; isa.cpp registers one of them at start-up by what the processor has. Everything else stays SSE2. Each copy has
# namespaces of its own (gen_<isa>, isa_<isa>), so the linker never mixes them: tools/isa_gate.py checks the objects.
option(T4_ISA_VARIANTS "Build the translated code for SSE4.1 and AVX2 too; the copy that runs is chosen at start-up" ON)
if(TARGET ps2game)
    target_compile_definitions(ps2game PRIVATE register_generated_code=t4_register_ee_sse2)
    target_compile_definitions(t4vu1 PRIVATE T4_EE_LINKED)
endif()
if(T4_ISA_VARIANTS AND T4_VU1_GENERATED AND TARGET ps2game AND CMAKE_SYSTEM_PROCESSOR MATCHES "^(x86_64|AMD64|amd64)$")
    target_compile_definitions(t4vu1 PRIVATE T4_ISA_VARIANTS)
    file(GLOB T4_EE_UNITS CONFIGURE_DEPENDS "${PS2_GENERATED}/*.cpp")
    foreach(isa IN ITEMS sse41 avx2)
        add_library(t4game_${isa} OBJECT ${T4_EE_UNITS})
        add_library(t4vu1_${isa} OBJECT ${T4_VU1_UNITS})
        foreach(part IN ITEMS game vu1)
            target_include_directories(t4${part}_${isa} PRIVATE "${PS2_GENERATED}" "${T4_PS2}/runtime/include")
            target_compile_options(t4${part}_${isa} PRIVATE -ffp-contract=off -Wno-unused $<IF:$<STREQUAL:${isa},sse41>,-msse4.1,-mavx2>)
        endforeach()
        target_compile_definitions(t4game_${isa} PRIVATE gen=gen_${isa} PS2_ISA_NAMESPACE=isa_${isa} register_generated_code=t4_register_ee_${isa})
        target_compile_definitions(t4vu1_${isa} PRIVATE gen=gen_${isa} PS2_ISA_NAMESPACE=isa_${isa})
        set_target_properties(t4vu1_${isa} PROPERTIES T4_VU1_NAME t4_register_vu1_${isa})
    endforeach()
endif()
# Whole objects: register_generated_vu must replace the runtime's weak default in both executables.
target_link_libraries(ps2run PRIVATE "$<LINK_LIBRARY:WHOLE_ARCHIVE,t4vu1>")

add_executable(t4native
    "${T4_PS2}/host/main.cpp"
    host_sdl3.cpp
    irongs_observer.cpp
    sampler.cpp
    panoramico.cpp
    ironcheats/core/cheats.cpp
    ironcheats/core/saveguard.cpp
    ironcheats/t4_save.cpp
    ironcheats/t4_cheats.cpp
    cpu_place.cpp)
target_include_directories(t4native PRIVATE "${CMAKE_CURRENT_SOURCE_DIR}")
target_link_libraries(t4native PRIVATE "$<LINK_LIBRARY:WHOLE_ARCHIVE,t4vu1>")
target_compile_definitions(t4native PRIVATE PS2_WINDOW)
target_include_directories(t4native PRIVATE "${T4_PS2}/host" "${CMAKE_CURRENT_SOURCE_DIR}")
target_link_libraries(t4native PRIVATE ps2game ps2runtime coregs SDL3::SDL3-static)
if(TARGET t4game_avx2)
    target_link_libraries(t4native PRIVATE t4game_sse41 t4game_avx2 t4vu1_sse41 t4vu1_avx2)
    target_link_libraries(ps2run PRIVATE t4game_sse41 t4game_avx2 t4vu1_sse41 t4vu1_avx2)
endif()
target_compile_options(t4native PRIVATE -Wall -Wextra)
if(WIN32)
    target_link_libraries(t4native PRIVATE winmm)
    # F8: icon, manifest and version information (native/t4native.rc)
    # (a .manifest source is given by CMake to the linker, which embeds it)
    target_sources(t4native PRIVATE t4native.rc t4native.manifest)
    # F7: linker map (function addresses) for tools/sample_report.py; no change to the code
    target_link_options(t4native PRIVATE "LINKER:/MAP:${CMAKE_BINARY_DIR}/t4native.map")
    # v0.3.0 (F6B): the PE link date is a fixed value, not the clock: the same sources and tools give the same file, bit for
    # bit, in any folder and with any number of parallel jobs. It is the date of the certified v0.3.0 engine.
    set(T4_PE_TIMESTAMP 1798160870 CACHE STRING "PE link date of t4native.exe (seconds since 1970)")
    target_link_options(t4native PRIVATE "LINKER:/timestamp:${T4_PE_TIMESTAMP}")
endif()
