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

# The runtime, the translated game (PS2_GENERATED) and ps2run.
add_subdirectory("${T4_PS2}" ps2-web-recomp)

# IronGS: the libraries only (its tests run from tools/build_irongs.py).
set(COREGS_BUILD_TESTS OFF CACHE BOOL "" FORCE)
set(COREGS_BUILD_EXAMPLES OFF CACHE BOOL "" FORCE)
set(COREGS_BUILD_TOOLS OFF CACHE BOOL "" FORCE)
set(IRONGS_BUILD_PROFILE_GT4 OFF CACHE BOOL "" FORCE)
add_subdirectory("${T4_ROOT}/irongs" irongs EXCLUDE_FROM_ALL)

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

add_executable(t4native
    "${T4_PS2}/host/main.cpp"
    host_sdl3.cpp
    irongs_observer.cpp)
target_compile_definitions(t4native PRIVATE PS2_WINDOW)
target_include_directories(t4native PRIVATE "${T4_PS2}/host" "${CMAKE_CURRENT_SOURCE_DIR}")
target_link_libraries(t4native PRIVATE ps2game ps2runtime coregs SDL3::SDL3-static)
target_compile_options(t4native PRIVATE -Wall -Wextra)
