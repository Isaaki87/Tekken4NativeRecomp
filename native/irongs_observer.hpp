// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// IronGS as a GS backend of the ps2-web-recomp runtime (patch 0003, ps2::gs::Observer). Portable:
// it knows the runtime and the IronGS public API only, nothing of the window system or of a game.

#pragma once

#include "coregs/coregs.h"
#include "ps2/gs_observer.hpp"

#include <cstdint>
#include <string>

namespace t4 {

struct IronGsTimes {
    double gif_us = 0, privileged_us = 0, vblank_us = 0, present_us = 0, dump_us = 0, readback_us = 0;
    std::uint64_t gif_calls = 0, gif_bytes = 0, privileged = 0, vblanks = 0, downloads = 0, download_bytes = 0;
    std::uint64_t crt_calls = 0, crt_unknown = 0;
};

class IronGsObserver final : public ps2::gs::Observer {
public:
    explicit IronGsObserver(coregs::Renderer &renderer) : r_(renderer) {}

    void gif(int path, const std::uint8_t *data, std::size_t bytes) override;
    void privileged(std::uint32_t address, std::uint64_t value) override;
    void set_crt(std::uint32_t interlace, std::uint32_t mode, std::uint32_t field) override;
    void vblank(bool odd_field) override;
    bool read_image(std::uint8_t *data, std::uint32_t qwords) override;

    // Present every VBlank (window or headless count). Off: compose only for dumps.
    void set_present(bool on) { present_ = on; }
    // Write the composed picture (scanout of GS memory, like the software GS's frame dump) every
    // `every` frames into dir/frame_NNNNN.ppm. Empty dir: no dumps.
    void set_dumps(const std::string &dir, std::uint32_t every) { dump_dir_ = dir, dump_every_ = every; }
    const IronGsTimes &times() const { return t_; }
    coregs::PresentPhase phase(bool odd_field) const;

private:
    void dump(std::uint64_t frame, bool odd_field);

    coregs::Renderer &r_;
    std::uint64_t smode2_ = 0;
    bool present_ = true;
    std::string dump_dir_;
    std::uint32_t dump_every_ = 0;
    IronGsTimes t_;
};

}
