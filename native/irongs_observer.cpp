// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors

#include "irongs_observer.hpp"

#include "ps2/system.hpp"

#include <chrono>
#include <cstdio>

namespace t4 {

namespace {

using Clock = std::chrono::steady_clock;
double us_since(Clock::time_point t) { return std::chrono::duration<double, std::micro>(Clock::now() - t).count(); }

constexpr std::uint32_t kSmode1 = 0x12000010u, kSmode2 = 0x12000020u;

}

void IronGsObserver::gif(int path, const std::uint8_t *data, std::size_t bytes) {
    const auto t = Clock::now();
    r_.gif_transfer(path, data, bytes);
    t_.gif_us += us_since(t);
    ++t_.gif_calls;
    t_.gif_bytes += bytes;
}

void IronGsObserver::privileged(std::uint32_t address, std::uint64_t value) {
    const auto t = Clock::now();
    if ((address & ~7u) == kSmode2) smode2_ = value;
    r_.write_privileged(address & ~7u, value);
    t_.privileged_us += us_since(t);
    ++t_.privileged;
}

// The BIOS programs the video clock from SetGsCrt; the game never writes SMODE1. These are the
// values the PS2 BIOS writes for each mode (the ones every GS implementation recognises: SMODE1.CMOD
// selects NTSC/PAL, CMOD 0 with LC 32 and SMODE2.INT 0 is 480p).
void IronGsObserver::set_crt(std::uint32_t interlace, std::uint32_t mode, std::uint32_t field) {
    ++t_.crt_calls;
    std::uint64_t smode1 = 0;
    switch (mode) {
    case 0x02: smode1 = 0x740834504ull; break;   // NTSC
    case 0x03: smode1 = 0x740836504ull; break;   // PAL
    case 0x50: smode1 = 0x1742890504ull; break;  // DTV 720x480p
    default:
        ++t_.crt_unknown;
        std::fprintf(stderr, "[irongs] SetGsCrt mode 0x%X has no BIOS table here; display left unchanged\n", mode);
        return;
    }
    const std::uint64_t smode2 = mode == 0x50 ? 0 : (interlace & 1u) | ((field & 1u) << 1);
    r_.write_privileged(kSmode1, smode1);
    r_.write_privileged(kSmode2, smode2);
    smode2_ = smode2;
}

coregs::PresentPhase IronGsObserver::phase(bool odd_field) const {
    if (!(smode2_ & 1u)) return coregs::PresentPhase::progressive;
    return odd_field ? coregs::PresentPhase::field_odd : coregs::PresentPhase::field_even;
}

void IronGsObserver::vblank(bool odd_field) {
    const auto t = Clock::now();
    r_.flush();
    r_.set_display_field(odd_field);
    r_.next_frame();
    t_.vblank_us += us_since(t);
    ++t_.vblanks;
    const std::uint64_t frame = ps2::frame_count();
    if (!dump_dir_.empty() && dump_every_ && frame % dump_every_ == 0) dump(frame, odd_field);
    if (present_) {
        const auto p = Clock::now();
        r_.present(phase(odd_field));
        t_.present_us += us_since(p);
    }
}

void IronGsObserver::dump(std::uint64_t frame, bool odd_field) {
    const auto t = Clock::now();
    coregs::ScanoutRequest req;
    req.phase = phase(odd_field);
    if (r_.scanout(req) && req.width && req.height) {
        char name[512];
        std::snprintf(name, sizeof name, "%s/frame_%05llu.ppm", dump_dir_.c_str(), static_cast<unsigned long long>(frame));
        if (std::FILE *f = std::fopen(name, "wb")) {
            std::fprintf(f, "P6\n%u %u\n255\n", req.width, req.height);
            std::vector<std::uint8_t> row(static_cast<std::size_t>(req.width) * 3);
            for (std::uint32_t y = 0; y < req.height; ++y) {
                for (std::uint32_t x = 0; x < req.width; ++x) {
                    const std::uint32_t p = req.pixels[static_cast<std::size_t>(y) * req.width + x];
                    row[x * 3] = static_cast<std::uint8_t>(p);
                    row[x * 3 + 1] = static_cast<std::uint8_t>(p >> 8);
                    row[x * 3 + 2] = static_cast<std::uint8_t>(p >> 16);
                }
                std::fwrite(row.data(), 1, row.size(), f);
            }
            std::fclose(f);
        }
    }
    t_.dump_us += us_since(t);
}

bool IronGsObserver::read_image(std::uint8_t *data, std::uint32_t qwords) {
    const auto t = Clock::now();
    r_.read_transfer_fifo(data, static_cast<std::size_t>(qwords) * 16);
    t_.readback_us += us_since(t);
    ++t_.downloads;
    t_.download_bytes += static_cast<std::uint64_t>(qwords) * 16;
    return true;
}

}
