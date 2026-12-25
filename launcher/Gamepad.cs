// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// Gamepads for moving through the launcher only (the game reads them by itself, through SDL): XInput, which is in Windows
// (Xbox pads, ROG Ally X), and Sony pads through the old joystick interface. No library is added.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace T4Launcher {

public enum Nav { None, Up, Down, Left, Right, Accept, Back, PreviousPage, NextPage, Play }

public class PadState { public bool Connected; public Nav Held; }

public class PadReader {
    [StructLayout(LayoutKind.Sequential)]
    struct XState { public uint Packet; public ushort Buttons; public byte Lt, Rt; public short Lx, Ly, Rx, Ry; }
    [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint index, out XState state);

    [StructLayout(LayoutKind.Sequential)]
    struct JoyInfo { public uint Size, Flags, X, Y, Z, R, U, V, Buttons, ButtonNumber, Pov, Reserved1, Reserved2; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct JoyCaps {
        public ushort Mid, Pid;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        public uint Xmin, Xmax, Ymin, Ymax, Zmin, Zmax, NumButtons, PeriodMin, PeriodMax, Rmin, Rmax, Umin, Umax, Vmin, Vmax, Caps, MaxAxes, NumAxes, MaxButtons;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string RegKey;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string OemVxD;
    }
    [DllImport("winmm.dll")] static extern uint joyGetNumDevs();
    [DllImport("winmm.dll")] static extern uint joyGetPosEx(uint id, ref JoyInfo info);
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern uint joyGetDevCapsW(UIntPtr id, out JoyCaps caps, uint size);

    readonly bool[] xOn = new bool[4];
    readonly List<uint> sony = new List<uint>();
    int nextScan;
    bool usable = true;

    // Asking for a pad that is not there is slow: the empty places are only looked at every two seconds.
    public virtual PadState Read() {
        var result = new PadState();
        if (!usable) return result;
        try {
            int now = Environment.TickCount;
            bool scan = unchecked(now - nextScan) >= 0;
            if (scan) { nextScan = unchecked(now + 2000); ScanSony(); }
            for (uint i = 0; i < 4; i++) {
                if (!xOn[i] && !scan) continue;
                XState s;
                xOn[i] = XInputGetState(i, out s) == 0;
                if (!xOn[i]) continue;
                result.Connected = true;
                if (result.Held == Nav.None) result.Held = FromXInput(s.Buttons, s.Lx, s.Ly);
            }
            foreach (var id in sony) {
                var j = new JoyInfo { Size = (uint)Marshal.SizeOf(typeof(JoyInfo)), Flags = 0xFF };
                if (joyGetPosEx(id, ref j) != 0) continue;
                result.Connected = true;
                if (result.Held == Nav.None) result.Held = FromSony(j.Buttons, j.Pov, j.X, j.Y);
            }
        } catch (DllNotFoundException) { usable = false; } catch (EntryPointNotFoundException) { usable = false; }
        return result;
    }

    void ScanSony() {
        sony.Clear();
        uint n = Math.Min(joyGetNumDevs(), 16u);
        for (uint i = 0; i < n; i++) {
            JoyCaps c;
            if (joyGetDevCapsW(new UIntPtr(i), out c, (uint)Marshal.SizeOf(typeof(JoyCaps))) == 0 && c.Mid == 0x054C) sony.Add(i);
        }
    }

    public static Nav FromXInput(int b, int x, int y) {
        if ((b & 0x1000) != 0) return Nav.Accept;
        if ((b & 0x2000) != 0) return Nav.Back;
        if ((b & 0x0100) != 0) return Nav.PreviousPage;
        if ((b & 0x0200) != 0) return Nav.NextPage;
        if ((b & 0x0010) != 0) return Nav.Play;
        if ((b & 1) != 0) return Nav.Up;
        if ((b & 2) != 0) return Nav.Down;
        if ((b & 4) != 0) return Nav.Left;
        if ((b & 8) != 0) return Nav.Right;
        return Stick(x, y);
    }

    static Nav Stick(int x, int y) {  // y grows upwards
        const int Dead = 18000;
        if (Math.Abs(y) >= Math.Abs(x)) return y > Dead ? Nav.Up : y < -Dead ? Nav.Down : Nav.None;
        return x > Dead ? Nav.Right : x < -Dead ? Nav.Left : Nav.None;
    }

    public static Nav FromSony(uint b, uint pov, uint x, uint y) {
        if ((b & 2) != 0) return Nav.Accept;     // cross
        if ((b & 4) != 0) return Nav.Back;       // circle
        if ((b & 16) != 0) return Nav.PreviousPage;
        if ((b & 32) != 0) return Nav.NextPage;
        if ((b & 512) != 0) return Nav.Play;     // options
        if (pov <= 35900) {
            if (pov >= 31500 || pov <= 4500) return Nav.Up;
            return pov < 13500 ? Nav.Right : pov <= 22500 ? Nav.Down : Nav.Left;
        }
        return Stick((int)x - 32768, 32768 - (int)y);
    }
}

// Presses from what is held: once, then again while a direction stays held.
public class PadRepeater {
    Nav last;
    int next;
    bool armed;  // whatever is held when the window comes back (Start, A) has to be let go first
    public void Reset() { armed = false; last = Nav.None; }
    public Nav Step(Nav held, int now) {
        if (!armed) { if (held == Nav.None) armed = true; return Nav.None; }
        if (held == last) {
            if (held < Nav.Up || held > Nav.Right || unchecked(now - next) < 0) return Nav.None;
            next = unchecked(now + 110);
            return held;
        }
        last = held;
        next = unchecked(now + 420);
        return held;
    }
}
}
