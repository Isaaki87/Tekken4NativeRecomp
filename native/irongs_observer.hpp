// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// IronGS as a GS backend of the ps2-web-recomp runtime (patch 0003, ps2::gs::Observer). Portable:
// it knows the runtime and the IronGS public API only, nothing of the window system or of a game.

#pragma once

#include "coregs/coregs.h"
#include "ps2/gs_observer.hpp"

#include <atomic>
#include <functional>
#include <cstdint>
#include <mutex>
#include <set>
#include <string>

namespace t4 {

struct IronGsTimes {
    double gif_us = 0, privileged_us = 0, vblank_us = 0, present_us = 0, dump_us = 0, readback_us = 0;
    std::uint64_t gif_calls = 0, gif_bytes = 0, privileged = 0, vblanks = 0, downloads = 0, download_bytes = 0;
    std::uint64_t crt_calls = 0, crt_unknown = 0;
    std::uint32_t crt_interlace = 0, crt_mode = 0xFFFFFFFFu, crt_field = 0;  // last SetGsCrt (mode ~0: none yet)
    // F7.7B: IronGS's own totals read on the observer's thread after each present: the GS thread's waits inside the
    // presentation step (fences, acquire, submit, present) and the GPU's busy time (timestamps, frames already done).
    double present_wait_us = 0, gpu_busy_us = 0;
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
    // F5.1 diagnostics. Exact SHA-256 per frame in [from, to] of the composed picture (scanout()) and,
    // with `vram`, of the 4 MiB of GS memory after every target is reduced into it (map_vram), one line
    // per frame into `path`. `raw_frames`: write those frames' picture (RGBA words) and GS memory raw
    // into raw_dir (never versioned). Reading GS memory reduces the targets: that run is a different
    // GPU schedule, which is why it is optional.
    void set_hashes(const std::string &path, std::uint64_t from, std::uint64_t to, bool vram);
    void set_raw(const std::string &dir, std::set<std::uint64_t> frames) { raw_dir_ = dir, raw_frames_ = std::move(frames); }
    // v0.1.0: called on the observer's thread with the VBlank's frame right before its picture is composed and
    // presented (the 16:9 mode sets the display aspect of that very picture).
    void set_before_present(std::function<void(std::uint64_t)> f) { before_present_ = std::move(f); }
    ~IronGsObserver() override;
    // A copy of the counters (F7.5: the observer may run on the GS thread while the host reads them).
    IronGsTimes times() const {
        std::lock_guard lock(m_);
        return t_;
    }
    // VBlanks delivered so far; wait_vblanks(n) returns once at least n were (the GS thread's lag bound).
    std::uint64_t vblanks_done() const { return vblanks_done_.load(std::memory_order_acquire); }
    void wait_vblanks(std::uint64_t n) const {
        for (std::uint64_t seen = vblanks_done_.load(std::memory_order_acquire); seen < n; seen = vblanks_done_.load(std::memory_order_acquire))
            vblanks_done_.wait(seen, std::memory_order_acquire);
    }
    // F7.6: when the last VBlank finished (its present included), steady clock in ns since its epoch; read after
    // wait_vblanks(n) it belongs to VBlank n - 1 (the release-to-present latency).
    std::int64_t last_done_ns() const { return last_done_ns_.load(std::memory_order_relaxed); }
    coregs::PresentPhase phase(bool odd_field) const;

private:
    void dump(std::uint64_t frame, bool odd_field);

    coregs::Renderer &r_;
    std::uint64_t smode2_ = 0;
    bool present_ = true;
    std::function<void(std::uint64_t)> before_present_;
    std::string dump_dir_;
    std::uint32_t dump_every_ = 0;
    IronGsTimes t_;
    mutable std::mutex m_;  // guards t_
    std::atomic<std::uint64_t> vblanks_done_{0};
    std::atomic<std::int64_t> last_done_ns_{0};
    std::FILE *hash_file_ = nullptr;
    std::uint64_t hash_from_ = 0, hash_to_ = 0;
    bool hash_vram_ = false;
    std::string raw_dir_;
    std::set<std::uint64_t> raw_frames_;
    void diagnose(std::uint64_t frame, bool odd_field);
};

}
